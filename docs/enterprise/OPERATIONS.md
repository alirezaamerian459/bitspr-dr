# Operations and hosting plan

Status: proposed; no server is deployed.

OPS01–OPS09: Target portability across local development, an organization-controlled Linux PC and a VPS using the same reviewed package. Docker Compose, HTTPS and a private database/key network are candidates. Actual host sizing, TLS endpoint provisioning and network topology require tests. CEO workstation uptime must not be a dependency. Outages deny managed credential operations.

Backups must be encrypted, independent and restored in an isolated environment. Restore must preserve revocations and not resurrect removed access. Physical hosts need reliable power/network, restart, patching and restricted local administration. VPS hosting has separate provider and snapshot trust concerns. Migration requires one authoritative service at a time and verified key portability. RPO/RTO and million-credential capacity are targets, not measurements.

## Local encrypted SQLite snapshot tool

`enterprise/tools/Spre.Backup` creates an online-consistent SQLite snapshot and encrypts it with AES-256-GCM. A random 16-byte salt and 12-byte nonce are stored with the authenticated ciphertext; the key is derived from an independently supplied passphrase using PBKDF2-SHA256 (600,000 iterations). Restore authenticates the file, runs `PRAGMA integrity_check`, and writes only to a new database path. It refuses to overwrite a database. The tool currently caps snapshots at 256 MiB.

Build with `dotnet build enterprise/tools/Spre.Backup/Spre.Backup.csproj`. Set `SPRE_BACKUP_PASSPHRASE` from a private interactive secret source, then run `dotnet run --project enterprise/tools/Spre.Backup/Spre.Backup.csproj --no-build -- backup <source.db> <new-backup.spre>` or `restore <backup.spre> <new-database.db>`. Do not put the passphrase on a command line or in a script, log, or repository. Store it separately from the encrypted backup. Run `dotnet run --project enterprise/test/Spre.Backup.Checks/Spre.Backup.Checks.csproj --no-restore` for synthetic encryption and restore checks.

This is a development tool, not a complete backup program. It creates a temporary plaintext snapshot in the output directory during backup and a temporary plaintext database during restore. The host must provide protected storage and restrict local access; normal deletion does not guarantee secure erasure. No scheduled retention, off-host storage, full enterprise-data restore, RPO/RTO measurement, cross-host migration, or production recovery rehearsal has been completed. The current database contains metadata and password/session hashes, not passkey private keys.

Restore now deletes all rows from the enterprise `Sessions` table before publishing the recovered database. Everyone must log in again; pre-backup bearer tokens cannot be revived. Synthetic recovery checks use the enterprise schema and verify that recorded suspension survives restoration. An older backup still contains older employee states, assignments and passwords: reconcile post-backup security changes before restarting access. This session reset does not solve rollback of permissions or provider sessions.
