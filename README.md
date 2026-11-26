# Smart Passkey Resolver

Smart Passkey Resolver (SPR) is a proposed addition to the Bitwarden browser extension. It would use the account email entered during a user-initiated sign-in to preselect one eligible passkey, then hand control to Bitwarden for confirmation and authentication.

| Project | Status |
| --- | --- |
| Version | 0.2.0 implementation prototype |
| Active phase | Upstream FIDO2 integration prototype |
| Architecture and development plan | Implemented for review |
| Bitwarden/browser integration | Implemented in the pinned checkout under `bitwarden-clients/` |
| Domain prototype | Implemented with synthetic tests and upstream resolver tests |
| Initial targets | Windows, Chrome, Edge, PlayStation Network and Microsoft Outlook |
| Licensing objective | No mandatory paid software subscriptions. Feasibility is pending revision-specific review. |

## Review the proposal

1. Read the [project specification](docs/PROJECT_SPECIFICATION.md) and [architecture](docs/ARCHITECTURE.md).
2. Review the [security policy](docs/SECURITY_POLICY.md), [technology stack](docs/TECHNOLOGY_STACK.md), and [proposed decisions](docs/decisions/).
3. Check the [roadmap](planning/roadmap.md), [project status](docs/PROJECT_STATUS.md), and [upstream analysis report](reports/phase-02-upstream-analysis.md).

## Continue work

Start with [AGENTS.md](AGENTS.md), then open [project status](docs/PROJECT_STATUS.md) for the current scope and evidence. The [domain prototype report](reports/domain-core-prototype.md) records the pure matching logic; the [upstream analysis report](reports/phase-02-upstream-analysis.md) records the verified Bitwarden integration and validation commands.
