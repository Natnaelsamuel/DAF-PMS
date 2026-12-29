# Agent build kit

Copy these files into the root of the NEW repository. Add the project document (exported as Markdown) as docs/PROJECT.md and the audit as docs/AUDIT.md.

## Running a task
Give one agent one task, using this prompt:

> Read AGENTS.md, docs/PROGRESS.md and docs/phases/<phase file>. Do task <ID> only. First reply with a short plan and any questions, and wait for my approval. When finished, run the checks, update docs/PROGRESS.md and report as AGENTS.md describes.

## Reviewing a task
Use a different agent or a fresh session:

> Read AGENTS.md and the task <ID>. Review the diff of this branch against main. Do not change code. Look for organization leaks, missing permission checks, race conditions, rule violations, weak or missing tests and work outside the task. Run the checks yourself. List findings by severity.

## Your part
Approve each plan, run the app yourself at the end of each phase, and merge only when checks pass.
