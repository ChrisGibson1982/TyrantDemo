# UI contract: pages, actions and live behaviour

Tyrant exposes no public API. Its interface is the set of pages below, plus the presenter actions that each page forwards to `RunCoordinator`. All pages update live while runs change (no refresh).

## Pages

| Route | Purpose | Key content | Requirements |
|-------|---------|-------------|--------------|
| `/` | Start screen | Plan cards (name, description, group and step counts, unavailable plans with reason), link to Overview and History | FR-003, FR-005 |
| `/plans/{planId}` | Plan detail | Steps under collapsed group headings, expand and collapse each and all, step details and prerequisites, **Deploy** button | FR-004, FR-034 to FR-041 |
| `/runs` | Overview of active deployments | One tile per active run: customer, environment, plan, progress, group progress, attention marker; items needing approval or retry | FR-025 |
| `/runs/{runId}` | Run detail | Grouped steps with live status, per-step log panel, approve, retry, skip (optional only) and abort actions, dependency view | FR-008, FR-009, FR-012, FR-013 |
| `/history` | Past runs | List with customer, environment, plan, start and end, outcome; filter by customer and environment | FR-018, FR-027 |
| `/history/{runId}` | Past run detail | Same grouped view as run detail, read-only, with logs | FR-018, FR-040 |

A persistent notification tray in the layout shows simulated notifications and pending approvals for every active run, each labelled with customer, environment and plan.

## Dialogs

| Dialog | Opened from | Fields and actions | Behaviour |
|--------|-------------|--------------------|-----------|
| Deploy | Plan detail, Start screen | One or more rows of **Customer** drop-down, **Environment** drop-down (only that customer's environments), **Plan** drop-down; add row; **Start** | Starts one independent run per row. Rejects a row whose environment already has an active run. Changing the customer resets the environment. |
| Add customer | Deploy dialog, nav | Customer name, one or more environment names; **Add** and **Cancel** | Show-only. Add closes with a simulated confirmation and changes nothing on disk. |
| Add environment | Deploy dialog, customer selection | Environment name for the selected customer; **Add** and **Cancel** | Show-only, as above. |

## Presenter actions

| Action | Where | Effect |
|--------|-------|--------|
| Start deployments | Deploy dialog | `RunCoordinator.Start(requests)` creates runs, each validated against the plan and the one-run-per-environment rule |
| Approve | Notification tray, run detail | Completes the awaiting manual step of that run only |
| Retry | Run detail, failure prompt | Runs the failed step again, incrementing its attempt count |
| Skip | Run detail, failure prompt | Only offered on a failed optional step. Marks it skipped and releases dependents |
| Abort | Run detail, failure prompt, Overview tile | Stops all running and pending steps of that run only; unfinished steps become not run |
| Expand and collapse | Plan detail, run detail, history detail | Display only |

## Live update contract

- Any change to a run (step status, log line, notification, outcome) raises a change event from `RunCoordinator`. Pages that show that run re-render within about 200 ms.
- Runs belong to the server, not the browser connection. Reloading a page or reconnecting shows the current state of all active runs.
- When a run finishes it is saved to history before it leaves the Overview.

## Configuration (appsettings.json)

| Key | Meaning | Default |
|-----|---------|---------|
| `Tyrant:DataRoot` | Folder holding `plans/`, `customers.json`, `history/` | `data` |
| `Simulation:SpeedFactor` | Multiplier on all simulated waits (2 is twice as fast) | `1` |
| `Simulation:Seed` | Seed for duration jitter so runs can be repeated | `42` |
