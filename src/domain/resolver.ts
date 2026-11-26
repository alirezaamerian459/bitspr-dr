/**
 * Smart Passkey Resolver domain core.
 *
 * This module deliberately has no browser, DOM, Angular, vault, or WebAuthn
 * dependency. It decides how an already validated upstream request should be
 * presented. Bitwarden remains responsible for authorization, confirmation,
 * user presence, user verification, private-key access, and signing.
 */

export type ResolverMode = "preselect" | "suggest" | "standard";
export type RequestState = "active" | "cancelled" | "expired" | "superseded";
export type VaultState = "unlocked" | "locked";

export interface LoginContext {
  requestId: string;
  tabId: number;
  frameId: number;
  documentId: string;
  origin: string;
  rpId: string;
  accountHint: string;
  capturedAt: number;
  expiresAt: number;
}

export interface CredentialMetadata {
  credentialId: string;
  rpId: string;
  accountIdentifier?: string;
  eligible: boolean;
  authorized: boolean;
}

export interface ResolutionRequest {
  requestId: string;
  requestState: RequestState;
  vaultState: VaultState;
  resolverMode: ResolverMode;
  serviceSupported: boolean;
  upstreamContextValid: boolean;
  expectedOrigin: string;
  expectedRpId: string;
  tabId: number;
  frameId: number;
  documentId: string;
  now: number;
  context?: LoginContext;
  candidates: readonly CredentialMetadata[];
}

export type ResolutionReason =
  | "resolver_disabled"
  | "service_unsupported"
  | "missing_hint"
  | "invalid_context"
  | "vault_locked"
  | "no_exact_match"
  | "ambiguous_match"
  | "unauthorized_candidate"
  | "internal_error"
  | "cancelled"
  | "expired"
  | "superseded";

export type ResolutionDecision =
  | {
      kind: "preselect";
      credentialId: string;
      matchCount: 1;
    }
  | {
      kind: "suggest";
      credentialIds: readonly string[];
      matchCount: number;
    }
  | {
      kind: "manual";
      reason: "ambiguous_match" | "no_exact_match";
      eligibleCredentialIds: readonly string[];
      matchCount: number;
    }
  | {
      kind: "no-match";
      eligibleCredentialCount: number;
    }
  | {
      kind: "fallback";
      reason:
        | "resolver_disabled"
        | "service_unsupported"
        | "missing_hint"
        | "internal_error";
    }
  | {
      kind: "unlock";
    }
  | {
      kind: "reject";
      reason: "invalid_context" | "unauthorized_candidate";
    }
  | {
      kind: "cancel";
      reason: "cancelled" | "expired" | "superseded";
    };

export interface DiagnosticEvent {
  event: "resolution_finished";
  outcome:
    | "preselected"
    | "suggested"
    | "manual_selection"
    | "no_match"
    | "fallback"
    | "unlock_required"
    | "rejected"
    | "cancelled";
  reason?: ResolutionReason;
  eligibleCandidateCount: number;
  matchCount: number;
}

export interface ResolutionResponse {
  decision: ResolutionDecision;
  diagnostic: DiagnosticEvent;
}

const MAX_ACCOUNT_IDENTIFIER_LENGTH = 320;

function isUsableIdentifier(value: string | undefined): value is string {
  return (
    typeof value === "string" &&
    value.length > 0 &&
    value.length <= MAX_ACCOUNT_IDENTIFIER_LENGTH &&
    !/[\u0000-\u001f\u007f]/u.test(value)
  );
}

function isBoundToCurrentRequest(
  context: LoginContext,
  request: ResolutionRequest,
): boolean {
  return (
    context.requestId === request.requestId &&
    context.tabId === request.tabId &&
    context.frameId === request.frameId &&
    context.documentId === request.documentId &&
    context.origin === request.expectedOrigin &&
    context.rpId === request.expectedRpId &&
    context.capturedAt <= request.now &&
    request.now <= context.expiresAt &&
    isUsableIdentifier(context.accountHint)
  );
}

