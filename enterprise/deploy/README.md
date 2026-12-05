# Install and operate SPR Enterprise staging

This package runs the independent management service on a Linux VPS, an organization-controlled Linux PC, or a supported Linux container VM. The selected private Ubuntu staging host is operational and has passed the documented Linux HTTPS, recovery and supervised provider checks; production deployment remains unapproved. Managed company metadata operations are disabled by default; when enabled, the provider-facing path is the native Bitwarden authenticator. The experimental server-side signer remains separately disabled; read [ADR-014](../../docs/decisions/ADR-014-managed-authenticator-boundary.md) before enabling either compatibility path for disposable tests.

## Prepare the host

Use a maintained Linux OS and Docker Engine with Compose v2, restricted operator access, reliable power/storage/network and a stable HTTPS hostname. The CEO browser can close without stopping the server. For private access, make the hostname reachable over the approved VPN/private network. The default published address is loopback; deliberately choose the permitted interface/firewall rules on the target host. SQLite and the key ring are file volumes, with no public database port.

Provision a browser-trusted TLS PFX for the exact hostname and a separate RSA certificate PFX for Data Protection. Keep both private keys and password files outside the repository, Docker build context and shared employee storage. Preserve the protection certificate permanently for the existing key ring; replacing it is not a supported rotation procedure. Expiry is checked on startup. Use a reviewed certificate/key migration before replacement and monitor expiry. For portable recovery across Windows and Ubuntu, use a 32-character ASCII-alphanumeric protection-certificate password (a 32-character hexadecimal value is suitable); the recovery tool rejects longer or punctuation-containing values on Windows because the platform PFX importer cannot reliably load them.

Create a protected directory readable by container user `app` (UID 1654 in the pinned .NET image) containing:

- `tls.pfx` and `tls-password`
- `protection.pfx` and `protection-password`
- `bootstrap-password`, a unique administrator password of 15–1024 characters

The bootstrap password is used only when the database has no organization. Sign-in username is initially `ceo`; change it/password from My account after setup. Do not put passwords in environment.example or shell arguments. Host administrators and anyone who can read all recovery assets are trusted with organizational custody.

## Start staging

From this directory, copy `environment.example` to a private `staging.env`. Set the real `SPRE_PUBLIC_ORIGIN` (exact HTTPS authority), absolute protected secrets directory and a release label. Direct access uses port 8443. Keep `SPRE_ENABLE_MANAGED_CREDENTIALS=false` until isolated testing is intended. A reverse proxy deployment must preserve the configured Host and HTTPS connection; forwarded headers are not trusted automatically. TLS passthrough or direct HTTPS avoids introducing untested proxy assumptions.

```sh
docker compose --env-file staging.env config --quiet
docker compose --env-file staging.env build
docker compose --env-file staging.env up -d
docker compose --env-file staging.env ps
docker compose --env-file staging.env exec spre dotnet Spre.Api.dll --health-check
```

These commands are for the selected host; they were not run against a remote machine. Named database/key-ring volumes survive ordinary container replacement. The service runs without root, with read-only root storage, dropped capabilities, bounded temporary storage, restart policy, rotating container logs and a certificate-pinned local health probe. Validate `/health` externally using normal TLS verification. A healthy probe checks database connectivity; it does not prove provider compatibility or key recoverability. Monitor health, disk/volume growth, certificate expiry, denied requests and backup success externally; alert delivery is an operator responsibility.

Log in through the configured trusted origin and complete Windows Hello enrollment with the Windows profile that will use the company vault. New employees must finish their temporary-password change and Windows Hello enrollment; the CEO approves each pending device. HTTPS staging does not present a six-digit TOTP prompt. [User guide](../../docs/enterprise/USER_GUIDE.md).

## Connect the development extension

Build the pinned local client with `npm run build:chrome --workspace @bitwarden/browser` from `bitwarden-clients`. Load `bitwarden-clients/apps/browser/build` as an unpacked extension in an approved test Chrome profile. Use its actual 32-character extension ID. This package has not been signed or approved for employee distribution; retain upstream notices and perform the licensing/branding review before rollout.

Generate reviewable policy files with PowerShell 7:

