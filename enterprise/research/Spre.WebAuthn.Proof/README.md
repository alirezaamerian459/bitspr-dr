# Synthetic WebAuthn assertion proof

Run `dotnet run --project enterprise/research/Spre.WebAuthn.Proof/Spre.WebAuthn.Proof.csproj --no-restore` from the repository root.

This isolated program creates a disposable P-256 key and a synthetic WebAuthn assertion for `https://example.test`. It checks the RP ID hash, client-data type/origin/challenge, UP/UV flags, and ES256 signature, then rejects wrong RP, origin, challenge, and tampering. It does not read or write passkeys, expose an API, or touch PlayStation or Microsoft.

**It is not an authenticator design or production component.** Its `confirmedPresence` and `confirmedVerification` arguments are supplied by the caller. A remote service cannot truthfully set UP or UV merely because a client sends booleans. Before a server-held credential can be used, an independently reviewed client-to-server protocol must bind a genuine browser ceremony, approved device, fresh employee authorization, and a trustworthy user-presence/verification event. Registration, credential IDs, COSE keys, key protection, recovery, cancellation, provider policies, and extension integration are not implemented here.
