# Enterprise security boundary

Status: design pending independent review. The current domain prototype contains no passwords, tokens or private keys.

SEC01–SEC03: A future API must authenticate each employee independently and derive the actor from its server session. All authorization is server-side and denied by default. The key-management boundary must use reviewed components, protected storage, separate operator authority, rotation and recovery. It may not expose private keys to employee clients or offer an unrestricted signing endpoint. TLS, secret management, private service networking and encrypted backups are mandatory before deployment.

SEC04–SEC06: Audit stable actor and target IDs, safe action/result codes and UTC timestamps. Protect audit integrity and privacy. Test malicious clients, replay, stale sessions, cross-organization references, admin compromise, database/backup theft and outages. Suspension and deletion cannot revoke independently established PSN/Microsoft sessions or legacy copied credentials; provider-supported offboarding is a separate workflow.

No production key custody or central WebAuthn operation is approved without provider compatibility evidence and independent security review.
