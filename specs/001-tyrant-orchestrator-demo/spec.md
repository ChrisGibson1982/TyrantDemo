# Feature Specification: Tyrant Orchestrator Demo

**Feature Branch**: `001-tyrant-orchestrator-demo`

**Created**: 2026-12-11

**Status**: Draft

**Input**: User description: "Tyrant: a demo orchestrator, presented live on screen in a meeting, that explains how a new environment of a multi-resource Azure product is brought up after infrastructure and microservices are deployed. It simulates the work and does not perform real deployments. It is driven by JSON plan files, each containing an array of Steps with name, description, ownerGroup, actionType, sequence number, prerequisite sequence numbers and params. Multiple plans exist and the user picks one from cards on a start screen. The simulation shows dependency ordering (steps unlock when prerequisites complete, independent steps run in parallel), manual approval gates (a simulated notification is sent to the step's owner group, then the presenter approves), failures and retries (retry/skip/abort), and live logs and progress. Action types: automated script/pipeline run, API call, manual task, verification/health check, and run an AI skill (simulated output). Run history is saved to a local file and past runs can be viewed."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Choose a plan and run it end to end (Priority: P1)

A presenter opens Tyrant in front of an audience, sees the available plans as cards on a start screen, picks one, reviews its steps, and starts a simulated run. The run walks through every step in dependency order, showing each step's status, its live log output and overall progress, until the plan completes.

**Why this priority**: This is the core concept being demonstrated: a single orchestrator that coordinates every post-deployment step. Without it there is nothing to show.

**Independent Test**: Can be fully tested by loading one plan, starting a run with no failures or manual steps configured, and confirming every step reaches a completed state in an order that respects its prerequisites.

**Acceptance Scenarios**:

1. **Given** several plans are available, **When** the presenter opens the start screen, **Then** each plan appears as a card showing its name, description and step count.
2. **Given** the presenter selects a plan card, **When** the plan opens, **Then** all of its steps are listed in sequence with name, description, owner group, action type and prerequisites before anything runs.
3. **Given** a plan is ready to run, **When** the presenter starts the run, **Then** steps begin executing and each shows a status (waiting, running, awaiting approval, completed, failed, skipped) that updates live.
4. **Given** a run is in progress, **When** steps complete, **Then** an overall progress indicator and a live log for the selected step update without the presenter refreshing anything.

---

### User Story 2 - See dependency ordering and parallel execution (Priority: P1)

During a run, the audience can see which steps are locked because their prerequisites are not finished, which have just unlocked, and which independent steps are running at the same time.

**Why this priority**: Showing ordering and parallelism is what distinguishes an orchestrator from a checklist, and it is central to the explanation.

**Independent Test**: Can be tested with a plan containing a chain of dependent steps plus two independent steps, confirming dependent steps never start early and independent steps run concurrently.

**Acceptance Scenarios**:

1. **Given** a step has prerequisites that are not yet completed, **When** the run is in progress, **Then** the step is shown as waiting and does not start.
2. **Given** all prerequisites of a step have completed, **When** the last one finishes, **Then** the step unlocks and starts automatically.
3. **Given** two steps share no unfinished prerequisites, **When** both are unlocked, **Then** they run at the same time and both are visibly running.
4. **Given** a plan view, **When** the presenter looks at it, **Then** the relationships between steps and their prerequisites are visible.

---

### User Story 3 - Manual approval gates with owner groups (Priority: P2)

Some steps are manual tasks owned by a group (for example a platform or QA team). When such a step is reached, Tyrant shows a simulated notification sent to that owner group and pauses until the presenter approves it, then the run continues.

**Why this priority**: Real environment setup mixes automated and human steps. Showing the hand-off to a named group makes the concept relatable.

**Independent Test**: Can be tested with a plan containing one manual step, confirming the run pauses, a notification to the owner group is shown, and the run only continues after approval.

**Acceptance Scenarios**:

1. **Given** a run reaches a manual task step, **When** it unlocks, **Then** the step shows "awaiting approval" and a simulated notification addressed to its owner group is displayed.
2. **Given** a step is awaiting approval, **When** the presenter approves it, **Then** the step completes and its dependents unlock.
3. **Given** a step is awaiting approval, **When** nobody approves it, **Then** the run does not proceed past it and independent steps may still continue.

