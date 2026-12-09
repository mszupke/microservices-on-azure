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
- "should I read journal first to answer your questions?" No. Recap is retrieval practice, so answer from memory.
- "which account have you used for Azure?" Whatever `az login` was already signed in as on this Mac. Claude doesn't sign in itself.
- "have you set the spend limit on my account?" No, only a budget, which just alerts. Pay-As-You-Go has no spending limit (checked: `spendingLimit: Off`). Hard limits exist only on credit offers (Free Trial, Visual Studio, Students).
- "I don't see any budget in the azure platform" The budget was there, but the portal's Budgets page was scoped to the billing account, not the subscription. Switching the scope to the subscription showed it.

## Aha moments
- Azure budgets are a smoke alarm, not a circuit breaker. Cost control comes from teardown, and the alert is only the safety net.

## Recap (answered from memory, then corrected)
| Question | My answer (verbatim) | Correct answer |
|---|---|---|
| 1. Which level is the billing boundary, and which is the "delete everything at once" boundary? | "I don't know / remember" | The **subscription** is the billing boundary (the budget lives there). The **resource group** is the lifecycle boundary: delete it and everything inside goes |
| 2. Why does teardown filter by tag instead of by name prefix? | "I think it's not possible to filter by resource group name" | You *can* filter by name (`az group list --query "[?starts_with(name,'rg-msvc')]"`). Tags are better because (a) a tag is an explicit opt-in, while a prefix can accidentally match someone else's `rg-msvc-prod`; (b) tools like `azd` generate group names we don't fully control, but we can always tag; (c) Cost Management can group spend by tag, so the course's total cost is one filter away |
| 3. What would be a problem if the repo held your subscription ID or email, and how did we keep them out? | "I don't know / remember" | The repo is **public**. An email invites spam and targeted phishing. A subscription ID isn't a password, but it tells an attacker exactly what to target and is personal account data. Kept out by: scripts read IDs and email from `az account show` at runtime; commits use the GitHub noreply address; `.azure/` and raw transcripts are gitignored; staged files are grepped before every commit, and gitleaks blocks secrets |

**Takeaway:** 2 of 3 not retained. Session 0 went fast and I mostly watched, so less stuck. Next session starts by re-asking these 3 questions (spaced repetition).

## Azure
- **Resources created:** budget `microservices-course` (kept on purpose), plus 2 empty demo resource groups
- **Approx. cost this session:** 0 (budgets and empty groups are free)
- **Torn down?** Yes, both demo groups are deleted. The budget stays.

## Course hooks
- Misconception: "a budget caps my spend". Demo: show the budget JSON, which has notifications and no actions.
- Lesson title: "Your Azure budget won't save you: the teardown habit".
- Portal gotcha for the course: Budgets are scoped. A budget created on a subscription is invisible when the page is scoped to the billing account. Show the scope picker on screen.
- "Budget" vs "spending limit" are two different things in Azure. Explain this before learners create anything.
- Setup sessions feel passive, and learners forget them. In the course, make the viewer run each guardrail command themselves.
