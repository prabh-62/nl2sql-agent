# 0012. Security and routine updates merge and deploy themselves

- Status: accepted (2026-12-24)

## Context

App Service patches Linux and .NET ([ADR 0003](0003-app-service-f1-with-bicep.md)), but nobody patches the NuGet and npm packages the app ships with. Those fixes shouldn't wait for a person.

## Decision

- **Dependabot opens security updates right away and routine updates weekly.** Routine ones skip releases less than 7 days old, which helps avoid hijacked packages.
- **Patch and minor updates merge automatically** (`dependabot-merge.yml`) once `ci` passes. Every commit must be signed by Dependabot and every update marked patch or minor. Major versions and workflow files wait for a person.
- **The safety tests run twice:** on the pull request, before the merge, and again on `main`, before the deploy. GitHub doesn't start workflows for merges made with its own token, so the merge workflow starts `ci` on `main` itself. `deploy.yml` deploys only if everything passes.
- **CI's failed jobs rerun up to twice** (`ci-rerun.yml`), on `main` and on Dependabot's pull requests. Azure SQL's firewall admits Azure addresses, but some GitHub machines run on other clouds and are refused. A rerun gets a new machine. We chose this over letting CI change the firewall, which would need an identity with more power in Azure.
- **`deploy.yml` never deploys a pull request's run.** Its `branches: [main]` filter only matches a name, which a fork's branch can share.
- **The example queries are tested as of the last day with data**, so ageing demo data can't block a security fix.

## Consequences

- A fix that fails any check stays open as a pull request. If `ci` then fails on `main`, nothing deploys until someone fixes, reverts or reruns it.
- Vite+ needs a person: `vite-plus` and `@voidzero-dev/vite-plus-core` must be the same version, and Dependabot only updates the first, so the web build fails. Routine updates skip both; security fixes still open a pull request.
- CI doesn't run the evals, so an AI package update could lower answer accuracy without failing a check.
- Only vulnerabilities in GitHub's advisory database, with a fixed version available, are covered.
