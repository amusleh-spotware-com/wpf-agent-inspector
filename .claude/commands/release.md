---
description: Cut a release - derive the version, close the review, rewrite CHANGELOG, commit, push, wait for CI, tag, wait for the Release workflow and the GitHub release, then wait until the version is live on NuGet.
argument-hint: "[optional: explicit version, e.g. 0.2.0 - otherwise derived from [Unreleased]]"
---

# 🚫 HARD GATE - a release is public the moment it is pushed. Every phase runs, in order.

`nuget delete` only **unlists**. `$ARGUMENTS` - if it parses as `X.Y.Z`, that is the version; otherwise
the version is **derived** in R4.

**Banned for the whole run:** `AskUserQuestion` and handing work back; tagging while a review is open or
with an unaddressed CRITICAL/WARNING; tagging on a red build, suite, format verify or CI run; re-tagging,
moving or deleting a pushed tag; implementing features; `Read`/`Grep`/`Glob`/`Edit`/`Write` and
`Bash: git status`/`git diff`/`dotnet build`/`dotnet test` (terse-sharp calls instead); a blind wait;
`git add -A`; a `Co-Authored-By:` trailer.

## R0 - Preflight

1. Invoke the `terse-sharp` skill; `load_workspace WpfAgentInspector.slnx`; pass `workspace: "WpfAgentInspector"`.
2. `Bash: git fetch origin --tags && git switch main && git pull --ff-only`.
3. `changed_files` - uncommitted work is **not** released; list it in the report.
4. `history baseRef=<last tag>..HEAD` - an empty range means nothing to release: report and stop.

## R1 - What is being released

`read_text CHANGELOG.md section="## [Unreleased]"`; cross-check every entry against the commit range
(`diff_symbols baseRef=<last tag>`). Classify each entry: contract-affecting (a tool removed or renamed, a
parameter made required, a response format or the pipe protocol changed) / additive / fix.

## R2 - Local gates, each read before the next

1. `build` - read it. 2. `run_tests` over the whole solution - unit, integration and E2E. 3. `gate`.
4. `cleanup verify=true fix=ci` - both CI format commands in one call. Any red: fix, restart at 1.

## R3 - The review must be closed before the tag exists

Run the `code-review-gate` skill over `changed_files baseRef=<last tag>` + `diff_symbols baseRef=<last tag>`,
spawn the fresh-context reviewer with the terse-sharp preamble, read its report, fix every CRITICAL and
WARNING, re-run R2, re-review the fixes only.

## R4 - Version and CHANGELOG

Version = `$ARGUMENTS`, else the highest class from R1 applied to the newest tag (`history tags=true`):
MAJOR / MINOR / PATCH (below 1.0.0 a contract change bumps MINOR). The tag must not exist. Rename
`## [Unreleased]` to `## [X.Y.Z] - <today>`, open a fresh `## [Unreleased]`, add
`[X.Y.Z]: https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/v<previous>...vX.Y.Z` (the form every
entry after 0.1.0 uses) and repoint
`[Unreleased]` to `https://github.com/amusleh-spotware-com/wpf-agent-inspector/compare/vX.Y.Z...HEAD`.

## R5 - Commit and push

Stage by path (`CHANGELOG.md` and R3 fixes), `git commit -m "Release X.Y.Z"`, `history commit=HEAD` to
confirm the content, `git push origin main`.

## R6 - CI green on that commit

`python "$HOME/.claude/skills/ci-wait/scripts/ci_wait.py" --sha <full sha>` with `run_in_background`.
A red leg: read the failing job's log, fix, R2, push, wait again. The tag is not created on red.

## R7 - Tag and watch the Release workflow

`git tag vX.Y.Z && git push origin vX.Y.Z`, then wait for `release.yml` the same way. It builds the
bootstraps for win-x64, win-x86 and win-arm64, runs every test, packs, verifies the payload, installs the
packed tool and runs `wpf-agent-inspector doctor`, publishes through NuGet trusted publishing (owner `AlgoDeveloper`,
repository `amusleh-spotware-com/wpf-agent-inspector`, workflow `release.yml`, environment `production`) and creates
the GitHub release. A failure: fix on main and tag the **next patch**; never move the tag.

## R8 - Live on NuGet

Poll `https://api.nuget.org/v3-flatcontainer/wpfagentinspector/index.json` every 30 s, capped at 30 minutes,
re-checking each time that the release run is still `completed/success`. The registration endpoint lags
the flat container by about a minute.

## R9 - Report

Version and class, commit range, gate results with counts, review verdict, CHANGELOG links, CI and
release run URLs, the GitHub release URL, NuGet availability and timing, and any DEGRADED phase.