---

### User Story 4 - Failures and recovery (Priority: P2)

A step can fail during a run. Tyrant shows the failure clearly, with its log output, and lets the presenter retry the step, skip it, or abort the run.

**Why this priority**: Handling failure is a key reason to use an orchestrator, so the demo must be able to show it on demand.

**Independent Test**: Can be tested with a plan where one step is configured to fail on its first attempt, confirming that retry succeeds on a later attempt, and that skip and abort each produce the expected outcome.

**Acceptance Scenarios**:

1. **Given** a step is configured to fail, **When** it runs, **Then** it shows as failed with an error in its log and the run pauses on the failure.
2. **Given** a step has failed, **When** the presenter chooses retry, **Then** the step runs again and, if it succeeds, the run continues.
3. **Given** an optional step has failed, **When** the presenter chooses skip, **Then** the step is marked skipped and its dependents proceed as if it were satisfied.
4. **Given** a mandatory step has failed, **When** the failure options are shown, **Then** only retry and abort are offered and skip is not available.
4. **Given** a step has failed, **When** the presenter chooses abort, **Then** the run stops, remaining steps are marked not run, and the run is recorded as aborted.

---

### User Story 5 - Different action types, including an AI skill step (Priority: P3)

Steps can be of different types: automated script or pipeline run, API call, manual task, verification or health check, and run an AI skill. Each type looks distinct and produces believable simulated output, including simulated AI skill output.

**Why this priority**: Variety conveys that Tyrant can coordinate any kind of work, but a run is still meaningful with only a few types.

**Independent Test**: Can be tested with a plan containing one step of each type, confirming each shows its type and produces simulated output in its log.

**Acceptance Scenarios**:

1. **Given** a step of any supported action type, **When** it runs, **Then** its type is displayed and its log shows output appropriate to that type.
2. **Given** a step of type "run an AI skill", **When** it runs, **Then** the skill name and a simulated result are shown, and it is clear that no real AI call is made.
3. **Given** a verification or health check step, **When** it runs, **Then** it reports a pass or fail result that affects whether dependents proceed.

---

### User Story 6 - View past runs (Priority: P3)

After a run finishes, its outcome is saved to a local file. The presenter can open a history view and see previous runs with the plan used, start and end times, outcome and per-step results.

**Why this priority**: History shows auditability and repeatability, but the demo works without it.

**Independent Test**: Can be tested by completing two runs, restarting the application, and confirming both runs appear in the history with correct details.

**Acceptance Scenarios**:

1. **Given** a run has completed, failed or been aborted, **When** it ends, **Then** a record of it is saved locally.
2. **Given** past runs exist, **When** the presenter opens the history view, **Then** they see a list of runs and can open one to see each step's result and log.
3. **Given** the application is restarted, **When** the presenter opens the history view, **Then** previously saved runs are still listed.

---

### User Story 7 - Deploy several customers at once (Priority: P1)

The presenter starts deployments for several customers together, each on the plan that suits them. For example, customer 1 deploys using plan 1 while customers 2 and 3 deploy using plan 2. An overview shows every active deployment side by side, and the presenter can open any one to see its steps, logs and approvals, then return to the overview.

**Why this priority**: Deploying many customers in parallel is how the real process is used, and it is a key part of the concept being explained.

**Independent Test**: Can be tested by starting customer 1 on plan 1 and customers 2 and 3 on plan 2, confirming all three run at the same time, and that failing or approving a step in one has no effect on the others.

**Acceptance Scenarios**:

1. **Given** the presenter chooses customers and a plan for each, **When** they start the deployments, **Then** one independent run begins per customer and all appear in the overview.
2. **Given** customers 2 and 3 are both running plan 2, **When** customer 2's run fails on a step, **Then** customer 3's run keeps going and customer 2's failure is flagged in the overview.
3. **Given** several runs are awaiting approval, **When** the presenter views the overview, **Then** each pending approval shows its customer and plan, and approving one affects only that customer's run.
4. **Given** a customer already has an active run, **When** the presenter tries to start another for the same customer, **Then** it is refused with a clear message.
5. **Given** the overview is showing, **When** the presenter opens one deployment, **Then** they see that run's full step view and can return to the overview.

