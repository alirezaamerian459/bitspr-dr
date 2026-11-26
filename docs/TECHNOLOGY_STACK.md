# Technology stack

**Status · Proposed. Verify the actual dependency graph and commands in Phase 02.**

| Concern | Proposed choice | Reason |
| --- | --- | --- |
| Client foundation | Appropriately licensed Bitwarden browser extension | Reuse the existing vault, credential provider, and approval flow. |
| Language and UI | TypeScript and upstream Angular | Match upstream architecture and conventions. |
| Browser integration | WebExtensions APIs and Manifest V3 for Windows Chrome and Edge | Use the Chromium extension architecture and verify manifest details against the selected release. |
| Authentication | WebAuthn and FIDO2 through existing Bitwarden services | Retain upstream request validation, signing and user verification. |
| State | Existing Bitwarden services and RxJS, where used upstream | Reuse account, vault, and synchronization lifecycle signals. |
| Data | Existing encrypted vault and in-memory TypeScript lookup structures | Limit extra structures to ephemeral metadata. |
| Unit and integration testing | Test runner and configurations at the selected upstream revision | Preserve reproducibility and conventions. |
| Browser testing | Upstream harness or Playwright where supported | Exercise user-visible paths and browser lifecycle behavior. |
| Tooling | Upstream package manager, lockfile and build toolchain | Pin the exact versions and feature flags after revision selection. |
| Git and CI | Git and the approved local CI or GitHub Actions workflow | Run reproducible, reviewable verification. |
| Future server | Vaultwarden, assessed separately | Keep backend hosting independent of the resolver. |

Phase 02 records the revision, package manager, runtime versions, setup and build commands, test commands, build flags, relevant source paths, and dependency license findings. Application directories, build workflows and a project license file belong with the selected upstream baseline and confirmed obligations.

SPR matching is local and deterministic. Its initial design requires the existing vault and extension runtime without a new database, Redis, Kubernetes, microservices, message broker, AI model or separate backend API. A Bitwarden Cloud test vault is an option for authorized testing. Vaultwarden is a future integration target.

## References

- [Bitwarden Clients](https://github.com/bitwarden/clients)
- [Bitwarden contributing documentation](https://contributing.bitwarden.com/)
- [W3C Web Authentication](https://www.w3.org/TR/webauthn-3/)
- [Vaultwarden](https://github.com/dani-garcia/vaultwarden)
