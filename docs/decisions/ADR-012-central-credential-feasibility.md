# ADR-012 — Gate central credential custody on evidence

Status: Proposed, feasibility unverified.

Central protected storage could give the company control of company credentials, but it may conflict with WebAuthn user presence, origin binding, provider behavior or client integration. Do not implement a generic remote signer or transfer locally generated private keys. Investigate supported PSN and Microsoft flows with authorized test accounts, document key protection and recovery, then obtain an independent security review before selecting an authenticator design. If infeasible, retain the current SPR flow and use provider-supported delegation and offboarding.
