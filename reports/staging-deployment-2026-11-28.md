# SPR Enterprise — Ubuntu staging deployment report

**Date:** 2026-11-28  
**Host:** `slave-03` (`192.168.8.151`)  
**Origin:** `https://slave-03.tail71f6ba.ts.net:8443`

## Result

SPR Enterprise staging is running on the dedicated Ubuntu server in a private LAN-bound Docker Compose project. The service is healthy, automatically restarted by Docker, and the experimental managed authenticator remains disabled.

## Host inspection

- Ubuntu 26.04.1 LTS (`resolute`)
- SSH active on port 22
- 8 CPUs
- 5.2 GiB total RAM; approximately 4.6 GiB available during inspection
- 4 GiB swap, unused during inspection
- 98 GiB root filesystem; approximately 86 GiB free
- Only application-facing network interface: `192.168.8.151/24`
- Docker was not installed before preparation

## Docker preparation

- Docker Engine 29.10.1 installed from Docker's official Ubuntu repository.
- Docker Compose plugin v5.8.1 installed.
- Docker service enabled and active.
- `thunder` can run Docker through the `docker` group.
- Temporary Python/SQLite helper image used for recovery inspection was removed after use.

## Deployment

- Existing `enterprise/deploy/compose.yaml` and `Dockerfile` reused.
- Image built successfully as `spre-local:staging-20261128`.
- Compose validation passed.
- Active Compose project: `spre-stage2`.
- Persistent volumes: `spre-stage2_spre_data` and `spre-stage2_spre_keys`.
- Published endpoint is bound specifically to `192.168.8.151:8443`; it is not published on loopback or an additional public interface.
- Container restart policy: `unless-stopped`.
- Read-only container root filesystem enabled.
- All Linux capabilities dropped.
- `no-new-privileges` enabled.
- Container health status: `healthy`.
- Application health-check command returned success.
- Managed credential operations: `false`.
- No production credentials were deployed.

## HTTPS

- A staging-only private CA and server certificate were generated.
- Server certificate SANs cover `slave-03`, `slave-03.tail71f6ba.ts.net`, and `192.168.8.151`.
- The CA was repaired with proper CA key-usage/basic-constraints extensions after strict Python validation identified the initial certificate deficiency.
- TLS 1.3 handshake and certificate verification passed from Ubuntu and Windows using the CA file; Windows OpenSSL reported `Verify return code: 0 (ok)`.
- A Windows HTTPS request to `/` returned `HTTP/1.1 200 OK` and the SPR dashboard HTML.
- The CA certificate is available locally at `.local/spre-root-ca.crt` for trust installation.

## Synthetic employee verification

The server-side disposable smoke test passed without printing credentials, MFA secrets, tokens, or raw responses:

- CEO password login.
- CEO MFA enrollment and completion.
- CEO administrator role verification.
- Synthetic employee creation (`201`).
- Temporary-password change (`204`).
- Employee MFA enrollment and completion.
- Employee role verification.
- Employee organization-employee listing denied (`403`).
- Employee own-activity access allowed (`200`).
- CEO suspension of the synthetic employee (`200`).
- Suspended employee login denied (`401`).

The synthetic employee remains suspended for staging inspection.

## Backup and recovery

- Encrypted recovery bundle created successfully: `staging-20261128.sprebundle` (approximately 331 KiB).
- Bundle creation verified the SQLite snapshot, migration state, key ring, protection certificate, and protected assets.
- Bundle restored successfully into a separate `recovery-test-20261128` directory.
- Restore lockdown metadata confirms sessions/devices are invalidated, other members are suspended, and the recovery administrator must change the temporary password and enroll MFA.
- Live staging volumes were not deleted. The earlier test project volumes remain preserved and stopped; the fresh `spre-stage2` volumes are active.
- Backup passphrase remains only in the protected server secrets directory and was not printed or committed.

## Remaining blockers / user actions

1. Install `.local/spre-root-ca.crt` into the Windows/Chrome trusted-root store, then repeat the dashboard visit at the HTTPS origin. Employee devices will need the same trusted CA or an organization-approved internal CA.
2. Open the dashboard as `ceo` and read the bootstrap password locally on Ubuntu from the protected file; do not send it in chat. Enroll TOTP and save the one-use recovery codes privately.
3. Do not enable managed credentials yet. Live PSN/Microsoft compatibility and the independent security/protocol review are still outstanding.
4. Decide whether to add a host firewall rule restricting TCP 8443 to the approved LAN/VPN ranges. The container is already bound only to `192.168.8.151`.
5. Complete employee rollout policies, external audit retention, monitoring/alerting, off-host backup copying, rotation/rollback rehearsals, licensing review, and production authorization.

## Access cleanup

The temporary SSH deployment key used for preparation was removed from the Ubuntu account and its local private/public key files were deleted after deployment verification. The project-local known-hosts file remains as a non-secret record of the verified server host key.

## Important scope note

This is a private staging deployment, not production approval. The local management API, dashboard, recovery tooling, and automated tests are operational; central provider passkey registration/signing remains experimental and disabled by default.
