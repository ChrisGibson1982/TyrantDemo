# Research: Tyrant Orchestrator Demo

No `NEEDS CLARIFICATION` items remained after the technical context was filled in. This document records the decisions made, why, and what else was considered.

## 1. Runtime and UI framework

- **Decision**: .NET 10 (LTS) with a Blazor Web App using interactive Server rendering.
- **Rationale**: The presenter chose .NET with ASP.NET and Blazor. Server rendering keeps all state and logic in one process, and updates reach the browser over the built-in connection, so live logs and status changes need no extra API or JavaScript. It is easy to run on a laptop and show in a browser.
- **Alternatives considered**: Blazor WebAssembly (needs an API and polling or SignalR for live runs, more moving parts); ASP.NET Core with a JavaScript front end (departs from the chosen stack); a console app (no projector-friendly visuals).
- **Note**: If the presenter's SDK is older than .NET 10, change `net10.0` in `Directory.Build.props`. Nothing in the design needs a .NET 10-only feature.

## 2. Where run state lives

- **Decision**: A singleton `RunCoordinator` owns all active runs. Pages subscribe to its change event and re-render with `InvokeAsync(StateHasChanged)`.
- **Rationale**: Runs must survive a page reload or a dropped browser connection (spec edge case), and several runs must be visible at once. State tied to a browser circuit would be lost on reload.
- **Alternatives considered**: Per-circuit state (loses runs on reload); a hosted background service with a database (over-engineered for a demo).
- **Interrupted runs**: When the application is stopping, any still-active runs are saved to history with the outcome Interrupted (spec edge case), using the host's application-stopping notification.

## 3. Scheduling approach

- **Decision**: A pure `Scheduler` function takes the plan's steps and the current status of each step and returns which steps are ready, which are blocked, and whether the run is finished. `RunEngine` calls it after every state change and starts all ready steps as parallel tasks.
- **Rationale**: Keeping the ordering rules pure makes them easy to unit test (FR-006, FR-007, SC-003). Groups are ignored by the scheduler, matching the spec: they only organise the display.
- **Rules**: A step is ready when it is Waiting and every prerequisite is Completed, or Skipped and optional. A failed step blocks its dependents but not unrelated steps. A run is Completed when every mandatory step is Completed. It is Failed-needing-attention while any step is Failed or AwaitingApproval and nothing else can move.
- **Alternatives considered**: A workflow library or state machine package (extra dependency, no benefit at this scale); recursion over a dependency tree (harder to run in parallel and to test).

## 4. Simulated actions

- **Decision**: One `IActionSimulator` per action type (script or pipeline, API call, manual task, health check, AI skill). Each writes timestamped log lines through a callback, waits for a simulated duration, and returns an outcome. Duration, log text and failures come from the step's `params`, with sensible defaults per type.
- **Rationale**: Gives believable, repeatable output without real work. The AI skill simulator prints the skill name, a short prompt summary and a canned result, and states clearly that nothing real was called (FR-011).
- **Scripted failures**: Failures are scripted in step params (for example failing on given attempt numbers), so the presenter can show failure, retry, skip and abort on demand and results are repeatable (FR-014). Random jitter in durations uses a seeded generator so runs look natural but can be reproduced.
- **Speed**: A speed factor in `appsettings.json` scales all simulated waits, so a talk can be run quickly or slowly without editing plans.
- **Alternatives considered**: Hard-coded demo scripts per plan (inflexible); real shell or HTTP calls (explicitly out of scope).

## 5. Manual approvals and notifications

- **Decision**: A manual task moves to AwaitingApproval and raises a simulated notification addressed to its owner group (shown in a notification tray with customer, environment and plan). The presenter approves from the tray or the step row, and only that run continues.
- **Rationale**: Meets FR-012 and the multi-run requirement that approvals are clearly attributed to the right customer environment.
- **Alternatives considered**: Real email or chat messages (out of scope); a modal per approval (blocks the screen when several runs need approval at once).

## 6. Persistence

- **Decision**: Plain JSON files read and written with System.Text.Json. Writes go to a temporary file then replace the target, guarded by a lock. A missing file gives empty data. A file that cannot be parsed is renamed with a `.bad` suffix, an empty list is used, and a notice is shown (FR-019).
- **Rationale**: The presenter asked for JSON files, including a separate customers file. Atomic writes avoid a half-written history if the app is stopped mid-save.
- **Alternatives considered**: SQLite or LiteDB (a database was ruled out); one combined data file (customers must be separate).

## 7. Plan file shape and validation

- **Decision**: A plan file is an object with an id, name, description and a flat `steps` array. Each step carries `group`, `name`, `description`, `ownerGroup`, `actionType`, `sequence`, `requirement` (mandatory or optional), `prerequisites` and `params`. Group headings are matched ignoring case and spacing so one heading is not split into two.
- **Validation**: Invalid JSON, missing fields (including group), unknown action type, unknown requirement value, duplicate sequence numbers, prerequisites that do not exist, self-reference, and cycles (found with a topological sort). Each problem is reported as a readable issue naming the step; an invalid plan appears as unavailable and does not stop other plans loading.
- **Alternatives considered**: Nested groups containing steps (the spec's assumption is a flat list with a heading on each step, which is simpler to author); JSON Schema validation at runtime (kept as a contract document, but readable messages need custom checks).

## 8. Group display

- **Decision**: Groups are computed for display only, ordered by the earliest sequence number in each, with steps in sequence order. Group status is derived (waiting, running, needs attention, completed). Groups start collapsed, with expand or collapse per group and for all.
- **Rationale**: Meets FR-034 to FR-041 without letting grouping affect execution.

## 9. Visual design for projection

- **Decision**: Hand-written CSS with large type, high contrast, dark and light friendly colours, and status shown by both colour and an icon or label (not colour alone). A single `tyrant.css`.
- **Rationale**: Projectors wash out colour and small text; no UI component library is needed and none can fail to restore.
- **Alternatives considered**: MudBlazor or similar (heavier, harder to tune for projection).

## 10. Time and testability

- **Decision**: The engine takes a `TimeProvider` and a speed factor. Tests use a fake time provider and instant simulators, so no test waits in real time.
- **Rationale**: Keeps engine tests fast and deterministic.

## 11. Verification without a local SDK

- **Decision**: Add a GitHub Actions workflow that restores, builds and runs the tests on every push.
- **Rationale**: The environment used to write this code has no .NET SDK and no package access, so code cannot be compiled or tested there. A CI workflow gives an automatic build and test result for each push, and the presenter can also run `dotnet test` locally.
