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
4. **Given** a customer environment already has an active run, **When** the presenter tries to start another for the same environment, **Then** it is refused with a clear message.
5. **Given** the overview is showing, **When** the presenter opens one deployment, **Then** they see that run's full step view and can return to the overview.
6. **Given** a customer has several environments, **When** the presenter starts deployments for two of them, **Then** both run at the same time as separate runs.

---

### User Story 8 - Pick customers and environments, and show adding them (Priority: P2)

Before deploying, the presenter chooses a customer from a drop-down and then one of that customer's environments from a second drop-down. An "Add customer" action opens a dialog for a new customer name and its environments, and an "Add environment" action does the same for an existing customer. The dialogs are there to show the idea; they do not have to save anything.

**Why this priority**: It makes the multi-customer, multi-environment idea concrete on screen, but deployments can still be demonstrated with just the ready-made customers.

**Independent Test**: Can be tested by opening the drop-downs, confirming the ready-made customers and their environments appear, and opening both dialogs.

**Acceptance Scenarios**:

1. **Given** the demo has started, **When** the presenter opens the customer drop-down, **Then** several customers are listed.
2. **Given** a customer is selected, **When** the presenter opens the environment drop-down, **Then** only that customer's environments are listed, and there are several.
3. **Given** the presenter chooses "Add customer", **When** the dialog opens, **Then** it shows fields for a customer name and one or more environments, with confirm and cancel actions.
4. **Given** the add customer dialog is open, **When** the presenter confirms, **Then** the dialog closes with a clear simulated confirmation and the lists are unchanged.
5. **Given** a customer is selected, **When** the presenter chooses "Add environment", **Then** a similar show-only dialog opens for that customer.

---

### User Story 9 - Expand steps to see sub-steps (Priority: P2)

Each plan has 6 top-level steps that give the audience a simple, high-level view of the deployment. The presenter can expand any step to reveal its sub-steps (for example 4 each) and the detail inside them, and collapse it again. During a run, collapsed steps still show their overall status and progress, so the audience can follow the big picture and drill into the detail when they choose.

**Why this priority**: It lets the same demo work at two levels, a quick overview and a detailed walkthrough, depending on the audience and the time available.

**Independent Test**: Can be tested with a plan of 6 steps with 4 sub-steps each, confirming that steps start collapsed, expand to show their sub-steps, and that a running step's progress is visible without expanding.

**Acceptance Scenarios**:

1. **Given** a plan is opened, **When** the step list appears, **Then** it shows 6 steps, all collapsed, each indicating it has sub-steps and how many.
2. **Given** a step is collapsed, **When** the presenter expands it, **Then** its sub-steps appear with their name, description, owner group, action type, requirement level and prerequisites.
3. **Given** a run is in progress and a step is collapsed, **When** its sub-steps complete one by one, **Then** the collapsed step shows its status and progress (for example 2 of 4 done) updating live.
4. **Given** a step is collapsed, **When** one of its sub-steps needs approval or fails, **Then** the collapsed step clearly shows it needs attention.
5. **Given** the presenter chooses expand all, **When** the view updates, **Then** every step shows its sub-steps, and collapse all returns to the 6-step overview.
6. **Given** a sub-step is selected, **When** the presenter views it, **Then** they see its own live log, and a finished run in history shows the same sub-step detail.

---

### Edge Cases

