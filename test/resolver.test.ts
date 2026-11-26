import assert from "node:assert/strict";
import test from "node:test";

import {
  CredentialIndex,
  diagnosticDoesNotContainSensitiveFields,
  resolveCredential,
  safelyResolveCredential,
  type CredentialMetadata,
  type LoginContext,
  type ResolutionRequest,
} from "../src/domain/resolver.ts";

const now = 1_700_000_000_000;

function createContext(
  overrides: Partial<LoginContext> = {},
): LoginContext {
  return {
    requestId: "request-1",
    tabId: 4,
    frameId: 0,
    documentId: "document-1",
    origin: "https://login.example.test",
    rpId: "login.example.test",
    accountHint: "account0547@example.test",
    capturedAt: now - 100,
    expiresAt: now + 10_000,
    ...overrides,
  };
}

function createCandidate(
  overrides: Partial<CredentialMetadata> = {},
): CredentialMetadata {
  return {
    credentialId: "credential-0547",
    rpId: "login.example.test",
    accountIdentifier: "account0547@example.test",
    eligible: true,
    authorized: true,
    ...overrides,
  };
}

function createRequest(
  overrides: Partial<ResolutionRequest> = {},
): ResolutionRequest {
  return {
    requestId: "request-1",
    requestState: "active",
    vaultState: "unlocked",
    resolverMode: "preselect",
    serviceSupported: true,
    upstreamContextValid: true,
    expectedOrigin: "https://login.example.test",
    expectedRpId: "login.example.test",
    tabId: 4,
    frameId: 0,
    documentId: "document-1",
    now,
    context: createContext(),
    candidates: [createCandidate()],
    ...overrides,
  };
}

test("preselects one exact current authorized candidate", () => {
  const response = resolveCredential(createRequest());

  assert.deepEqual(response.decision, {
    kind: "preselect",
    credentialId: "credential-0547",
    matchCount: 1,
  });
  assert.equal(response.diagnostic.outcome, "preselected");
  assert.equal(diagnosticDoesNotContainSensitiveFields(response.diagnostic), true);
});

test("requires a choice for multiple exact candidates", () => {
  const response = resolveCredential(
    createRequest({
      candidates: [
        createCandidate({ credentialId: "credential-1" }),
        createCandidate({ credentialId: "credential-2" }),
      ],
    }),
  );

  assert.equal(response.decision.kind, "manual");
  assert.equal(
    response.decision.kind === "manual" &&
      response.decision.reason === "ambiguous_match",
    true,
  );
});

test("does not use approximate matching", () => {
  const response = resolveCredential(
    createRequest({
      candidates: [
        createCandidate({
          accountIdentifier: "account0547+alias@example.test",
        }),
      ],
    }),
  );

  assert.deepEqual(response.decision, {
    kind: "no-match",
    eligibleCredentialCount: 1,
  });
});

test("rejects a mismatched document binding", () => {
  const response = resolveCredential(
    createRequest({
      context: createContext({ documentId: "different-document" }),
    }),
  );

  assert.deepEqual(response.decision, {
    kind: "reject",
    reason: "invalid_context",
  });
});

test("requires normal vault unlock before resolving", () => {
  const response = resolveCredential(
    createRequest({ vaultState: "locked" }),
  );

  assert.deepEqual(response.decision, { kind: "unlock" });
});

test("falls back when the hint is unavailable", () => {
  const response = resolveCredential(
    createRequest({ context: undefined }),
  );

  assert.deepEqual(response.decision, {
    kind: "fallback",
    reason: "missing_hint",
  });
});

test("falls back when the context has an empty account hint", () => {
  const response = resolveCredential(
    createRequest({ context: createContext({ accountHint: "" }) }),
  );

  assert.deepEqual(response.decision, {
    kind: "fallback",
    reason: "missing_hint",
  });
});

test("rejects an exact candidate that is not authorized", () => {
  const response = resolveCredential(
    createRequest({
      candidates: [
        createCandidate({ eligible: false }),
      ],
    }),
  );

  assert.deepEqual(response.decision, {
    kind: "reject",
    reason: "unauthorized_candidate",
  });
});

test("cancels without retrying", () => {
  const response = resolveCredential(
    createRequest({ requestState: "cancelled" }),
  );

  assert.deepEqual(response.decision, {
    kind: "cancel",
    reason: "cancelled",
  });
});

test("keeps the index in memory and invalidates it", () => {
  const index = new CredentialIndex([
    createCandidate(),
    createCandidate({
      credentialId: "credential-other-rp",
      rpId: "other.example.test",
    }),
  ]);

  assert.equal(index.size, 2);
  assert.equal(index.find("account0547@example.test", "login.example.test").length, 1);
  assert.equal(index.find("account0547@example.test", "other.example.test").length, 1);
  const populatedVersion = index.version;

  index.invalidate();

  assert.equal(index.size, 0);
  assert.equal(index.version, populatedVersion + 1);
});

test("suggests exact candidates without selecting one", () => {
  const response = resolveCredential(
    createRequest({
      resolverMode: "suggest",
      candidates: [
        createCandidate({ credentialId: "credential-1" }),
        createCandidate({ credentialId: "credential-2" }),
      ],
    }),
  );

  assert.deepEqual(response.decision, {
    kind: "suggest",
    credentialIds: ["credential-1", "credential-2"],
    matchCount: 2,
  });
});

test("uses standard selection for unsupported services and disabled mode", () => {
  assert.deepEqual(
    resolveCredential(createRequest({ serviceSupported: false })).decision,
    { kind: "fallback", reason: "service_unsupported" },
  );
  assert.deepEqual(
    resolveCredential(createRequest({ resolverMode: "standard" })).decision,
    { kind: "fallback", reason: "resolver_disabled" },
  );
});

test("rejects an expired context", () => {
  const response = resolveCredential(
    createRequest({
      context: createContext({ expiresAt: now - 1 }),
    }),
  );

  assert.deepEqual(response.decision, {
    kind: "reject",
    reason: "invalid_context",
  });
});

test("converts unexpected resolver failures into safe fallback", () => {
  const response = safelyResolveCredential(
    createRequest({ candidates: undefined as unknown as CredentialMetadata[] }),
  );

  assert.deepEqual(response.decision, {
    kind: "fallback",
    reason: "internal_error",
  });
});
