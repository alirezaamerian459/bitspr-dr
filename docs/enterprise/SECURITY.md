# Enterprise security boundary

Status: local development prototype, independent review pending. The identity module stores salted password hashes and session token hashes; the credential tables contain metadata only. The system stores no passkey private keys.

SEC01–SEC03: The loopback API authenticates each employee independently and derives the actor from its server session. Management authorization is server-side and denied by default. The key-management boundary must use reviewed components, protected storage, separate operator authority, rotation and recovery. It may not expose private keys to employee clients or offer an unrestricted signing endpoint. TLS, MFA, secret management, private service networking and encrypted backups are mandatory before deployment.

SEC04–SEC06: Audit stable actor and target IDs, safe action/result codes and UTC timestamps. Protect audit integrity and privacy. Test malicious clients, replay, stale sessions, cross-organization references, admin compromise, database/backup theft and outages. Suspension and deletion cannot revoke independently established PSN/Microsoft sessions or legacy copied credentials; provider-supported offboarding is a separate workflow.

No production key custody or central WebAuthn operation is approved without provider compatibility evidence and independent security review.
