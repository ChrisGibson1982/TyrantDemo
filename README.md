# Tyrant (TyrantDemo)

A demo orchestrator for deploying new environments of a multi-resource Azure product.

Once infrastructure and microservices are deployed, many manual and automated steps must happen.
Tyrant drives those steps from a JSON plan file: an array of **Steps**, each with a name, description,
owner group, action type, sequence number, prerequisite numbers and params. Multiple plans can exist,
and you choose which one to run.

This is a demo: it simulates the work rather than performing real deployments.

## Spec-driven development

This repo uses [GitHub Spec Kit](https://github.com/github/spec-kit). The `.specify/` folder and the
`.claude/skills/speckit-*` skills were assembled by hand from the Spec Kit source
(commit `e22affd`, v1.5.1.dev0) because the `specify` CLI could not be installed in the build
environment. They mirror what `specify init --integration claude` generates for the bash script variant.

Workflow in Claude Code: `/speckit-constitution` → `/speckit-specify` → `/speckit-clarify` →
`/speckit-plan` → `/speckit-tasks` → `/speckit-implement`.
