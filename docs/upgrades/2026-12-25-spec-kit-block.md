---
title: Remove the empty Spec Kit block from CLAUDE.md
impact: optional
features: [agents, specKit]
platforms: []
---

## Why

New apps got this block in `CLAUDE.md`. It tells coding agents to read a plan that doesn't exist, and names no file:

```markdown
<!-- SPECKIT START -->
For additional context about technologies to be used, project structure,
shell commands, and other important information, read the current plan
<!-- SPECKIT END -->
```

The `/speckit-plan` skill used to write the path of the plan there. It stopped doing that in Spec Kit 1.0.4, the version the
template now has.

## Who is affected

Apps whose `CLAUDE.md` contains `SPECKIT START`. Skip this if `.claude/skills/speckit-plan/SKILL.md` mentions `SPECKIT START`
too: your Spec Kit is older and still fills the block in.

## Steps

1. Delete the block above from `CLAUDE.md`, including both comment lines.

## Verify

`CLAUDE.md` no longer contains `SPECKIT`, and still points to `AGENTS.md`.
