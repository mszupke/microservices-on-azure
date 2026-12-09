# Session 02: Module 1a. The deliberate monolith

- **Date:** 2026-12-09
- **Module / patterns:** 1a. Monolithic architecture, Microservice architecture
- **Book chapters:** *Building Microservices* ch. 1, "The Monolith" to "Advantages of Monoliths" (read after the session)

## Before: my prediction
Quiz: `PlaceOrder` runs 4 steps (check customer, reserve stock, charge payment, save order) in one DB transaction, and payment fails at step 3. What happens to the reserved stock? And with Inventory and Payments as separate services with their own databases?

My answer: "if everything is happening within one transaction then rollback sets the stock to the original value. If inventory is separate service then without any additional steps the stock will no be rolled-back to the original value"

**Actual:** correct on both. The "additional steps" are **compensating actions** (release the stock), and coordinating them is the **Saga** pattern (module 11). The monolith gets atomicity for free from the database; microservices have to rebuild it.

## What we built
A modular monolith: one .NET 10 API (Customers, Inventory, Payments, Orders modules) plus one PostgreSQL database, run together by Aspire 17. I wrote `PlaceOrder`: 4 steps in one transaction, wrapped in EF Core's execution strategy. Code tag: `module-01a-end`.

Final checks (all pass, after 5 review rounds):
| Request | Status | Database |
|---|---|---|
| 2 keyboards (99.98) | 201 with the order | order + payment 99.98, keyboard stock 10 → 8 |
| 2 monitors (598 > 500 limit) | 402 "Payment of 598 declined" | rolled back: monitor stock still 3, no payment |
| customer 99 | 404 | nothing written |
| 5 laptops (only 2) | 409 "Not enough stock" | nothing written |

## What broke
| Planned or surprise | What happened | Why | Fix |
|---|---|---|---|
| Surprise (scaffolding) | `AddProject<Projects.Shop_Api>()` didn't compile: the `Projects.*` type wasn't generated, and the call is marked obsolete | Aspire 17 replaced it with `AddDotnetProject(name, path)` from `Aspire.Hosting.Dotnet` | `builder.AddDotnetProject("shop", "../Shop.Api/Shop.Api.csproj")`. Most tutorials online still show the old API |
| Surprise (scaffolding) | Starting with `--launch-profile http` crashed: "applicationUrl must be an https address" | Aspire refuses plain HTTP unless you opt in (`ASPIRE_ALLOW_UNSECURED_TRANSPORT=true`) | Use the default HTTPS profile with the trusted dev certificate |
| Surprise (my first PlaceOrder) | Every `POST /orders` returned 500, even for an unknown customer | `AddNpgsqlDbContext` turns on EF Core's **retrying execution strategy** by default, which refuses a user-started transaction: a retry would have to replay the *whole* transaction, not one statement. The scaffold hint didn't mention it | Wrap the transaction in `db.Database.CreateExecutionStrategy().ExecuteAsync(...)` so the whole unit is retried together |
| Surprise (adding the execution strategy) | Build failed with a misleading `CS7036 ... required parameter 'operation' of ExecuteAsync<TState, TResult>` | Three causes together: (1) missing `using Microsoft.EntityFrameworkCore;`, since the simple `ExecuteAsync(Func<Task<T>>)` is an *extension method* in that namespace, so only the complicated interface overload was visible; (2) `BeginTransactionAsync()` without `await` (a `Task` can't be `await using`'d); (3) `await strategy.ExecuteAsync(...)` without `return`. The compiler reported only the overload error | Verified on a scratch copy that all three are needed. Lesson: when a lambda won't compile, C# often reports the *overload* problem instead of the real error inside the lambda |
| Surprise (silencing the compiler) | To fix "not all code paths return a value" I added `return Results.InternalServerError();` after `await strategy.ExecuteAsync(...)`. It built, but **every request returned 500**, while the database was correct (order saved, total 99.98, monitor stock still 3) | The lambda's result was thrown away. The compiler was satisfied, but the meaning was wrong | `return await strategy.ExecuteAsync(...)`. Lesson: a client told "500" for an order that actually succeeded will retry, giving **duplicate orders and payments** (a preview of idempotency, module 8) |
| Planned (break it, step 1) | Deleted all 4 `RollbackTransactionAsync` calls and the empty `catch { throw; }`. My prediction: "Yes, stays at 3" | Correct: 402 and monitor stock 3; 409 with laptop stock 2; 201 for keyboards. `await using` disposes the uncommitted transaction, and disposal **is** a rollback | 8 lines deleted, same behavior. Explicit rollbacks were redundant |
| Planned (break it, step 2) | Removed `BeginTransactionAsync` and the commit. My prediction: "402, stock drops to 1" | Correct: 402, no order, no payment, but **monitor stock 3 → 1**. A second customer ordering 2 monitors then got **409 "Not enough stock"** although 3 monitors physically exist. The leaked reservation blocks real sales | This is the default behavior across microservices (each service commits alone). Fix there: a compensating action, coordinated by a Saga (module 11) |
| Planned (break it, restored) | Put the transaction back as `await using var transaction` + `transaction.CommitAsync()` | All checks pass again, and a *repeated* declined monitor order now gets 402 (not 409): no leaked stock | Kept the simpler version. Removed the last redundant `RollbackTransactionAsync` (404 branch) after the tag; checks still pass |
| My question | "my original code is not correct, instead of `db.Database.RollbackTransactionAsync()` I should use `transaction.RollbackTransactionAsync()`" | Not quite: the original was correct (the test run showed stock staying at 3). `db.Database.RollbackTransactionAsync()` rolls back the context's *current* transaction, which is the same object as `transaction`. On the variable the method is `transaction.RollbackAsync()` / `CommitAsync()`. Using the variable is clearer style, not a fix | Prefer `transaction.CommitAsync()`, and let `await using` handle rollback |
| Code review (my first PlaceOrder) | (a) the order was `Add`ed but never saved, and `CommitTransactionAsync` doesn't call `SaveChanges`; (b) it charged and stored `unitPrice` instead of `unitPrice * Quantity`, so 2 monitors (598) would *pass* the 500 limit; (c) `OutOfStock`/`PaymentDeclined` were re-thrown, giving 500 instead of 409/402; (d) `Results.Created()` had no location or body | Found by review; (b) would have made the "declined" test pass for the wrong reason | Fixing them myself |

