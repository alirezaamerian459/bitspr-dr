# Enterprise security boundary

Current (2026-12-01): HTTPS staging uses password plus native Windows Hello/WebAuthn user verification, hashed opaque sessions, device approval, per-operation native WebAuthn proof, exact RP/origin policy and authoritative permission checks. Read [ADR-014](../decisions/ADR-014-managed-authenticator-boundary.md) and [ADR-015](../decisions/ADR-015-windows-hello-employee-login.md) for the authenticator boundaries. Server operators remain trusted with custody. No production acceptance or independent review has occurred. Default managed mode is off.

Restoration suspends other members and invalidates devices/sessions before reconciliation. Local key deletion does not delete backup copies or provider registrations/sessions. Protection-certificate rotation, tamper-evident external audit storage, monitoring/incident drills and large-scale abuse testing remain open. Existing tests and advisory audits are development evidence, not an independent security certification.

## Historical security boundary (superseded)

Status: local development prototype, independent review pending. The identity module stores salted password hashes and session token hashes; the credential tables contain metadata only. The system stores no passkey private keys.

SEC01–SEC03: The loopback API authenticates each employee independently and derives the actor from its server session. Management authorization is server-side and denied by default. The key-management boundary must use reviewed components, protected storage, separate operator authority, rotation and recovery. It may not expose private keys to employee clients or offer an unrestricted signing endpoint. TLS, Windows Hello device approval, secret management, private service networking and encrypted backups are mandatory before deployment.

SEC04–SEC06: Audit stable actor and target IDs, safe action/result codes and UTC timestamps. Protect audit integrity and privacy. Test malicious clients, replay, stale sessions, cross-organization references, admin compromise, database/backup theft and outages. The company public vault shares authorization metadata with active employees; it does not hold or replicate native Bitwarden private keys. An employee without the corresponding local native credential still cannot complete provider authentication. Suspension and deletion cannot revoke independently established PSN/Microsoft sessions or legacy copied credentials; provider-supported offboarding is a separate workflow.

No production key custody or central WebAuthn operation is approved without provider compatibility evidence and independent security review.
