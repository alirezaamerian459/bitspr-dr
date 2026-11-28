#!/usr/bin/env bash
set -Eeuo pipefail

usage() {
  cat >&2 <<'EOF'
Usage:
  toggle-managed-staging.sh --project PROJECT --env-file PATH disable
  toggle-managed-staging.sh --project PROJECT --env-file PATH enable --acknowledge-experimental

This helper is for an isolated HTTPS staging host only. It never enables managed
credentials without the explicit acknowledgement flag and always writes a
mode-specific backup of the environment file before changing it.
EOF
  exit 2
}

project=""
env_file=""
mode=""
acknowledged="false"

while (($#)); do
  case "$1" in
    --project)
      (($# >= 2)) || usage
      project="$2"
      shift 2
      ;;
    --env-file)
      (($# >= 2)) || usage
      env_file="$2"
      shift 2
      ;;
    enable|disable)
      [[ -z "$mode" ]] || usage
      mode="$1"
      shift
      ;;
    --acknowledge-experimental)
      acknowledged="true"
      shift
      ;;
    *)
      usage
      ;;
  esac
done

[[ -n "$project" && -n "$env_file" && -n "$mode" ]] || usage
[[ -f "$env_file" ]] || { echo "Environment file not found: $env_file" >&2; exit 1; }
[[ "$env_file" = /* ]] || { echo "Use an absolute environment-file path." >&2; exit 1; }

if [[ "$mode" = enable && "$acknowledged" != true ]]; then
  echo "Refusing to enable managed credentials without --acknowledge-experimental." >&2
  exit 1
fi

if [[ "$mode" = disable && "$acknowledged" = true ]]; then
  echo "The acknowledgement flag is only valid when enabling." >&2
  exit 1
fi

grep -Eq '^SPRE_PUBLIC_ORIGIN=https://' "$env_file" || {
  echo "Managed mode requires an HTTPS SPRE_PUBLIC_ORIGIN." >&2
  exit 1
}

umask 077
timestamp="$(date -u +%Y%m%dT%H%M%SZ)"
backup="${env_file}.before-managed-${mode}-${timestamp}"
cp --preserve=mode "$env_file" "$backup"
chmod 600 "$env_file" "$backup"

value=false
[[ "$mode" = enable ]] && value=true

if grep -q '^SPRE_ENABLE_MANAGED_CREDENTIALS=' "$env_file"; then
  sed -i -E "s/^SPRE_ENABLE_MANAGED_CREDENTIALS=.*/SPRE_ENABLE_MANAGED_CREDENTIALS=${value}/" "$env_file"
else
  printf '\nSPRE_ENABLE_MANAGED_CREDENTIALS=%s\n' "$value" >> "$env_file"
fi

compose=(docker compose -p "$project" --env-file "$env_file" -f "$(dirname "$env_file")/enterprise/deploy/compose.yaml")
"${compose[@]}" config --quiet
"${compose[@]}" up -d --force-recreate spre

container="$("${compose[@]}" ps -q spre)"
[[ -n "$container" ]] || { echo "The compose service did not produce a container." >&2; exit 1; }

for _ in {1..30}; do
  health="$(docker inspect --format '{{.State.Health.Status}}' "$container" 2>/dev/null || true)"
  case "$health" in
    healthy)
      printf 'Managed mode %s; container healthy. Previous env: %s\n' "$mode" "$backup"
      exit 0
      ;;
    unhealthy)
      echo "Container became unhealthy; previous env: $backup" >&2
      exit 1
      ;;
  esac
  sleep 2
done

echo "Timed out waiting for a healthy container; previous env: $backup" >&2
exit 1
