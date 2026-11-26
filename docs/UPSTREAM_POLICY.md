# Upstream and Git policy

Bitwarden Clients is the selected foundation for the current prototype. The official repository is checked out in the dedicated `bitwarden-clients/` directory at the pinned revision recorded in `docs/PROJECT_STATUS.md`. Do not update, publish or alter the upstream baseline without an explicit review of the resulting diff.

## Acquisition and analysis

1. Inspect workspace instructions and local changes.
2. After authorization, clone the official Clients repository at https://github.com/bitwarden/clients.git into the dedicated directory or use an owner-supplied verified checkout.
3. Select a stable browser-extension release. Record source URL, release, tag, full commit, tag verification, checkout path, status and remotes.
4. Preserve the upstream tree, license files and notices. Keep the SPR documentation workspace separate from upstream source.
5. Record runtime tools, package manager, lockfiles, SDK dependencies, browser-extension paths, build commands and test commands from the pinned revision.
6. Review the actual browser-extension manifest, content/page boundary, background or service worker, messaging, FIDO2 and WebAuthn lifecycle, candidate filtering, selection, cancellation, lock/sync and organization or collection authorization. Trace enough registration and assertion to document trust boundaries.
7. Map revision-pinned paths and symbols without recording credentials, identifiers, raw requests or personal data. Mark unknowns explicitly.
8. Compare the proposed adapter with the smallest supported upstream seam. Defer automation if a safe seam cannot be established.

The unmodified baseline must be built and tested only after separate owner authorization. Record environment, versions, commands, actual outputs, limitations and comparisons for enabled, disabled, unsupported-service and resolver-failure paths. Source mapping, license review and baseline validation remain incomplete without evidence.

## Licensing and distribution

At the selected revision, inspect the repository's license files, headers and commercial boundary, dependencies, notices, trademarks, extension distribution requirements and redistribution obligations. Bitwarden client licensing can differ by path, so do not assume that a public repository or a no-cost service implies unrestricted redistribution. Review future Vaultwarden licensing and compatibility separately. Record unclear obligations for owner review.

## Branches and changes

| Branch | Purpose |
| --- | --- |
| main | Stable approved state |
| feature/spr-* | Focused resolver work |
| fix/spr-* | Defect correction |
| security/spr-* | Security correction |
| release/* | Approved release preparation |
| upstream-sync/* | Controlled upstream update |

Use small conventional commits such as docs(spr): record architecture decisions, feat(spr): add approved resolver functionality, test(spr): cover ambiguous matches, and fix(spr): correct verified resolution defect. Protect main, require peer review, preserve unrelated work, and avoid generated artifacts unless the selected upstream convention requires them. Never push, publish, deploy or create remote resources without authorization.

## Quality gates

Plan formatting, lint, type checking, tests, dependency integrity and security review, extension build validation, browser regression and compatibility checks. Keep lockfiles reproducible. Review controlled upstream updates against the pinned baseline and rerun affected gates.

References: [Bitwarden Clients](https://github.com/bitwarden/clients), [contributing documentation](https://contributing.bitwarden.com/), [Clients license](https://github.com/bitwarden/clients/blob/main/LICENSE.txt), [Vaultwarden](https://github.com/dani-garcia/vaultwarden).
