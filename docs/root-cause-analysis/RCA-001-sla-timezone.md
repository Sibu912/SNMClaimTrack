# RCA-001: SLA countdown two hours short on South African machines

| | |
|---|---|
| **Component** | Support tickets: SLA due times and breach flags |
| **Severity** | Medium: tickets flagged as breached 2 hours early; wrong SLA figures on the dashboard |
| **Status** | Fixed, with regression tests |
| **Fix in code** | `TicketService` (injected `TimeProvider`), `SlaPolicy.EnsureUtc`, `AppDbContext` UTC converters |
| **Tests** | `SlaTests.RCA001_*` |

## 1. Summary

The SLA check compared a due time stored in **UTC** with the server's **local** clock (`DateTime.Now`).
On a machine set to South African Standard Time (UTC+2), "now" was two hours ahead of the real UTC time.
So every open ticket showed two hours less than it really had, and was flagged as breached two hours early.

The build server runs in UTC, so all tests passed there. The bug only showed on machines in Johannesburg.

## 2. Symptom

- A **High** ticket (8-hour SLA) opened a moment earlier came back from the API with
  `minutesRemaining: 360` instead of `480`.
- A **Critical** ticket (4-hour SLA) came back with `isBreached: true` after only 2 hours.
- The "Tickets past their SLA" list (`GET /api/tickets?breachedOnly=true`) included tickets that still had time left.

## 3. How to reproduce

On a machine set to the *(UTC+02:00) Harare, Pretoria* time zone (any machine in South Africa):

1. In `src/SNMClaimTrack.Application/Services/TicketService.cs`, in `ListAsync`, change
   `var now = NowUtc;` to `var now = DateTime.Now;`
   (tickets are still *created* with the correct UTC time; only the check uses local time, like the original bug).
2. In `src/SNMClaimTrack.Domain/Entities/SupportTicket.cs`, comment out the
   `SlaPolicy.EnsureUtc(nowUtc, ...)` lines in `IsBreached` and `TimeRemaining`. That removes the guard
   that was added as part of the fix.
3. Run the API and create a **High** ticket, in Swagger or the Angular app.
4. Call `GET /api/tickets`. **Observe:** the new ticket has `minutesRemaining` of about `360`, not `480`.
   `GET /api/tickets?breachedOnly=true` now also lists the Critical ticket that still has time left.

With only step 1 applied (guard still in place), `dotnet test` fails straight away with
`ArgumentException: nowUtc must be a UTC DateTime (Kind was Local)`. That is the guard doing its job.

Undo both changes afterwards.

## 4. Root cause (5 whys)

1. **Why was the ticket flagged early?** `IsBreached` compared `now > DueAtUtc`, and `now` was 2 hours too far ahead.
2. **Why was `now` ahead?** It came from `DateTime.Now`, which is local time (SAST, UTC+2).
3. **Why was local time mixed with UTC?** `DueAtUtc` is stored in UTC, but `DateTime` compares only the
   tick count and ignores `Kind`. Comparing a Local value with a UTC value raises no error.
4. **Why didn't tests catch it?** The tests used the real system clock, and CI runs in UTC, where local time
   and UTC are the same.
5. **Why could the code read the system clock directly?** Time was not a dependency: there was no
   abstraction to inject or fake, so the clock could not be controlled in tests.

**Contributing factor:** SQL Server's `datetime2` has no time zone. EF Core read values back with
`Kind = Unspecified`, so the JSON had no `Z` suffix (`"2026-12-09T10:00:00"`). The browser then treated
UTC times as local times, so the **displayed** due time was also 2 hours off. It shifted the same way as
the wrong countdown, so the screen looked self-consistent and hid the problem during manual testing.

## 5. Fix (corrective actions)

| Change | Where |
|---|---|
| Inject the clock: services use `TimeProvider` and call `GetUtcNow()`; nothing reads `DateTime.Now` | `ApiSetup.AddApiCore`, all services |
| Fail fast: domain methods throw if handed a non-UTC `DateTime` | `SlaPolicy.EnsureUtc`, used by `SupportTicket`, `Claim`, `Policy` |
| Read dates back as UTC: an EF Core value converter stamps `Kind = Utc` on every `DateTime` loaded, so the JSON ends in `Z` | `AppDbContext.OnModelCreating` |
| Convert only at the edge: Angular parses the `Z` strings and shows local time; SSRS adds +2h in the report expression | `tickets.ts`, `docs/ssrs-reports.md` |
| Store the due time (`DueAtUtc`) instead of recalculating it in each place | `SupportTicket.Open` |

## 6. Preventive actions

- **Regression tests with a controlled clock.** `FakeTimeProvider` reports SAST as its local time zone, like
  the production servers. `RCA001_high_ticket_opened_seven_hours_ago_is_not_breached_on_a_UTC_plus_2_server`
  and `RCA001_local_time_is_rejected_...` lock the behaviour in.
- **Run CI in Johannesburg time.** The GitHub Actions workflow sets `TZ: Africa/Johannesburg`, so time zone
  bugs show up in CI, not only on developers' machines.
- **Code review checklist:** "No `DateTime.Now` / `DateTime.Today` in business code; store UTC; convert only for display."
- *(Next step)* Add `Microsoft.CodeAnalysis.BannedApiAnalyzers` with `DateTime.Now` and `DateTime.Today`
  in `BannedSymbols.txt`, so the compiler rejects them.

## 7. Lessons

- `DateTime` comparisons silently ignore `Kind`. Make the type system or a guard catch it, not people.
- "Works on the build server" can mean "the build server is in a different time zone".
- If something depends on time, inject the clock. It makes the code testable *and* correct.