---

### Edge Cases

- A plan file is missing required fields, is not valid JSON, or has an unrecognised action type: the plan is shown as unavailable with a clear message, and other plans remain usable.
- A step lists a prerequisite sequence number that does not exist, or the prerequisites form a cycle: the plan is rejected before running, with a message identifying the problem.
- Two steps share the same sequence number: the plan is rejected with a message.
- A plan contains no steps: it is shown on the start screen but cannot be started.
- A step is skipped and another step depends on it: only optional steps can be skipped, and their dependents proceed as if the prerequisite were satisfied, with the skip shown clearly.
- A step has no requirement level or an invalid one: the plan is rejected with a message.
- The same customer is selected for two deployments at once: the second is refused with a message while the first is active.
- One customer's run fails or is aborted while others are running: the other runs carry on unaffected.
- Many customers are running at once and several need approval: each pending approval is clearly attributed to its customer and plan so the presenter approves the right one.
- The presenter closes or reloads the page during a run: the run is not silently lost; its state is recorded as interrupted in history.
- The history file is missing, unreadable or corrupted: the application still starts and shows an empty history with a notice.
- Many steps run in parallel: the display stays readable and every running step is visible.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST load plans from JSON files, where each plan contains a name, a description and an ordered array of Steps.
- **FR-002**: Each Step MUST have a name, description, owner group, action type, sequence number, a requirement level (mandatory or optional), a list of prerequisite sequence numbers (which may be empty) and a set of parameters.
- **FR-003**: System MUST display all available plans as cards on a start screen and allow the presenter to select one.
- **FR-004**: System MUST show the full list of steps for a selected plan, including each step's details and prerequisites, before a run starts.
- **FR-005**: System MUST validate a plan before allowing a run and report problems (invalid JSON, missing fields, unknown action types, duplicate sequence numbers, missing prerequisites, circular dependencies) without affecting other plans.
- **FR-006**: System MUST only start a step once all of its prerequisite steps have completed (or, for optional steps only, been skipped).
- **FR-007**: System MUST start independent unlocked steps at the same time and show them running together.
- **FR-008**: System MUST show each step's current status (waiting, running, awaiting approval, completed, failed, skipped, not run) and update it live during a run.
- **FR-009**: System MUST show overall run progress and a live log for each step.
- **FR-010**: System MUST support these action types: automated script or pipeline run, API call, manual task, verification or health check, and run an AI skill.
- **FR-011**: System MUST simulate every action type; it MUST NOT perform real deployments, call real services or call a real AI model, and MUST make clear it is a simulation.
- **FR-012**: For manual task steps, System MUST display a simulated notification to the step's owner group and pause the step until the presenter approves it.
- **FR-013**: When a step fails, System MUST pause that branch of the run, show the failure and its log, and offer retry and abort. Skip MUST be offered only when the step is optional; a failed mandatory step can never be skipped.
- **FR-014**: System MUST allow the presenter to configure or script which steps fail, and on which attempts, so failure and recovery can be shown on demand.
- **FR-015**: Aborting a run MUST stop all running and pending steps of that run only, and record the run as aborted. Other runs, including those for other customers, MUST be unaffected.
- **FR-016**: System MUST produce believable simulated log output for each step, including a simulated result for AI skill steps.
- **FR-017**: System MUST save a record of every finished run (completed, failed, aborted or interrupted) to a local file, including plan used, start and end times, overall outcome and per-step results and logs.
- **FR-018**: System MUST provide a history view listing past runs and allowing a run's details to be opened, and past runs MUST persist across application restarts.
- **FR-019**: System MUST remain usable if the history file is missing or corrupted.
- **FR-020**: System MUST be legible when projected on a screen in a meeting: large readable status indicators, clear step states and no reliance on small text to follow a run.
- **FR-021**: System MUST show each step's requirement level (mandatory or optional) in the plan view and during a run.
- **FR-022**: System MUST treat each deployment as a run for exactly one customer and one plan, and MUST allow several runs to be active at the same time.
- **FR-023**: The presenter MUST be able to start deployments for one or more customers in a single action, choosing the plan for each customer, so that different customers can run different plans at once (for example, customer 1 on plan 1 while customers 2 and 3 run plan 2) and several customers can share the same plan.
- **FR-024**: Runs MUST be fully independent: each has its own step states, logs, progress, approvals, failures and outcome, and nothing in one run changes another.
- **FR-025**: System MUST provide an overview showing all active deployments, with customer, plan, overall progress and any step needing attention (awaiting approval or failed), and let the presenter open any one to see its detail.
- **FR-026**: System MUST NOT allow more than one active run for the same customer at the same time.
- **FR-027**: Every saved run record and history entry MUST identify its customer, and the history view MUST be filterable by customer.

