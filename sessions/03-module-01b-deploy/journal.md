# Session 03: Module 1b. The monolith on Azure Container Apps

- **Date:** 2026-12-10
- **Module / patterns:** 1b. Monolithic architecture (deployed), Service deployment platform (first contact)
- **Book chapters:**

## Warm-up: re-test from session 02 (execution strategy, new scenario)
| Question | My answer (verbatim) | Correct answer |
|---|---|---|
| A colleague deletes the execution-strategy wrapper and puts a 3-attempt retry loop around only step 4's `SaveChangesAsync()`, inside the transaction. The connection drops after step 3 and the retry "succeeds". What's in the DB? | "if we delete execution strategy then PlaceOrder will always return 500, nothing will change in the db" | **Correct, and it found a hole in the question (Claude's mistake).** `AddNpgsqlDbContext` turns retries on by default, so without the wrapper EF refuses the user-started transaction on its first command: always 500, nothing written. This is exactly the session 02 bug. The scenario couldn't happen as written. Follow-up asked instead (below) |
| Follow-up: a colleague says "`ExecuteAsync` re-runs the whole lambda, so a drop after step 3 charges the customer twice". Right? Bonus: what would make them right? | "no, the transaction will be rolled back, so the customer isn't charged twice" | **Correct.** The dropped connection kills the transaction, so the database undoes steps 1–3 itself, and the retry starts from a clean state. Bonus (not answered): they *would* be right if step 3 called an external payment provider over HTTP. A DB rollback can't undo someone else's system, so a retry charges twice unless the call carries an **idempotency key** (module 8). Execution-strategy concept: now solid |

## Before: my prediction
Quiz: (a) does the AppHost run in Azure, and if not, what happens to it? (b) In Azure, where does the shop get its DB connection, and does a password end up anywhere (public repo)?

My answer: "AppHost is only an Aspire project, it settles all the resources locally and it won't run in Azure / database connection will be set during the deployment process, passwords should be written in the KeyVault or the authentications shouldn't use username + password but something more sophisticated like (I don't remember the correct name now) Shared Access Signature?"

**Actual:**
- (a) Right that it never runs in Azure, but it isn't *only* local. At deploy time, azd runs the AppHost in **publish mode**: the same C# description is translated into infrastructure (Bicep) and container app definitions. One model, used twice: run it locally, or turn it into Azure resources.
- (b) "Set during deployment": right. Key Vault: a valid option. **SAS: wrong name.** A SAS is a signed token for Storage/Service Bus, and the key that signs it is still a secret. The word I was reaching for is **managed identity**: the container app gets an Entra ID identity, Postgres trusts that identity, and the app asks for a short-lived token instead of sending a password. No secret exists to leak.

Quiz 2: locally, the API now calls `AddAzureNpgsqlDbContext` but talks to a Docker Postgres with a plain password. Will the local run still work?

My answer: "intuition says that this shouldn't work, but I assume that AddAzurePostgresFlexibleServer methods sets something to make the local work"

**Actual:** it works (local `GET /stock` 200, `POST /orders` 201 with total 99.98). Half right: nothing special is set by `AddAzurePostgresFlexibleServer`. `RunAsContainer()` makes the AppHost behave exactly like the old `AddPostgres` locally (Docker, generated password in the connection string). The *client* decides: `AddAzureNpgsqlDbContext` uses Entra ID tokens only when the connection string has **no password**. Locally there is one, so it logs in the old way; in Azure there won't be one, so it asks the managed identity for a token. (Inferred from the client DLL: it reads `Password` and has a `ConfigureEntraIdAuthentication` path; not read from source.)

Quiz 3 (security review of the generated infra): the shop's managed identity is made an Entra **administrator** of the Postgres server, and a firewall rule `AllowAllAzureIps` (0.0.0.0–0.0.0.0) is added. Which would you flag?

My answer: "the firewall rule, it allows any Azure service"

**Actual:** right, with a sharper edge: "any Azure service" means **any customer's** Azure resources, in any tenant, not just ours. The network then keeps nobody out, and the only defence is authentication (which is at least Entra-only here, because password auth is disabled). The real fix is private networking (VNet + private endpoint), which costs more and comes later. **Missed: the admin role is a finding too.** The app can drop tables or read every database on the server. One SQL injection or leaked token gives full control. Least privilege: the app gets read/write on its own tables only, and schema changes run under a separate identity during deployment. We need the admin rights today only because `EnsureCreated` creates the schema at startup, which is the same corner the `ponytail:` comment about migrations names.

Quiz 4 (before the smoke test): (1) what does the first `GET /stock` show on the brand-new managed database? (2) Two replicas start at the same moment against the empty database. What could go wrong with seeding?

My answer: "data will be seeded to Azure, so seeded data will be returned for GET /stock / both can start seeding at the same time, when db is empty, as a result db can contains duplicated data"

**Actual:** (1) correct: the first `GET /stock` returned the seed (keyboard 10, laptop 2, monitor 3). (2) Right that it's a race: "check if empty, then insert" is a **check-then-act** with nothing locking the gap between the check and the insert. But duplicates are *unlikely* here, by luck of the model: `StockItem`'s key is `Sku`, and one `SaveChanges` writes customers and stock in one transaction. The second replica's insert hits a primary-key violation on `KB-01`, so its whole batch (Alice and Bob too) rolls back, the replica **crashes at startup**, Container Apps restarts it, and on the second try it sees data and skips. If every table had generated IDs (like `Customer`), you *would* get duplicates. `EnsureCreated` races the same way (`relation already exists`). The real fix is the same as for the admin role: schema and seed run **once, at deploy time**, not in every replica's startup.

## What we built
The same monolith, now on Azure Container Apps in Sweden Central with **managed Azure Database for PostgreSQL** (Burstable B1ms) and **no password anywhere**: the server has password auth disabled, the shop logs in with its managed identity's Entra token. Locally nothing changed (`RunAsContainer()` keeps Docker). Code tag: `module-01b-end`.

Key changes: `AppHost.cs` (`AddAzurePostgresFlexibleServer().RunAsContainer()`, `ConfigureInfrastructure` to drop the zone pin, `WithExternalHttpEndpoints()` on the shop), `Program.cs` (`AddAzureNpgsqlDbContext`), `azure.yaml` (azd service + `postprovision` tagging hook), `scripts/teardown.sh` (also catches this repo's azd environments).

Smoke test against `https://shop.<env>.swedencentral.azurecontainerapps.io` (same checks as session 02, all identical):
| Request | Status | Database |
|---|---|---|
| `GET /stock` (first ever) | 200 | seeded: keyboard 10, laptop 2, monitor 3 |
| 2 keyboards | 201, total 99.98 | keyboard 10 → 8, payment 99.98 |
| 2 monitors (598 > 500) | 402 "Payment of 598 declined" | rolled back: monitor still 3, no payment |
| 5 laptops | 409 "Not enough stock" | nothing written |
| customer 99 | 404 | nothing written |

Also noticed: azd deployed the **Aspire dashboard** publicly too (`aspire-dashboard.ext.<env>...`). Not explored; a security question for module 14/15.

## What broke
| Planned or surprise | What happened | Why | Fix |
|---|---|---|---|
| Surprise (my AppHost edit) | First version was `AddAzurePostgresFlexibleServer("postgres").RunAsContainer()` with no `.AddDatabase("shopdb")` | `shopDb` was then the *server*, so the API would get `ConnectionStrings__postgres` but asks for `shopdb`. Compiles fine, fails at startup | Caught in review before running; added `.AddDatabase("shopdb")` back |
| Surprise (azd init) | "Limited mode" warning: the AppHost doesn't declare a Container Apps environment, so azd creates one itself | Aspire can own that infra (`AddAzureContainerAppEnvironment`), or leave it to azd | Left to azd for now |
| Surprise (cost guardrail) | azd's generated infra creates `rg-shop-dev` tagged only `azd-env-name`, and re-applies those tags on every provision, so a pre-tagged group loses our `project` tag and `teardown.sh` would never find it | The infra is generated from the AppHost, not written by us | `postprovision` hook in `azure.yaml` adds `project=microservices-on-azure`; `teardown.sh` also catches groups tagged with this repo's azd environment names, for a provision that fails before the hook runs |
| Surprise (first `azd up`) | Resource group, registry, Log Analytics and Container Apps environment (13.5 min!) created; **Postgres failed after 2 min: `RegionalAllocationFailed: We do not have sufficient capacity for the requested compute size in this region`**. The shop was skipped | Aspire's generated Bicep pins the server to `availabilityZone: '1'`, and zone 1 in Sweden Central had no B1ms capacity at that moment, although `list-skus` says B1ms is supported in zones 1, 2 and 3. "Supported" is not "available right now" | `ConfigureInfrastructure` in the AppHost: find the `PostgreSqlFlexibleServer` and `AvailabilityZone.ClearValue()`, so Azure picks a zone with capacity. Second `azd up`: Postgres created in 4m10s, whole run 7m26s. (I first used `ProvisionableProperties.Remove("AvailabilityZone")`: works too, but a typo in the string key would silently do nothing, so switched to the typed call.) Also: the failed provision never ran the `postprovision` hook, so `rg-shop-dev` carries only `azd-env-name`. The teardown fallback written an hour earlier is exactly what catches it |
| Surprise (second `azd up`, "SUCCESS") | Endpoint was `https://shop.internal.<env>.swedencentral.azurecontainerapps.io`, and `GET /stock` from my Mac returned **404** | Aspire gives a project **internal** ingress unless told otherwise: reachable only from other apps in the same Container Apps environment. A safe default (nothing is public by accident), and a preview of module 6 (only the gateway is public) | `.WithExternalHttpEndpoints()` on the `shop` project, then `azd deploy` (26 s: ingress is part of the app deployment, not the infra) |
| Surprise (my fix) | I first chained `.WithExternalHttpEndpoints()` onto the **Postgres server**, not the shop. It compiled | Same shape as the session 02 "compiler is happy, meaning is wrong" bug. In Azure it likely does nothing (the Flexible Server isn't a container app), but locally (`RunAsContainer`) it would expose the database container. Caught in review before deploying | Moved to `AddDotnetProject("shop", ...)` |

## My questions and confusions (raw, unedited)
-

## Aha moments
- The AppHost is the blueprint for everything that runs in Azure, even though it never runs there itself. Fixing the infra (the zone pin) meant editing C#, not Bicep or the portal.
- "Supported in zones 1, 2, 3" (`list-skus`) is not "has capacity right now". A cloud region can run out of a VM size.
- Three different findings (the admin role, the `EnsureCreated` race, the seed race) all point to one fix: schema and seed run once at deploy time, not at every replica's startup.

## Recap (answered from memory, then corrected)
| Question | My answer (verbatim) | Correct answer |
|---|---|---|
| 1. A teammate changes the Postgres SKU from B1ms to B2s in the portal. Next week someone runs `azd up`. What happens, and where should the change have been made? | "Change will be overwrote, we have a small piece of the configuration as a code so each azd up wires up the environment based on the code" | **Correct.** `azd up` re-applies the Bicep generated from the AppHost, which says B1ms, so the server goes back to B1ms (*configuration drift*, silently reverted). The change belongs in `AppHost.cs`, in the same `ConfigureInfrastructure` block (set the server's `Sku`). The code is the source of truth; the portal is read-only in practice |
| 2. A new teammate asks for "the Azure database password" for pgAdmin. What do you tell them? | "I'll tell him that he don't need password, if he has access to resource group using his azure credentials then he should have access to db" | **Half right.** No password: right (password auth is disabled). But access to the resource group does **not** give access to the data. Azure RBAC on the group is the **control plane** (create, delete, resize the server). Logging in to Postgres is the **data plane**, and Postgres trusts only the Entra principals registered on the server itself (today: only the shop's managed identity, via the `administrators` resource). The teammate must be added as a Postgres Entra role, then uses an Entra token (`az account get-access-token --resource-type oss-rdbms`) as the "password" in pgAdmin. And a third gate: the firewall only allows Azure IPs, so their laptop is blocked anyway |
| 3. Payments (module 5) is only called by the shop. `.WithExternalHttpEndpoints()`? | "No - if we will call the Payments service from internal services, there is no need to open it for external ones" | **Correct.** Smallest exposure that works. One caveat for later: *internal* means every app in the same Container Apps environment can call it, not just the shop. Internal is not the same as authenticated (module 15) |

## Azure
- **Resources created:** `rg-shop-dev` (Sweden Central): Container Apps environment, container app `shop` (min 1, max 10 replicas), Container Registry (Basic), Log Analytics, user-assigned managed identity, PostgreSQL Flexible Server (Burstable B1ms, v16, Entra-only auth) with database `shopdb`, firewall rule `AllowAllAzureIps`
- **Approx. cost this session:** about 2 hours of a B1ms server plus registry and log ingestion: well under 1 (check Cost Management in a day or two)
- **Torn down?** Yes: `scripts/teardown.sh --yes` found `rg-shop-dev` by the `project` tag and deleted it (runs in the background)

## Course hooks
- **Best demo:** `azd up` prints SUCCESS, and the URL returns 404. `.internal` in the hostname is the whole story: secure by default, and a preview of the API gateway (module 6).
- **Second demo:** the first provision fails (zone capacity), and the teardown script still finds the half-built group, because the guardrail was designed for the failure, not the happy path.
- **Misconception to address:** "access to the resource group = access to the database". Control plane vs data plane.
- **Lesson title:** "Your AppHost is the blueprint: deploying an Aspire monolith with no passwords"

