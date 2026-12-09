# Session 00: Planning

- **Date:** 2026-12-09
- **Module / patterns:** none. Mapped all 61 microservices.io patterns into 19 modules (0–18).

## Decisions and why
| Decision | Alternatives considered | Why |
|---|---|---|
| One running example (a shop), starting as a deliberate monolith | A separate demo per pattern | Each pattern shows up when the shop actually needs it, and the Strangler pattern becomes the backbone of the course |
| .NET (C#) + Aspire + `azd` | TypeScript, Java/Spring, Python | Strongest Azure tooling |
| Container Apps, then AKS in the final module | AKS throughout, Container Apps only | Keeps the focus on patterns; the AKS module then shows what the platform was hiding |
| Hybrid coding (Claude scaffolds, I write the pattern code) | I type everything / Claude builds, I break | Balances speed with retention |
| Pay-as-you-go, budget alert, teardown after each session | – | Small budget |
| Plain Service Bus SDK, no MassTransit/NServiceBus | Messaging frameworks | Licensing, and the outbox and idempotency patterns stay visible |
| Record everything for a course | – | The learning journey is the course material |
| Public GitHub repo from day one, secretless by design (managed identity, OIDC, Key Vault) | Private repo; secrets kept carefully | It's a course: learners need the code. Possible lesson: "an architecture with nothing to leak" |

## Course hooks
- Possible opening lesson: "Why we start with a monolith on purpose."
- The pattern map (PLAN.md modules table) could serve as the course's syllabus slide.

## Transcript
`transcript/`: raw JSONL export of the planning conversation.
