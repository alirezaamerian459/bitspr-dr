# SPR release and rollback plan

Date: 2026-12-08  
Status: prepared in isolation; rollback rehearsal not yet verified

## Release artifacts

- Backend: .NET 10 Release build from the current working tree.
- Chrome package: `.local/extension-release/spr-bitwarden-extension.zip`
- Chrome SHA-256: `a2a6b75fc1fd354797678191d7786b072ff627bfef93ddec44279c9da8d8ab2b`
- Linken Sphere package: `.local/extension-release/spr-linken-sphere.zip`
- Linken Sphere SHA-256: `153ae8577bb95844aa23705f1ad7b62a0a39184ed65b2f72937730b86fd1943d`
- Stable extension ID: `opbbcfbokiadipbagjhabnmhonholapi`
- Native-copy default: `SPRE_ENABLE_NATIVE_COPY=false`.
- Central signing: disabled.

## Deployment boundary

Do not restart the Ubuntu deployment, apply production migrations, replace employee extensions or
enable native-copy mode until live acceptance, independent security/licensing review, rollback
rehearsal and explicit owner approval are complete.

## Approved deployment sequence

1. Freeze and verify a writable Git checkpoint or approved backup.
2. Verify backend, migration and extension checksums.
3. Back up the production database and key/protection storage off-host.
4. Apply the migration first in isolated staging and verify records.
5. Deploy the matching backend image with native-copy disabled.
6. Verify CEO/employee login and original provider authentication.
7. Enable native-copy only after owner approval and staged acceptance.
8. Distribute the extension package only through the reviewed employee process.

## Rollback sequence

1. Disable native-copy mode.
2. Stop accepting new transfer requests.
3. Restore the previous backend image/configuration.
4. Restore the previous database and protection assets from the verified backup if required.
5. Restore the previous extension package and managed policy.
6. Restart the service and verify health, CEO login, employee login and native provider auth.
7. Reconcile or cancel any pending transfer rows; do not delete provider credentials blindly.
8. Record the incident and retain audit evidence.

## Current rollback status

Synthetic backup/recovery passes, but this release-specific sequence has not been rehearsed on an
isolated deployment. Production rollback readiness is therefore **BLOCKED**.
