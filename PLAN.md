# Learning plan: Microservices on Azure

**Status:** approved 2026-12-09. Everything is recorded as raw material for a course (see "Recording" below).

Source of patterns: https://microservices.io/patterns/index.html
Companion reading: *Building Microservices* (Sam Newman). Per-module chapter pointers are added as we go.

## Decisions
- **Language:** .NET (C#). **.NET Aspire** for local orchestration, `azd` for deployment.
- **Compute:** Azure Container Apps for modules 1–17, then a final move to AKS (module 18).
- **Hands-on:** hybrid. Claude scaffolds the boilerplate; you write the pattern-specific code, with coaching and review.
- **Azure:** pay-as-you-go, region **Sweden Central**, budget alert of **20/month** (`scripts/create-budget.sh`). Budgets only alert and never stop anything, so every session ends with `scripts/teardown.sh`. Free or low tiers wherever they exist.

## The running example
A small online shop with **Orders, Customers, Inventory and Payments**. Module 1 builds it as a deliberate monolith. Each later module pulls a piece out with the pattern it needs.

## Session format (~60–90 min)
1. Concept (10 min): you predict what will break before I explain.
2. Build: I scaffold, you write the core of the pattern.
3. Deploy to Azure.
4. Break it on purpose: kill a service, send a message twice, slow a dependency.
5. Recap: three questions, recorded in `sessions/NN-topic/journal.md`.
6. Teardown: `scripts/teardown.sh`. Every resource group we create carries the tag `project=microservices-on-azure`.

## Modules

| # | Module | microservices.io patterns | Azure / .NET pieces |
|---|---|---|---|
| 0 | Setup and cost guardrails | – | Subscription, budget alert, resource group, `azd`, GitHub Actions, teardown script |
| 1 | Monolith first | Monolithic architecture, Microservice architecture | ASP.NET Core app on Container Apps |
| 2 | Finding boundaries | Decompose by business capability, Decompose by subdomain, Service per team, Self-contained service | Whiteboard exercise (no cloud) |
| 3 | First split | Strangler application, Anti-corruption layer | YARP / Container Apps ingress routing |
| 4 | Running services | Service instance per container, Service deployment platform, Externalized configuration, Health check API | Aspire, Container Apps, App Configuration, Key Vault (VM/host variants discussed only) |
| 5 | Synchronous calls | Remote procedure invocation, Server-side discovery, Service registry | HTTP/gRPC, Container Apps internal DNS (client-side discovery and self-/3rd-party registration discussed only) |
| 6 | Front door | API gateway, Backend for front-end | API Management (consumption tier) |
| 7 | When calls fail | Circuit breaker | Microsoft.Extensions.Http.Resilience (Polly), fault injection |
| 8 | Async messaging | Messaging, Domain event, Idempotent consumer, Domain-specific protocol (discussed only) | Azure Service Bus (plain SDK, no paid framework) |
| 9 | Data ownership | Database per service, Shared database | Azure SQL (free offer), Cosmos DB (free tier), EF Core |
| 10 | Querying across services | API composition, CQRS, Command-side replica | Cosmos DB read model |
| 11 | Distributed transactions | Saga (choreography, then orchestration) | Service Bus, Durable Functions as the orchestrator (Serverless deployment) |
| 12 | Reliable publishing | Transactional outbox, Polling publisher, Transaction log tailing | EF Core outbox table, Cosmos DB change feed |
| 13 | Event sourcing *(optional)* | Event sourcing | Cosmos DB event store |
| 14 | Seeing inside | Log aggregation, Distributed tracing, Application metrics, Exception tracking, Audit logging, Log deployments and changes | OpenTelemetry, Application Insights, Log Analytics |
| 15 | Security | Access token | Entra ID, JWT validation in APIM and services |
| 16 | Testing | Consumer-driven contract test, Consumer-side contract test, Service component test | PactNet, Testcontainers, GitHub Actions |
| 17 | Making it repeatable | Microservice chassis, Service template | Aspire ServiceDefaults, `dotnet new` template |
| 18 | Leaving the platform | Service deployment platform (revisited) | AKS: what Container Apps did for us, done by hand |

**Not built:** Server-side page fragment composition and Client-side UI composition. One reading session covers both, if you want it.

## Recording (raw material for the course)
Each session gets its own folder, `sessions/NN-topic/`, containing:
- `journal.md`: filled in during the session from [sessions/TEMPLATE.md](sessions/TEMPLATE.md). The most valuable parts for the course are your predictions, your confusions and what broke.
- `transcript/`: the full conversation, exported at the end of the session.
- Screenshots and diagrams, saved next to the journal.
- A git tag `module-NN-end` on the code, so a course can show the shop's state at every step.

## Public repo: no secrets, by design
The repo is public from the first commit. The aim is to have nothing to leak in the first place, rather than to hide secrets carefully:
- **No keys or connection strings.** Services reach Service Bus, Cosmos DB, SQL and Key Vault through **managed identity** and Entra RBAC. Locally, `DefaultAzureCredential` uses your `az login`.
- **Local-only values** go in `dotnet user-secrets`, which are stored outside the repo. Azure-side secrets go in **Key Vault**.
- **CI/CD** signs in to Azure with **OIDC federated credentials**, so no client secret is stored anywhere. Subscription, tenant and client IDs are GitHub repo *variables*.
- **Ignored by git:** `.azure/` (azd state), `.env*`, `*.local.json`, certificates and keys, and raw session transcripts (they hold personal data, so only curated excerpts are published).
- **Screenshots:** check them for emails, subscription IDs and tokens before committing.
- **Commits** use the GitHub noreply email (set per repo).
- **Guards:** a gitleaks pre-commit hook locally, plus GitHub secret scanning and push protection on the repo.
- **If a secret leaks anyway:** rotate it first, then clean the history. Deleting the commit doesn't help, because it has already been seen.

## Assumptions (to correct)
- You're comfortable with HTTP APIs and know Docker basics.
- The goal is understanding plus working code, not certification.
- No fixed schedule. Modules are split into **submodules** (1a, 1b…) of about 30–45 minutes; one session covers one submodule. Each submodule gets its own journal and a tag `module-NNx-end`, and the last one in a module also gets `module-NN-end`.
