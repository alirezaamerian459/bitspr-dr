# ADR-011 — Separate enterprise management track

Status: Proposed, owner review pending.

The working SPR extension selects eligible local Bitwarden passkeys. The v3 requirements add independent employee identities, server authorization and company-owned credentials. Implement these in a separate enterprise track to preserve the current extension and avoid treating client UI controls as access control. The first .NET domain module has no signing or key custody. This proposal revisits ADR-009 and ADR-010 for the new project without changing their initial SPR scope.