### Key Entities *(include if feature involves data)*

- **Plan**: A named collection of Steps that describes how to bring up one kind of environment. Has a name, description and an ordered list of steps.
- **Step**: One unit of work in a plan. Has a name, description, owner group, action type, sequence number, requirement level (mandatory or optional), prerequisite sequence numbers and parameters.
- **Customer**: The customer an environment is being deployed for. Each run belongs to one customer, and a customer has at most one active run at a time.
- **Owner Group**: The team responsible for a step (for example platform, QA, support). Used for notifications on manual steps and for display.
- **Action Type**: The kind of work a step represents: automated script or pipeline run, API call, manual task, verification or health check, run an AI skill.
- **Run**: One execution of a plan for one customer. Has a customer, a plan, start and end times, overall outcome and one Step Result per step.
- **Step Result**: The outcome of one step within a run: status, attempts, timestamps and log output.
- **Run History**: The saved collection of finished Runs, stored locally.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A presenter can go from the start screen to a running plan in under 30 seconds and 3 selections.
- **SC-002**: A complete run of a sample plan of about 15 steps finishes in under 3 minutes, with no manual intervention other than approvals, so it fits comfortably in a meeting.
- **SC-003**: In 100% of runs, no step starts before all of its prerequisites have completed or been skipped.
- **SC-004**: A first-time viewer can correctly say which steps are running, waiting, blocked and finished from the display alone, without the presenter explaining the legend.
- **SC-005**: The presenter can demonstrate a failure, retry, skip and abort during one session, each reachable in no more than 2 actions after the failure appears.
- **SC-006**: 100% of finished runs appear in the history view, including after the application is restarted.
- **SC-007**: A new plan can be added by creating a JSON file only, with no other changes, and it appears on the start screen at next load.
- **SC-008**: An invalid plan is identified with a specific, readable problem description in 100% of tested invalid cases, and never prevents valid plans from loading.
- **SC-009**: The presenter can start three customer deployments across two different plans in one action, and all three progress at the same time with no step in one run affecting another.
- **SC-010**: In 100% of tested cases, a failed mandatory step never offers skip, and a failed optional step does.

## Assumptions

- The audience is internal colleagues and stakeholders; the presenter is the only person operating the application, so no user accounts or sign-in are needed.
- Tyrant is a demonstration tool: all work is simulated, no real Azure resources, pipelines, APIs or AI models are touched, and no secrets are required.
- Technology and hosting choices are made in the planning phase. The presenter has already chosen a .NET web application shown live on screen.
- Plan files are stored in a known local folder, and adding or editing a plan means editing JSON files by hand.
- Simulated step durations and log content are generated or scripted so runs are repeatable; step parameters may influence durations, outcomes and log text.
- Only optional steps can be skipped. When an optional step is skipped, its dependents proceed as if the prerequisite were satisfied, and the skip is shown clearly in the run and history. A mandatory step must complete for its run to complete.
- Customers are simple named labels (for example "Customer 1") held in a local list the presenter can edit; no customer data, billing or access control is involved. A starter list is provided with the demo.
- Parallel execution is bounded only by dependencies; there is no limit on concurrent steps in v1.
- Run history is kept in a local file with no automatic deletion; no multi-user access, export or sharing is in scope for v1.
- Owner groups are labels used for display and simulated notifications; no real notification is sent and no group-based access control is enforced.
- Several runs can be active at once, one per customer. The practical number shown on one screen is up to about 6 simultaneous deployments for v1.
- Mobile and small-screen layouts are out of scope; the target is a laptop or projector display.