function getCurrentCandidates(
  request: ResolutionRequest,
): {
  candidates: CredentialMetadata[];
  hasUnauthorizedMatchingCandidate: boolean;
} {
  const validCandidates = request.candidates.filter(
    (candidate) =>
      candidate.rpId === request.expectedRpId &&
      typeof candidate.credentialId === "string" &&
      candidate.credentialId.length > 0,
  );

  const authorizedCandidates = validCandidates.filter(
    (candidate) => candidate.eligible && candidate.authorized,
  );
  const hasUnauthorizedMatchingCandidate = validCandidates.some(
    (candidate) =>
      isUsableIdentifier(request.context?.accountHint) &&
      candidate.accountIdentifier === request.context?.accountHint &&
      (!candidate.eligible || !candidate.authorized),
  );

  const byCredentialId = new Map<string, CredentialMetadata>();
  for (const candidate of authorizedCandidates) {
    const existing = byCredentialId.get(candidate.credentialId);
    if (!existing) {
      byCredentialId.set(candidate.credentialId, candidate);
      continue;
    }

    // Conflicting metadata for one credential is retained as separate
    // candidates so the resolver cannot silently choose one interpretation.
    if (existing.accountIdentifier !== candidate.accountIdentifier) {
      byCredentialId.set(candidate.credentialId + ":conflict", candidate);
    }
  }

  return {
    candidates: [...byCredentialId.values()],
    hasUnauthorizedMatchingCandidate,
  };
}

function createDiagnostic(
  decision: ResolutionDecision,
  eligibleCandidateCount: number,
  matchCount: number,
): DiagnosticEvent {
  const outcomeByKind: Record<ResolutionDecision["kind"], DiagnosticEvent["outcome"]> = {
    preselect: "preselected",
    suggest: "suggested",
    manual: "manual_selection",
    "no-match": "no_match",
    fallback: "fallback",
    unlock: "unlock_required",
    reject: "rejected",
    cancel: "cancelled",
  };

  const reason =
    decision.kind === "fallback"
      ? decision.reason
      : decision.kind === "manual"
        ? decision.reason
        : decision.kind === "reject"
          ? decision.reason
          : decision.kind === "unlock"
            ? "vault_locked"
            : decision.kind === "cancel"
              ? decision.reason
              : decision.kind === "no-match"
                ? "no_exact_match"
                : undefined;

  return {
    event: "resolution_finished",
    outcome: outcomeByKind[decision.kind],
    reason,
    eligibleCandidateCount,
    matchCount,
  };
}

