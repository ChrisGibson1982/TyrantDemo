# Implementation Plan: Tyrant Orchestrator Demo

**Branch**: `001-tyrant-orchestrator-demo` | **Date**: 2026-12-12 | **Spec**: [spec.md](./spec.md)

**Note**: This template is filled in by the `/speckit-plan` command; its definition describes the execution workflow.

## Summary

Tyrant is a self-contained .NET web app that simulates an orchestrator bringing up a new environment of a multi-resource Azure product. Plans are JSON files (a flat array of steps, each carrying a group heading). A pure scheduler decides which steps are ready from the plan and current step states; a per-run engine executes ready steps in parallel using simulated action handlers that write believable log lines, pause on manual approvals, and fail on script. Several runs can be active at once, one per customer environment. Run state is held in a singleton service and pushed to the browser through Blazor Server, so no separate API or client-side polling is needed. Customers (with environments) live in their own JSON file and finished runs are saved to a history JSON file. Everything is simulated: nothing touches Azure, pipelines or an AI model.

## Technical Context

**Language/Version**: C# on .NET 10 (LTS). `net10.0` is set in one place (`Directory.Build.props`) so it can be lowered if the presenter's SDK is older.

**Primary Dependencies**: ASP.NET Core with Blazor Server (interactive server rendering) and System.Text.Json. No third-party UI or runtime packages, to keep restore simple and the look fully under our control.

**Storage**: Local files only. `data/plans/*.json` (plans), `data/customers.json` (customers and environments), `data/history/runs.json` (saved runs). Writes are atomic (write temp file, then move). No database.

**Testing**: xUnit. Unit tests for plan validation and the dependency scheduler (requested), plus engine tests using a fake clock and instant simulators, and store tests for missing or corrupt files. A GitHub Actions workflow builds and tests on every push.

**Target Platform**: Presenter's laptop (Windows, macOS or Linux) running the app locally and showing it in a browser on a projector. Also runnable anywhere .NET 10 is installed.

**Project Type**: Web application (single Blazor Server app) plus a class library for the engine and a test project.

**Performance Goals**: UI updates within about 200 ms of a state change. A full sample plan run (about 24 steps) finishes in under 3 minutes at the default speed (SC-002); up to about 6 concurrent runs stay smooth (spec assumption).

**Constraints**: Fully simulated and offline. No authentication. Projector-friendly: large type, high contrast, no reliance on small text (FR-020). Run state must survive a browser reload, so it is held by the server, not by a browser circuit. Simple and demo-oriented: no database, no message bus.

**Scale/Scope**: 2 to 3 sample plans, about 24 steps each, 3 or more customers with 3 or more environments each, up to about 6 simultaneous runs, a history of tens of runs.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

The project constitution (`.specify/memory/constitution.md`) is still the unfilled Spec Kit template, so it defines no principles or gates and nothing here can violate it. Pre-research: PASS (no gates defined). Post-design: PASS (no gates defined). The design deliberately follows simplicity and test-first habits anyway (one app, one library, no database, pure scheduler with unit tests). Running `/speckit-constitution` later would let you record these as formal principles.

## Project Structure

### Documentation (this feature)

```text
specs/001-tyrant-orchestrator-demo/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output (/speckit-plan command)
├── data-model.md        # Phase 1 output (/speckit-plan command)
├── quickstart.md        # Phase 1 output (/speckit-plan command)
├── contracts/           # Phase 1 output (/speckit-plan command)
│   ├── plan.schema.json
│   ├── customers.schema.json
│   ├── run-history.schema.json
│   └── ui-routes.md
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
Tyrant.sln
Directory.Build.props                  # net10.0, nullable, implicit usings, warnings as errors

src/
├── Tyrant.Core/                       # no web dependencies; fully unit-testable
│   ├── Models/                        # Plan, Step, Customer, CustomerEnvironment, Run, StepResult, LogLine, Notification, enums
│   ├── Planning/                      # PlanLoader, PlanValidator, ValidationIssue, GroupBuilder
│   ├── Engine/
│   │   ├── Scheduler.cs               # pure: (plan, step states) -> ready steps, blocked steps, run outcome
│   │   ├── RunEngine.cs               # drives one run: executes ready steps, approvals, failures, abort
│   │   ├── RunCoordinator.cs          # singleton: active runs by environment, start/abort, change events
│   │   ├── SimulationOptions.cs       # speed factor, random seed
│   │   └── Actions/                   # IActionSimulator + Script, Api, Manual, HealthCheck, AiSkill simulators
│   └── Storage/                       # CustomerStore, RunHistoryStore, AtomicJsonFile
└── Tyrant.Web/
    ├── Program.cs
    ├── appsettings.json
    ├── Components/
    │   ├── App.razor, Routes.razor
    │   ├── Layout/                    # MainLayout, NavMenu, NotificationTray
    │   ├── Pages/                     # Start, PlanDetail, Overview, RunDetail, History, HistoryRun
    │   └── Shared/                    # DeployDialog, AddCustomerDialog, AddEnvironmentDialog, GroupPanel, StepRow, StatusBadge, LogPanel, FailureActions
    ├── wwwroot/css/tyrant.css         # projector-friendly theme
    └── data/
        ├── plans/                     # full-environment.json, trial-environment.json
        ├── customers.json
        └── history/                   # runs.json created on first save

tests/
└── Tyrant.Core.Tests/
    ├── Planning/PlanValidatorTests.cs
    ├── Engine/SchedulerTests.cs
    ├── Engine/RunEngineTests.cs
    ├── Storage/StoreTests.cs
    └── Fixtures/                      # valid and deliberately invalid plan JSON

.github/workflows/ci.yml               # restore, build, test
```

**Structure Decision**: Two source projects and one test project. The engine lives in `Tyrant.Core` with no web references so the scheduler and engine can be tested without a browser. `Tyrant.Web` only renders state and forwards presenter actions (start, approve, retry, skip, abort) to `RunCoordinator`. A separate API project was rejected because Blazor Server already gives live push to the browser (see research.md).

## Complexity Tracking

No constitution violations, so nothing to justify.
