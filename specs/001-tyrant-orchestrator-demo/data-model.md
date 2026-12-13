# Data Model: Tyrant Orchestrator Demo

Entities come from the spec's Key Entities. Field names use the JSON spelling (camelCase). Machine-readable contracts for the three files are in [contracts/](./contracts/).

## Plan (file: `data/plans/*.json`)

| Field | Type | Rules |
|-------|------|-------|
| id | string | Required. Unique across plans. Defaults to the file name if absent. |
| name | string | Required. Shown on the plan card. |
| description | string | Required. |
| steps | Step[] | Required. At least one for a plan to be runnable (an empty plan is listed but cannot start). |

Derived (not stored): `groups` (see Group), step count, group count.

## Step (inside a plan)

| Field | Type | Rules |
|-------|------|-------|
| sequence | integer | Required. Unique within the plan. Used for ordering and for prerequisites. Applies across groups. |
| group | string | Required, non-blank. Heading the step is displayed under. |
| name | string | Required. |
| description | string | Required. |
| ownerGroup | string | Required. Label for display and simulated notifications. |
| actionType | enum | Required. `script`, `api`, `manual`, `healthCheck`, `aiSkill`. |
| requirement | enum | Required. `mandatory` or `optional`. Only `optional` steps can be skipped. |
| prerequisites | integer[] | May be empty. Each must be the sequence of another step in the same plan. No self-reference, no cycles. May point to a step under a different group. |
| params | object | Free-form. Recognised keys below. |

Recognised `params` keys (all optional):

| Key | Used by | Meaning |
|-----|---------|---------|
| durationSeconds | all | Simulated run time before speed factor. Default per action type. |
| logLines | script, api, healthCheck | Custom lines to print. Defaults are generated. |
| command / pipeline | script | Text shown in the log, for example the pipeline name. |
| method, url, expectStatus | api | Shown in the log. |
| check, expect | healthCheck | What is checked and the expected result. |
| skill, prompt, result | aiSkill | Skill name, prompt summary and the canned result shown. |
| instructions | manual | What the human is asked to do. |
| failOnAttempts | all | List of attempt numbers on which the step fails, for example `[1]` fails the first try and succeeds on retry. `[1,2,3]` keeps failing. |
| failureMessage | all | Error text logged when the step fails. |

## Group (derived, display only)

| Field | Type | Rules |
|-------|------|-------|
| heading | string | The group heading as first seen. Headings that differ only by case or spacing are the same group. |
| order | integer | Smallest sequence number among its steps. Groups are listed by this. |
| steps | Step[] | In sequence order. |
| status | enum | Derived: `waiting` (no step started), `running`, `needsAttention` (any step awaiting approval or failed), `completed` (all mandatory steps completed; optional steps completed or skipped). |
| finished / total | integer | Steps in a final state (completed or skipped) out of all steps in the group. |

A group has no behaviour. The scheduler never reads it.

## Customer (file: `data/customers.json`)

| Field | Type | Rules |
|-------|------|-------|
| id | string | Required, unique. |
| name | string | Required. Shown in the drop-down. |
| environments | CustomerEnvironment[] | Required. A customer with none is listed but cannot be deployed. |

## CustomerEnvironment

| Field | Type | Rules |
|-------|------|-------|
| id | string | Required, unique within the customer. |
| name | string | Required. For example Production, Staging, UAT. |

An environment key is `customerId/environmentId`. At most one run per environment key may be active (FR-026).

## Run

| Field | Type | Rules |
|-------|------|-------|
| id | string | Unique. |
| customerId, customerName | string | Copied at start so history stays readable if the customer file changes. |
| environmentId, environmentName | string | Likewise. |
| planId, planName | string | Likewise. |
| startedAt, endedAt | timestamp | `endedAt` is empty while active. |
| outcome | enum | `running`, `completed`, `failed`, `aborted`, `interrupted`. |
| steps | StepResult[] | One per step in the plan, including the step's group heading. |
| notifications | Notification[] | Simulated notifications raised during the run. |

## StepResult

| Field | Type | Rules |
|-------|------|-------|
| sequence | integer | Matches the plan step. |
| group, name, ownerGroup, actionType, requirement | | Copied from the plan step so history is self-contained. |
| status | enum | See state transitions. |
| attempts | integer | Number of times the step has run. |
| startedAt, endedAt | timestamp | Of the latest attempt. |
| log | LogLine[] | Timestamped lines across all attempts. |

## LogLine

| Field | Type | Rules |
|-------|------|-------|
| at | timestamp | |
| level | enum | `info`, `warn`, `error`. |
| text | string | |

## Notification

| Field | Type | Rules |
|-------|------|-------|
| at | timestamp | |
| ownerGroup | string | Group the simulated message is addressed to. |
| sequence | integer | Step that needs approval. |
| message | string | For example "Platform team: approve DNS cut-over for Contoso / Staging". |
| resolved | boolean | True once approved. |

## Run history (file: `data/history/runs.json`)

An object with a `version` number and a `runs` array of finished Runs, newest last. Only finished runs (completed, failed, aborted, interrupted) are saved. Filterable by customer and environment (FR-027).

## State transitions

### Step status

```text
waiting ──(prerequisites satisfied)──► running ──(success)──► completed
   │                                      │
   │                                      ├─(manual step)──► awaitingApproval ──(approve)──► completed
   │                                      │
   │                                      └─(failure)──► failed ──(retry)──► running
   │                                                        │
   │                                                        ├─(skip, optional only)──► skipped
   │                                                        └─(abort)──► (run aborts)
   └─(run aborted)──► notRun
```

`completed` and `skipped` satisfy a dependent step's prerequisite. `failed` blocks dependents. On abort, running steps stop and every unfinished step becomes `notRun`.

### Run outcome

- `running` while any step is not in a final state and the run has not been aborted.
- `completed` when every mandatory step is `completed` (optional steps may be `completed` or `skipped`).
- `aborted` when the presenter aborts.
- `failed` is kept for a run that cannot continue for an unexpected reason. In practice a step failing is normal and is not a failed run: it pauses that branch and offers retry, skip (optional only) or abort. If a simulator throws unexpectedly, that step is marked failed and can be retried or aborted like any other.
- `interrupted` when the application stops while the run is active.

## Validation rules mapped to requirements

| Rule | Requirement |
|------|-------------|
| Required fields present, including group heading | FR-002, FR-005, FR-034 |
| Valid actionType and requirement values | FR-005, FR-010 |
| Sequence numbers unique | FR-005 |
| Prerequisites exist, no self-reference, no cycles | FR-005 |
| Empty plan cannot start | Edge case |
| Customer file missing or invalid does not stop startup | FR-019 variant, edge case |
| Skip offered only for optional steps | FR-013 |
| One active run per environment | FR-026 |
