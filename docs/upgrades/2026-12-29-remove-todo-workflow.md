---
title: Remove the workflow that turns TODO comments into issues
impact: optional
features: [ci]
platforms: []
---

## Why

`.github/workflows/todo.yml` should open a GitHub issue for each new `TODO` comment on `main`. It never asked for the right to
do that. New repositories only give workflows read access, so it runs on every push, succeeds and does nothing. In a private
repository, it also uses up build minutes.

## Who is affected

Apps that have `.github/workflows/todo.yml`. Skip this if it opens issues for you and you want to keep it.

## Steps

1. Delete `.github/workflows/todo.yml`.

If you'd rather have those issues, keep the file and add the missing rights to its job instead:

```yaml
jobs:
    build:
        runs-on: "ubuntu-latest"
        permissions:
            contents: read
            issues: write
```

## Verify

Push to `main`. **Run TODO to Issue** doesn't start anymore. If you kept it, push a new `TODO` comment and look for its issue.
