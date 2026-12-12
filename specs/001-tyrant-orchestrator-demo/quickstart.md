# Quickstart: validating Tyrant

A run guide for proving the feature works end to end. Contracts are in [contracts/](./contracts/) and the entities in [data-model.md](./data-model.md).

## Prerequisites

- .NET SDK 10 (or the version set in `Directory.Build.props`)
- A browser (Chrome, Edge or Firefox), ideally on the screen you will project

## Build, test, run

```bash
dotnet restore
dotnet build
dotnet test                              # unit tests: plan validation, scheduler, engine, stores
dotnet run --project src/Tyrant.Web      # then open the URL it prints (for example http://localhost:5000)
```

The GitHub Actions workflow runs the same restore, build and test steps on every push.

## Scenarios

| # | Scenario | Steps | Expected outcome | Spec |
|---|----------|-------|------------------|------|
| 1 | Plans appear | Open `/` | A card per valid plan with name, description, group and step counts | US1, FR-003 |
| 2 | Grouped plan view | Open a plan | About 6 headings, all collapsed; expand one, then expand all, then collapse all | US9, FR-036 to FR-038 |
| 3 | Simple run | Deploy any customer environment on the full plan | Steps start in prerequisite order, independent steps run together, progress and logs update live, run completes | US1, US2, SC-003 |
| 4 | Collapsed progress | Keep headings collapsed during a run | Each heading shows status and "n of m" and an attention marker when needed | US9, FR-038 |
| 5 | Approval | Reach a manual step | Step shows awaiting approval, a notification names the owner group, run continues only after Approve | US3, FR-012 |
| 6 | Failure then retry | Reach the step scripted to fail on attempt 1 | Step fails with an error log, retry succeeds on attempt 2, run continues | US4, FR-013 |
| 7 | Optional skip, mandatory no skip | Fail an optional step and a mandatory step | Skip is offered only for the optional step; mandatory offers retry and abort | US4, SC-010 |
| 8 | Abort | Abort a run mid-way | Running steps stop, unfinished steps show not run, run is recorded as aborted | US4, FR-015 |
| 9 | Action types | Open the full plan run log | One step each of script, API call, manual, health check and AI skill, with type-appropriate output; the AI step says it is simulated | US5, FR-011 |
| 10 | Several customers at once | Use Deploy with three rows: Customer 1 on plan 1, Customers 2 and 3 on plan 2 | Three independent runs appear in Overview and progress together; failing one does not affect the others | US7, SC-009 |
| 11 | Same environment twice | Try to start a second run for an environment that is active | Refused with a clear message | FR-026 |
| 12 | Drop-downs and dialogs | Open the customer and environment drop-downs, then Add customer and Add environment | 3+ customers with 3+ environments; dialogs open, confirm closes with a simulated message, nothing changes in `customers.json` | US8, SC-011, SC-012 |
| 13 | History persists | Finish two runs, stop and restart the app, open `/history` | Both runs listed with customer, environment, plan, outcome; filter by customer and environment works; opening one shows grouped steps and logs | US6, SC-006 |
| 14 | Interrupted run | Stop the app while a run is active, restart, open history | The run is listed as interrupted | Edge case |
| 15 | Bad files | Break a plan file's JSON, remove a prerequisite, then corrupt `customers.json` and `history/runs.json` | The bad plan shows as unavailable with a readable reason and other plans still work; the app starts with a notice for bad customer or history files | SC-008, FR-019 |
| 16 | Add a plan by file | Copy a valid plan JSON into `data/plans/` and restart | It appears on the start screen with no code change | SC-007 |
| 17 | Reload mid-run | Reload the browser during a run | Run continues and its current state is shown | Edge case |

## Timing check

Run the full sample plan with no failures and approve manual steps promptly. It should finish in under 3 minutes at the default speed (SC-002). Set `Simulation:SpeedFactor` in `appsettings.json` to shorten or lengthen it.