```powershell
./New-ManagedPolicy.ps1 -ExtensionId <actual-extension-id> -ServerOrigin https://<company-host>:8443 -OutputDirectory <new-output-directory>
```

The script writes files only. A host administrator reviews/imports the Windows `.reg` under HKLM for Chrome, or installs the Linux JSON in `/etc/opt/chrome/policies/managed/`. It does not alter registry or browser policy automatically. Reload policies at `chrome://policy`, confirm `spreManagedMode` and `spreServerOrigin` under this exact extension, reload the extension and refresh both company/provider tabs. The generator's `-Disable` option emits managed mode false. Do not configure a server through untrusted employee input. See [Chromium policy documentation](https://new.chromium.org/administrators/configuring-policy-for-extensions/).

For external-vault staging, enable the company metadata flag while keeping `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=false`. The native Bitwarden authenticator creates and signs provider passkeys; SPR receives only non-secret ownership metadata and re-checks company authorization before native assertions. The guarded `toggle-managed-staging.sh` helper requires an explicit acknowledgement, backs up `staging.env`, validates the compose configuration and waits for a healthy replacement container:

```sh
chmod 700 ./toggle-managed-staging.sh
./toggle-managed-staging.sh --project spre-stage4 --env-file /home/thunder/spre-enterprise/staging.env enable --acknowledge-experimental
```

Disable it again after the test window, or whenever results are inconclusive:

```sh
./toggle-managed-staging.sh --project spre-stage4 --env-file /home/thunder/spre-enterprise/staging.env disable
```

Enroll a native company authenticator, obtain administrator approval and verify the current session with it. Syncable authenticators cannot be approved as unique devices. Connect the company extension from My account and keep that tab open. The extension obtains only a session token; each managed operation re-checks the approved device session, employee permissions and exact RP/origin rule. No employee needs the CEO password. Company mode fails closed when disconnected. Disable/quarantine/delete controls affect SPR metadata and future company authorization only; they do not remove a provider passkey or an already-established provider session.

The server-side signer is not enabled by the command above. It requires the separate explicit `SPRE_ENABLE_CENTRAL_AUTHENTICATOR=true` environment setting on an isolated staging host and must remain off for normal Microsoft/PSN testing.

### Linken Sphere package

The Linken Sphere package uses the same reviewed Manifest V3 build and stable extension identity; it is not a second authenticator or resolver. After the standard build, create a separately named package:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\enterprise\deploy\Package-LinkenSphere.ps1
```

The script creates `.local\extension-release\spr-linken-sphere.zip` and sidecars. Import the ZIP through Linken Sphere's desktop-session **Manage extensions** flow. Test only in an isolated, authorized session. Disable Linken Sphere extension-data cloud synchronization until storage isolation is independently reviewed. The package has not been claimed compatible until an actual Linken Sphere session passes the browser and WebAuthn matrix.

## Private employee download package

Build the reviewed extension once on the administrator/release PC; employees do not need Node.js or the Bitwarden source checkout. The packaging script creates a stable public extension key in the package and keeps the corresponding private identity under `.local\extension-identity` (ignored by Git). Back up that private identity securely; do not distribute or commit it. Every package rebuilt with that identity has the same extension ID:

```powershell
Set-Location C:\Users\<administrator>\Desktop\passkey
npm.cmd run build:chrome --workspace @bitwarden/browser
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\enterprise\deploy\Package-Extension.ps1
```

The script creates `.local\extension-release\spr-bitwarden-extension.zip`, a SHA-256 sidecar and an `.id` sidecar. Use the reported stable ID when generating the managed policy; do not reuse an ID from a path-based unpacked build. Copy the ZIP and both sidecars to the private Ubuntu host directory configured by `SPRE_EXTENSION_DOWNLOAD_DIRECTORY`, for example:

```powershell
scp .local\extension-release\spr-bitwarden-extension.zip thunder@<private-host>:/home/thunder/spre-enterprise/extension-downloads/
scp .local\extension-release\spr-bitwarden-extension.zip.sha256 thunder@<private-host>:/home/thunder/spre-enterprise/extension-downloads/
scp .local\extension-release\spr-bitwarden-extension.zip.id thunder@<private-host>:/home/thunder/spre-enterprise/extension-downloads/
```

After the directory is mounted by Compose, employees download `https://<company-host>:8443/downloads/spr-bitwarden-extension.zip` over the private LAN/VPN, verify the displayed SHA-256 against the sidecar, extract it, and use **chrome://extensions → Developer mode → Load unpacked** to select the extracted folder. This is the reviewed staging workflow; it is not a signed store or forced-install package. Keep the download directory non-secret and read-only to the container, and do not expose the endpoint publicly.