export function resolveCredential(
  request: ResolutionRequest,
): ResolutionResponse {
  if (
    request.requestState !== "active" ||
    !request.upstreamContextValid
  ) {
    const decision: ResolutionDecision =
      request.requestState === "active"
        ? { kind: "reject", reason: "invalid_context" }
        : { kind: "cancel", reason: request.requestState };
    return {
      decision,
      diagnostic: createDiagnostic(decision, 0, 0),
    };
  }

  if (request.vaultState === "locked") {
    const decision: ResolutionDecision = { kind: "unlock" };
    return {
      decision,
      diagnostic: createDiagnostic(decision, 0, 0),
    };
  }

  if (request.resolverMode === "standard") {
    const decision: ResolutionDecision = {
      kind: "fallback",
      reason: "resolver_disabled",
    };
    return {
      decision,
      diagnostic: createDiagnostic(decision, 0, 0),
    };
  }

  if (!request.serviceSupported) {
    const decision: ResolutionDecision = {
      kind: "fallback",
      reason: "service_unsupported",
    };
    return {
      decision,
      diagnostic: createDiagnostic(decision, 0, 0),
    };
  }

  if (!request.context) {
    const decision: ResolutionDecision = {
      kind: "fallback",
      reason: "missing_hint",
    };
    return {
      decision,
      diagnostic: createDiagnostic(
        decision,
        request.candidates.length,
        0,
      ),
    };
  }

  if (!isUsableIdentifier(request.context.accountHint)) {
    const decision: ResolutionDecision = {
      kind: "fallback",
      reason: "missing_hint",
    };
    return {
      decision,
      diagnostic: createDiagnostic(
        decision,
        request.candidates.length,
        0,
      ),
    };
  }

  if (!isBoundToCurrentRequest(request.context, request)) {
    const decision: ResolutionDecision = {
      kind: "reject",
      reason: "invalid_context",
    };
    return {
      decision,
      diagnostic: createDiagnostic(
        decision,
        request.candidates.length,
        0,
      ),
    };
  }

  const current = getCurrentCandidates(request);
  const exactMatches = current.candidates.filter(
    (candidate) => candidate.accountIdentifier === request.context?.accountHint,
  );

  if (current.hasUnauthorizedMatchingCandidate && exactMatches.length === 0) {
    const decision: ResolutionDecision = {
      kind: "reject",
      reason: "unauthorized_candidate",
    };
    return {
      decision,
      diagnostic: createDiagnostic(
        decision,
        current.candidates.length,
        0,
      ),
    };
  }

  if (exactMatches.length === 1 && request.resolverMode === "preselect") {
    const decision: ResolutionDecision = {
      kind: "preselect",
      credentialId: exactMatches[0].credentialId,
      matchCount: 1,
    };
    return {
      decision,
      diagnostic: createDiagnostic(
        decision,
        current.candidates.length,
        exactMatches.length,
      ),
    };
  }

  if (exactMatches.length > 0 && request.resolverMode === "suggest") {
    const decision: ResolutionDecision = {
      kind: "suggest",
      credentialIds: exactMatches.map((candidate) => candidate.credentialId),
      matchCount: exactMatches.length,
    };
    return {
      decision,
      diagnostic: createDiagnostic(
        decision,
        current.candidates.length,
        exactMatches.length,
      ),
    };
  }

  if (exactMatches.length > 1) {
    const decision: ResolutionDecision = {
      kind: "manual",
      reason: "ambiguous_match",
      eligibleCredentialIds: current.candidates.map(
        (candidate) => candidate.credentialId,
      ),
      matchCount: exactMatches.length,
    };
    return {
      decision,
      diagnostic: createDiagnostic(
        decision,
        current.candidates.length,
        exactMatches.length,
      ),
    };
  }

  if (exactMatches.length === 0 && current.candidates.length > 0) {
    const decision: ResolutionDecision = {
      kind: "no-match",
      eligibleCredentialCount: current.candidates.length,
    };
    return {
      decision,
      diagnostic: createDiagnostic(
        decision,
        current.candidates.length,
        0,
      ),
    };
  }

  const decision: ResolutionDecision = {
    kind: "no-match",
    eligibleCredentialCount: 0,
  };
  return {
    decision,
    diagnostic: createDiagnostic(decision, 0, 0),
  };
}

export function safelyResolveCredential(
  request: ResolutionRequest,
): ResolutionResponse {
  try {
    return resolveCredential(request);
  } catch {
    const decision: ResolutionDecision = {
      kind: "fallback",
      reason: "internal_error",
    };
    return {
      decision,
      diagnostic: createDiagnostic(decision, 0, 0),
    };
  }
}

export class CredentialIndex {
  private readonly metadataByAccount = new Map<string, CredentialMetadata[]>();
  private currentVersion = 0;

  constructor(metadata: readonly CredentialMetadata[] = []) {
    this.replace(metadata);
  }

  get version(): number {
    return this.currentVersion;
  }

  get size(): number {
    return [...this.metadataByAccount.values()].reduce(
      (total, credentials) => total + credentials.length,
      0,
    );
  }

  replace(metadata: readonly CredentialMetadata[]): void {
    this.metadataByAccount.clear();
    for (const candidate of metadata) {
      if (
        !candidate.eligible ||
        !candidate.authorized ||
        candidate.rpId.length === 0 ||
        !isUsableIdentifier(candidate.accountIdentifier)
      ) {
        continue;
      }

      const current = this.metadataByAccount.get(candidate.accountIdentifier) ?? [];
      current.push({ ...candidate });
      this.metadataByAccount.set(candidate.accountIdentifier, current);
    }
    this.currentVersion += 1;
  }

  invalidate(): void {
    this.metadataByAccount.clear();
    this.currentVersion += 1;
  }

  find(
    accountIdentifier: string,
    rpId?: string,
  ): readonly CredentialMetadata[] {
    if (!isUsableIdentifier(accountIdentifier)) {
      return [];
    }
    return (this.metadataByAccount.get(accountIdentifier) ?? [])
      .filter((candidate) => !rpId || candidate.rpId === rpId)
      .map((candidate) => ({ ...candidate }));
  }
}

export function diagnosticDoesNotContainSensitiveFields(
  diagnostic: DiagnosticEvent,
): boolean {
  const serialized = JSON.stringify(diagnostic);
  return !/(account|email|credentialId|origin|rpId|challenge|token|secret|key)/iu.test(
    serialized,
  );
}