## My questions and confusions (raw, unedited)
- "how Aspire works? Where physically the database is running?" The AppHost is a C# program that describes the app. When run, it starts Postgres as a Docker container inside a Linux VM on the Mac, while the shop runs as a normal .NET process directly on macOS. Aspire generates the password, injects the connection string as an env var (`ConnectionStrings__shopdb`) and removes the container on stop. No volume, so every run starts with fresh seed data.

- "can we return 404 from the persistence layer?" No, and the code doesn't: `Exists` returns a `bool`, and only the HTTP endpoint (`PlaceOrder.Handle`) turns it into an HTTP status. Lower layers mustn't know HTTP, because the same logic will be called from a message handler (module 8), where there's no HTTP at all. Also: 404 is debatable for an unknown customer in `POST /orders` (the URL exists). 422 or 400 describes it better.

- "ok, so Orders in this diagram is service layer?" No. Orders is a **module** (a vertical slice: one business area), not a layer. Every module has its own layers. In Orders, `PlaceOrder.Handle` currently holds both the HTTP layer and the order logic (the 4-step orchestration); that's a deliberate shortcut. We extract an `OrderService` when a second caller appears (the Service Bus handler in module 8).
  - Clarified: I meant the *file* `Orders.cs`. It holds three things from different layers: `Order` (persistence entity), `PlaceOrderRequest` (HTTP request body) and `PlaceOrder.Handle` (HTTP endpoint plus orchestration). So it's mostly the HTTP layer. One file per module is a scaffold convenience, not a layer boundary.

## Aha moments
- I assumed `Reserve` returned the total because it takes a quantity, and didn't read the method. Inside a monolith, the compiler can't catch a wrong assumption about what a value *means*. Between services the same mistake becomes an API contract mismatch, which is what consumer-driven contract tests (module 16) exist to catch.

## Recap (answered from memory, then corrected)
| Question | My answer (verbatim) | Correct answer |
|---|---|---|
| 1. Separate Inventory + Payments services: reserve succeeds, charge fails. What's left, who's hurt, what's the fix called? | "Inventory hurts, the stock is not rolled-back, a compensating action is required" | Mostly right. Left behind: reserved (decremented) stock. Hurt: not Inventory itself but **the next customers**, who see a false "out of stock", and the business, which loses sales. Fix: a **compensating action** ("release stock"), coordinated by a **Saga** (module 11) |
| 2. Handler awaits `strategy.ExecuteAsync(...)` and then returns `Results.Ok()`; the order succeeded. What does the client think, and what might it do? | "I'm not sure if I understand the question, but you mean that Results.Ok() is not the same as Results.Created() and client might think that his order is only reserved, not paid?" | **The question was flawed (Claude's mistake):** our real bug returned *500*, not Ok. Both versions discard the real result. With a constant **Ok**, *failures* look like success: a declined payment returns 200 and the customer thinks they bought monitors that were never paid for. With a constant **500** (our bug), *success* looks like failure: the client retries and the customer is **charged twice**. My answer caught the Ok risk |
| 3. Why must the transaction be wrapped in `CreateExecutionStrategy().ExecuteAsync(...)`? | "Explain it to me one more time" | A dropped connection kills the whole transaction, so steps 1–3 are undone by the database. Retrying only the failed statement would run step 4 alone, outside any transaction. EF can only retry safely by re-running the *whole* unit from the start, so it needs the unit as a function (the lambda) it can call again. Re-ask at the start of the next session |
| *Re-asked from session 01:* billing boundary vs. lifecycle boundary | "subscription billing, resource group deletes everything" | Correct |
| *Re-asked from session 01:* why filter by tag, not name? | "filtering by grup name can take accidentally resource group which we don't want to delete, taking it by tag gives us confidence that we delete only what we want to delete" | Correct |
| *Re-asked from session 01:* how did we keep the subscription ID and email out of the public repo? | "Phishing and security reasons - we don't want to share my fragile data" | That's the *why*, not the *how*. How: scripts read IDs and email at runtime (`az account show`); noreply commit email; `.azure/` and transcripts gitignored; grep + gitleaks before every commit |

Feedback from me: "you are hinting the response in the claude code app". The answers were visible just above the re-asked questions. From now on, re-tests use new scenarios instead of the same wording.

## Azure
- **Resources created:** none (local only: Postgres in Docker via Aspire)
- **Approx. cost this session:** 0
- **Torn down?** n/a. The Postgres container is removed when the AppHost stops

## Course hooks
- Best demo of the session: remove the transaction, decline one order, then show a *second* customer getting "out of stock" while the warehouse has 3 monitors. The leak hurts someone who did nothing wrong.
- "Unit price vs total": a perfect small bug for showing why contracts matter. Same types, different meaning, and the compiler is happy.
The demo that would make this click for a viewer, the misconception to address, and a one-line lesson title.
