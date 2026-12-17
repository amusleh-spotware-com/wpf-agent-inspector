# Releasing

## How versioning works

The version is **derived from git tags** by [MinVer](https://github.com/adamralph/minver). There is
no version number stored in any file.

| Situation | Version produced |
|---|---|
| Tag `v0.2.0` is on `HEAD` | `0.2.0` |
| 5 commits after `v0.2.0` | `0.2.1-alpha.0.5` |
| No tag at all | `0.0.0-alpha.0.<height>` |
| Tag `v0.3.0-rc.1` on `HEAD` | `0.3.0-rc.1` (a prerelease) |

> CI must check out with `fetch-depth: 0`. A shallow clone has no tags, so MinVer would fall back to
> `0.0.0-alpha.0` and publish a wrong version. Both workflows already do this.

## Semantic versioning, applied to this project

- **MAJOR** - a shipped MCP tool is removed or renamed, a parameter becomes required, a response format
  changes in a way an agent could have parsed, or the agent pipe protocol (`ProtocolInfo.Version`) changes.
- **MINOR** - a new tool, a new optional parameter, a new field in a response.
- **PATCH** - a bug fix that changes no contract.

## Cutting a release

```bash
# 1. main is green and CHANGELOG.md has entries under [Unreleased]
# 2. move them under a new version heading with its link definition, commit
git commit -m "Release 0.2.0" -- CHANGELOG.md
# 3. tag and push - this is what triggers everything
git tag v0.2.0
git push origin main --follow-tags
```

The `Release` workflow then, on the tag:

1. checks out with full history so MinVer sees the tag,
2. builds (NativeAOT-publishing the bootstrap for win-x64, win-x86 and win-arm64) and runs **all** tests,
3. packs `WpfAgentInspector.<version>.nupkg` with the agent for net462, net8.0-windows and net11.0-windows and the
   bootstraps, then fails unless every payload file is inside the package,
4. **smoke-tests the real artifact** - installs the packed tool and runs `wpf-agent-inspector --version` and
   `wpf-agent-inspector doctor`,
5. exchanges the GitHub OIDC token for a short-lived NuGet key and pushes to NuGet.org,
6. creates the GitHub Release with generated notes and the `.nupkg` attached.

## Publishing credentials: none

Publishing uses **NuGet trusted publishing** - there is no API key in the repo or in Actions secrets.

| Policy field | Value |
|---|---|
| Package owner | `AlgoDeveloper` |
| Repository owner | `amusleh-spotware-com` |
| Repository | `wpf-agent-inspector` |
| Workflow | `release.yml` |
| Environment | `production` |

Renaming the workflow file, the repository or the environment breaks publishing until the policy is
updated on nuget.org. A newly created policy can start in a **7-day probation window**; publish inside it.

## How users update

```bash
dotnet tool update -g WpfAgentInspector
```

The server checks GitHub's latest release at most once a day and appends an `UPDATE` line to a tool
answer when a newer version exists. A running server holds its files open, so restart the agent after
updating.

## Rolling back

Packages on nuget.org cannot be deleted, only **unlisted**. Unlist a bad release, fix forward and tag a
new patch version. Never re-tag an existing version.
