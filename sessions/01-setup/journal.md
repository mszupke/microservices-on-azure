# Session 01: Setup and cost guardrails

- **Date:** 2026-12-09
- **Module / patterns:** Module 0, no patterns (foundation)
- **Book chapters:** none for this module

## Before: my prediction
Quiz: when spending hits 100% of a monthly budget of 20, what does Azure do to running resources?

My answer: "Scales them to zero - we should stop resources when learning session ended to not pay when they are not used"

**Actual:** nothing. Budgets only send alerts; resources keep running and billing. Stopping is our job, so we built the teardown script (my instinct was right, the mechanism was wrong).

## What we built
Tooling and guardrails, no services yet. Code tag: `module-00-end`.
- `global.json` pins .NET SDK 10.0.302 (LTS). The 11 preview is installed but stays out of this project.
- `azd` 1.40.1 installed and set to reuse the `az login` session (`auth.useAzCliAuth`), so one sign-in covers both.
- `scripts/create-budget.sh <amount>`: monthly subscription budget with alerts at 50/80/100% actual and 100% forecast. No IDs or emails in the script; it reads them from the signed-in session.
- `scripts/teardown.sh`: deletes only resource groups tagged `project=microservices-on-azure`, after asking for confirmation.
- Region: **Sweden Central**.

## What broke
| Planned or surprise | What happened | Why | Fix |
|---|---|---|---|
| Planned | Created one tagged and one untagged resource group, then ran teardown | To prove the tag scoping | The tagged group was deleted; the untagged control survived. Scoping works |
| Surprise | Every `az` command prints `SyntaxWarning: "\/" is an invalid escape sequence` | Azure CLI 2.93 bundles Python 3.14, which warns about an old string in one SDK module | Harmless. `export PYTHONWARNINGS=ignore` hides it |

## My questions and confusions (raw, unedited)
-

## Aha moments
- Azure budgets are a smoke alarm, not a circuit breaker. Cost control comes from teardown, and the alert is only the safety net.

## Azure
- **Resources created:** budget `microservices-course` (kept on purpose), plus 2 empty demo resource groups
- **Approx. cost this session:** 0 (budgets and empty groups are free)
- **Torn down?** Yes, both demo groups are deleted. The budget stays.

## Course hooks
- Misconception: "a budget caps my spend". Demo: show the budget JSON, which has notifications and no actions.
- Lesson title: "Your Azure budget won't save you: the teardown habit".