- A plan file is missing required fields, is not valid JSON, or has an unrecognised action type: the plan is shown as unavailable with a clear message, and other plans remain usable.
- A step lists a prerequisite sequence number that does not exist, or the prerequisites form a cycle: the plan is rejected before running, with a message identifying the problem.
- Two steps share the same sequence number: the plan is rejected with a message.
- A plan contains no steps: it is shown on the start screen but cannot be started.
- A step is skipped and another step depends on it: only optional steps can be skipped, and their dependents proceed as if the prerequisite were satisfied, with the skip shown clearly.
- A step has no requirement level or an invalid one: the plan is rejected with a message.
- The same customer environment is selected for two deployments at once: the second is refused with a message while the first is active.
- The customer file is missing, empty or invalid: the application still starts, shows a clear notice, and the customer drop-down is empty or limited to the valid entries.
- A customer has no environments: it is listed but cannot be deployed until an environment exists.
- The presenter changes the customer selection: the environment drop-down resets so an environment from a different customer can never be chosen.
- One customer's run fails or is aborted while others are running: the other runs carry on unaffected.
- Many customers are running at once and several need approval: each pending approval is clearly attributed to its customer and plan so the presenter approves the right one.
- A sub-step lists a prerequisite that is not one of its siblings, does not exist, or forms a cycle: the plan is rejected with a message naming the step and sub-step.
- Two sub-steps in the same step share a sequence number: the plan is rejected (the same number may be reused in different steps).
- A step has an empty sub-step list: it is treated as having no sub-steps and must have its own action type.
- A sub-step fails or needs approval while its step is collapsed: the collapsed step clearly flags it so it cannot be missed, and the presenter can act on it from the summary or after expanding.
- A mandatory step contains only optional sub-steps, or an optional step contains mandatory sub-steps: each level follows its own requirement level, and the plan view makes the combination visible.
- A step with sub-steps is aborted partway: finished sub-steps keep their results and the rest are marked not run.
- The presenter closes or reloads the page during a run: the run is not silently lost; its state is recorded as interrupted in history.
- The history file is missing, unreadable or corrupted: the application still starts and shows an empty history with a notice.
- Many steps run in parallel: the display stays readable and every running step is visible.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST load plans from JSON files, where each plan contains a name, a description and an ordered array of Steps.
- **FR-002**: Each Step MUST have a name, description, owner group, sequence number, a requirement level (mandatory or optional), a list of prerequisite sequence numbers (which may be empty) and a set of parameters. A step MUST also have an action type unless it is broken down into sub-steps, in which case its sub-steps carry the action types.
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
- **FR-022**: System MUST treat each deployment as a run for exactly one customer environment and one plan, and MUST allow several runs to be active at the same time.
- **FR-023**: The presenter MUST be able to start deployments for one or more customer environments in a single action, choosing the plan for each, so that different customers can run different plans at once (for example, customer 1 on plan 1 while customers 2 and 3 run plan 2) and several customers can share the same plan.
- **FR-024**: Runs MUST be fully independent: each has its own step states, logs, progress, approvals, failures and outcome, and nothing in one run changes another.
- **FR-025**: System MUST provide an overview showing all active deployments, with customer, plan, overall progress and any step needing attention (awaiting approval or failed), and let the presenter open any one to see its detail.
- **FR-026**: System MUST NOT allow more than one active run for the same customer environment at the same time. Different environments of the same customer MAY run at the same time.
- **FR-027**: Every saved run record and history entry MUST identify its customer and environment, and the history view MUST be filterable by customer and environment.
- **FR-028**: Customers and their environments MUST be chosen from drop-down lists: the presenter picks a customer, then one of that customer's environments.
- **FR-029**: Each customer MUST be able to have multiple environments (for example Production, Staging and UAT), and the drop-down for environments MUST show only the selected customer's environments.
- **FR-030**: System MUST provide an "Add customer" action that opens a dialog for entering a customer name and one or more environments. For the demo the dialog is for show only: it MUST look complete and usable, and confirming it MAY close with a simulated success message without saving anything or changing the lists.
- **FR-031**: System MUST provide an equivalent "Add environment" action for an existing customer, with the same show-only behaviour.
- **FR-032**: Customers and their environments MUST be stored in their own JSON file, separate from plan files, and loaded when the application starts.
- **FR-033**: The demo MUST ship with a customer file containing several customers, each with several environments, so that multi-customer and multi-environment deployments can be shown without any setup.
- **FR-034**: A step MAY contain a list of sub-steps. Each sub-step MUST have the same fields as a step (name, description, owner group, action type, sequence number, requirement level, prerequisites and parameters), with its sequence number and prerequisites relating only to its sibling sub-steps within the same parent.
- **FR-035**: The demo MUST ship with plans of 6 top-level steps, where each step can be expanded to reveal sub-steps (for example 4 each).
- **FR-036**: In the plan view and during a run, the presenter MUST be able to expand and collapse each step individually, and expand or collapse all steps at once. Steps MUST start collapsed.
- **FR-037**: A collapsed step MUST show a summary of its sub-steps without expanding: its overall status, how many sub-steps are finished out of the total, and a clear marker when any sub-step is running, awaiting approval or failed.
- **FR-038**: A step's status MUST be derived from its sub-steps: running while any sub-step is running, completed when all mandatory sub-steps have completed (optional sub-steps may be completed or skipped), failed when a mandatory sub-step has failed and not been recovered, and aborted or not run accordingly.
- **FR-039**: Sub-steps MUST follow all the same behaviour as steps: dependency ordering and parallelism among siblings, mandatory or optional handling, manual approval with owner group notifications, failure with retry, skip (optional only) and abort, live logs and simulated action types.
- **FR-040**: A step MUST NOT start until all its prerequisite steps are completed (or skipped when optional), and its sub-steps MUST NOT start before the step itself is unlocked.
- **FR-041**: Sub-steps MUST be included in saved run history, with their own status, attempts and logs, and be viewable when a past run is opened.
- **FR-042**: Only one level of sub-steps is required; sub-steps of sub-steps are out of scope.

### Key Entities *(include if feature involves data)*