## Back up all custody assets

A database-only backup cannot recover protected credentials. Use `bundle-backup` to include consistent SQLite data, certificate-protected key ring and its protection PFX/password inside authenticated encryption. Provision `backup-passphrase` (at least 20 characters) in the protected secrets directory, and store an independent recovery copy separately. Prepare a restricted external backup directory writable by UID 1654; put a customized `manifest.json` there using `recovery-manifest.example.json`. Its origin must match the installation. Never place secrets or backups in the image context.

Set `SPRE_BACKUP_DIRECTORY` in the private env file, then run a maintenance container:

```sh
docker compose --env-file staging.env -f compose.yaml -f compose.maintenance.yaml run --rm --no-deps --entrypoint dotnet -e SPRE_BACKUP_PASSPHRASE_FILE=/run/secrets/backup-passphrase spre /backup/Spre.Backup.dll bundle-backup /backups/manifest.json /backups/new-backup.sprebundle
```

Choose a new output name each time. The tool verifies decryptability and public-key correspondence before publishing the bundle. Limit: 128 MiB database snapshot, 256 MiB serialized bundle, 128 key-ring files; these limits are not a large-installation backup claim. Temporary plaintext assets exist in protected temporary storage, and deletion does not guarantee secure erasure. Schedule backups/copy encrypted output off-host through your approved operations system; scheduling, retention and RPO/RTO are not configured by this package.

Audit history is retained indefinitely unless `SPRE_AUDIT_RETENTION_DAYS` is explicitly set to
30–3650. When enabled, the service deletes at most 10,000 events per hourly pass and continues on
the next pass; the deletion is not a substitute for an external tamper-evident audit sink. Test the
policy on an isolated copy before enabling it, and define the required legal/security retention
period with the organization owner.

## Restore and reconcile

Keep the authoritative service offline during a real recovery. Rehearse first on isolated volumes/host with managed mode disabled. Supply the stable ID of an existing administrator in the backup and a private new temporary-password file. The tool refuses existing restore directories:

```sh
docker compose --env-file staging.env -f compose.yaml -f compose.maintenance.yaml run --rm --no-deps --entrypoint dotnet -e SPRE_BACKUP_PASSPHRASE_FILE=/run/secrets/backup-passphrase spre /backup/Spre.Backup.dll bundle-restore /backups/new-backup.sprebundle /backups/new-restore <existing-admin-guid> /run/secrets/recovery-temporary-password
```

The restored directory contains `database.db`, `keys/`, `protection.pfx`, `protection-password` and `recovery.json`. Before starting an isolated recovered service, point explicit database, key-ring and protection settings to these assets and provision valid TLS separately. The designated administrator must change the temporary password and enroll Windows Hello again. Other employees are suspended; all devices, sessions, pending login challenges and pending operations are invalidated. Reconcile post-backup removals, revocations, assignments, RP rules and deleted credentials before any reactivation. Re-enroll/approve devices. Provider sessions require provider-supported termination independently. Never run two writable authoritative copies with the same key inventory.

## Upgrade and rollback

Back up and verify recovery before an upgrade. Record the old image ID and migration IDs. Stop the old writer, apply the new reviewed image and let EF apply pending migrations, then check health, MFA and authorized synthetic workflows before reopening access. Old `EnsureCreated` databases require one explicit `SPRE_ADOPT_LEGACY_SCHEMA=true` start; adoption refuses any schema that differs from the initial migration. Remove that setting afterward.

Code-only rollback is permitted only after verifying schema compatibility. Otherwise restore the complete pre-upgrade custody bundle into a new isolated location and reconcile access changes before switching authority. No production downgrade or remote rollback rehearsal has been completed. Do not delete volumes, key-ring files or wrapping certificates as an upgrade shortcut. Recovery and certificate rotation remain privileged operator workflows. Verify Windows Hello login and device approval after every rollback.
