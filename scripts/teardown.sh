#!/usr/bin/env bash
# Deletes every resource group tagged project=microservices-on-azure (or azd-env-name=<an env in .azure/>), and nothing else.
# Run at the end of every session. Usage: scripts/teardown.sh [--yes]
set -euo pipefail
groups=$(az group list --tag project=microservices-on-azure --query '[].name' -o tsv)
# Also this repo's azd environments: a provision that fails never reaches the postprovision hook that adds our tag.
for env in "$(dirname "$0")"/../.azure/*/; do
  if [ -d "$env" ]; then groups+=$'\n'$(az group list --tag azd-env-name="$(basename "$env")" --query '[].name' -o tsv); fi
done
groups=$(printf '%s\n' $groups | sort -u)
[ -z "$groups" ] && { echo "Nothing to tear down: no resource groups tagged project=microservices-on-azure."; exit 0; }
echo "Will delete:"; printf '  %s\n' $groups
[ "${1:-}" = "--yes" ] || { read -r -p "Type 'delete' to confirm: " ok; [ "$ok" = delete ] || { echo "Aborted."; exit 1; }; }
for g in $groups; do az group delete --name "$g" --yes --no-wait && echo "Deleting $g (runs in background)"; done
