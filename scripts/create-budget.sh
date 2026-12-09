#!/usr/bin/env bash
# Monthly cost alert on the current subscription. Alerts only: Azure never stops resources for a budget.
# Usage: scripts/create-budget.sh <amount> [alert-email]   (email defaults to the signed-in Azure user)
set -euo pipefail
amount=${1:?usage: create-budget.sh <amount> [alert-email]}
email=${2:-$(az account show --query user.name -o tsv)}
sub=$(az account show --query id -o tsv)
start=$(date +%Y-%m-01)
notif() { printf '"%s":{"enabled":true,"operator":"GreaterThan","threshold":%s,"thresholdType":"%s","contactEmails":["%s"]}' "$1" "$2" "$3" "$email"; }
body=$(cat <<JSON
{"properties":{"category":"Cost","amount":$amount,"timeGrain":"Monthly",
 "timePeriod":{"startDate":"${start}T00:00:00Z"},
 "notifications":{$(notif actual50 50 Actual),$(notif actual80 80 Actual),$(notif actual100 100 Actual),$(notif forecast100 100 Forecasted)}}}
JSON
)
az rest --method put \
  --url "https://management.azure.com/subscriptions/$sub/providers/Microsoft.Consumption/budgets/microservices-course?api-version=2023-05-01" \
  --body "$body" --query '{name:name, amount:properties.amount, timeGrain:properties.timeGrain, alerts:keys(properties.notifications)}' -o json
