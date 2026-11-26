# Operations and hosting plan

Status: proposed; no server is deployed.

OPS01–OPS09: Target portability across local development, an organization-controlled Linux PC and a VPS using the same reviewed package. Docker Compose, HTTPS and a private database/key network are candidates. Actual host sizing, TLS endpoint provisioning and network topology require tests. CEO workstation uptime must not be a dependency. Outages deny managed credential operations.

Backups must be encrypted, independent and restored in an isolated environment. Restore must preserve revocations and not resurrect removed access. Physical hosts need reliable power/network, restart, patching and restricted local administration. VPS hosting has separate provider and snapshot trust concerns. Migration requires one authoritative service at a time and verified key portability. RPO/RTO and million-credential capacity are targets, not measurements.
