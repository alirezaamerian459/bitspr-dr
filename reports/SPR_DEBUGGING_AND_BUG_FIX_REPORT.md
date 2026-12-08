# SPR debugging and bug-fix report

Date: 2026-12-08

## Fixed defect: stale native-transfer state

### Symptom

The synthetic native-transfer test consumed an authorization, but completion reported that the
authorization was still not consumable.

### Reproduction

1. Authorize a native transfer.
2. Call `ConsumeAsync`, which performs an atomic `ExecuteUpdateAsync`.
3. Call `CompleteAsync` on the same scoped EF context.
4. Completion reads the old tracked `Issued` entity and fails.

### Root cause

EF Core bulk updates bypass the change tracker. The authorization row loaded during authorization
remained tracked with its pre-consume state.

### Correction

`CompleteAsync` and `FailAsync` now read the authorization row with `AsNoTracking()`. Exact completion
replays remain idempotent; conflicting evidence remains rejected.

### Regression evidence

`Spre.NativeTransfer.Checks` now passes 15 assertions, including atomic consume, completion,
replay, duplicate rejection, destination assignment, feature-flag-off behavior, automatic CEO
request creation and reopening through the existing Transfer action.

## Additional integration correction

Automatic CEO Master Vault request creation is now raised after an approved employee native binding
observation when `SPRE_ENABLE_NATIVE_COPY=true`. It creates only a pending control-plane transfer;
the native client still requires both legitimate vaults to be available and unlocked. The existing
Transfer action reopens that exact pending request rather than creating a duplicate.

## Other defects not confirmed

The source review and automated tests did not demonstrate another reproducible application logic
defect. Live provider behavior, browser offline behavior and dependency vulnerabilities remain
unverified/review-gated rather than falsely marked fixed.

## Fixed defect: interrupted transfer retry

### Symptom

After a native copy was interrupted or partially completed, pressing the existing Transfer action
could be rejected as a duplicate instead of resuming the same transfer.

### Root cause

`PrepareAsync` treated any pending or verified item as a new-request conflict. It did not recognize
an exact existing transfer as safe retry work, and full-vault requests could not exclude items
already covered by an earlier individual transfer.

### Correction

Exact active transfers now reopen without creating another transfer. Full-vault retries create work
only for credential/destination pairs not already pending or verified. The portal skips items that
are already verified before requesting another native authorization.

The portal also refreshes its transfer view after partial native work, making failed item state
visible immediately and allowing the exact retry path without a manual page reload.

### Regression evidence

Application checks now cover exact individual retry and full-vault overlap handling. Native transfer
checks pass 15 assertions. Source credentials remain untouched and duplicate destination ciphers
remain guarded by `NativeCredentialCopyService`.

## Fixed defect: Public Vault included the source account

Public distribution previously prepared a same-account destination for the credential creator.
Native copy correctly rejects that operation, which made a valid distribution appear partially
failed. Public Vault preparation now excludes employees who already have the credential assignment,
including the source, and the application regression suite verifies that behavior.