- **Plan**: A named collection of Steps that describes how to bring up one kind of environment. Has a name, description and an ordered list of steps.
- **Step**: One top-level unit of work in a plan. Has a name, description, owner group, sequence number, requirement level (mandatory or optional), prerequisite sequence numbers, parameters, and either an action type or a list of sub-steps.
- **Sub-step**: A smaller unit of work inside a step, with the same fields as a step. Its sequence number and prerequisites relate only to the other sub-steps in the same step. A step's status is derived from its sub-steps.
- **Customer**: A named customer that environments are deployed for. Has a name and several environments. Held in a separate customer file.
- **Environment**: A named deployment target belonging to one customer (for example Production, Staging, UAT). Each run targets exactly one environment, and an environment has at most one active run at a time.
- **Owner Group**: The team responsible for a step (for example platform, QA, support). Used for notifications on manual steps and for display.
- **Action Type**: The kind of work a step represents: automated script or pipeline run, API call, manual task, verification or health check, run an AI skill.
- **Run**: One execution of a plan for one customer. Has a customer, an environment, a plan, start and end times, overall outcome and one Step Result per step.
- **Step Result**: The outcome of one step or sub-step within a run: status, attempts, timestamps and log output. A step's result includes the results of its sub-steps.
- **Run History**: The saved collection of finished Runs, stored locally.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A presenter can go from the start screen to a running plan in under 30 seconds and 3 selections.
- **SC-002**: A complete run of a sample plan of 6 steps with about 4 sub-steps each finishes in under 3 minutes, with no manual intervention other than approvals, so it fits comfortably in a meeting.
- **SC-003**: In 100% of runs, no step starts before all of its prerequisites have completed or been skipped.
- **SC-004**: A first-time viewer can correctly say which steps are running, waiting, blocked and finished from the display alone, without the presenter explaining the legend.
- **SC-005**: The presenter can demonstrate a failure, retry, skip and abort during one session, each reachable in no more than 2 actions after the failure appears.
- **SC-006**: 100% of finished runs appear in the history view, including after the application is restarted.
- **SC-007**: A new plan can be added by creating a JSON file only, with no other changes, and it appears on the start screen at next load.
- **SC-008**: An invalid plan is identified with a specific, readable problem description in 100% of tested invalid cases, and never prevents valid plans from loading.
- **SC-009**: The presenter can start three customer deployments across two different plans in one action, and all three progress at the same time with no step in one run affecting another.
- **SC-010**: In 100% of tested cases, a failed mandatory step never offers skip, and a failed optional step does.
- **SC-011**: The demo opens with at least 3 customers, each with at least 3 environments, selectable from drop-downs with no setup.
- **SC-012**: The add customer and add environment dialogs can be opened and closed within 2 actions each, and never change the saved customer file.
- **SC-013**: A viewer can tell the status and progress of every one of the 6 steps from the collapsed view alone, and can reach any sub-step's details in no more than 2 actions.

## Assumptions

- The audience is internal colleagues and stakeholders; the presenter is the only person operating the application, so no user accounts or sign-in are needed.
- Tyrant is a demonstration tool: all work is simulated, no real Azure resources, pipelines, APIs or AI models are touched, and no secrets are required.
- Technology and hosting choices are made in the planning phase. The presenter has already chosen a .NET web application shown live on screen.
- Plan files are stored in a known local folder, and adding or editing a plan means editing JSON files by hand.
- Simulated step durations and log content are generated or scripted so runs are repeatable; step parameters may influence durations, outcomes and log text.
- Only optional steps can be skipped. When an optional step is skipped, its dependents proceed as if the prerequisite were satisfied, and the skip is shown clearly in the run and history. A mandatory step must complete for its run to complete.
- Customers and their environments are simple named labels held in a separate local JSON file that the presenter can edit by hand; no real customer data, billing or access control is involved. A starter file with several customers, each with several environments, ships with the demo.
- The add customer and add environment dialogs are visual only for v1 and do not save anything; the JSON file is the source of truth.
- Sample plans have 6 top-level steps with roughly 4 sub-steps each (about 24 sub-steps in total); this is a guide, and a step may have more or fewer sub-steps or none.
- Sub-steps are shown inline under their step and nest one level only. Parallelism applies among steps and among sibling sub-steps.
- A step that contains sub-steps has no action type of its own; its sub-steps do the work.
- Parallel execution is bounded only by dependencies; there is no limit on concurrent steps in v1.
- Run history is kept in a local file with no automatic deletion; no multi-user access, export or sharing is in scope for v1.
- Owner groups are labels used for display and simulated notifications; no real notification is sent and no group-based access control is enforced.
- Several runs can be active at once, one per customer. The practical number shown on one screen is up to about 6 simultaneous deployments for v1.
- Mobile and small-screen layouts are out of scope; the target is a laptop or projector display.
