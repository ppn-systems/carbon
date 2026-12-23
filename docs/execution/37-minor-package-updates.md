# 37 — Take the pending minor and patch package updates

> **Type:** chore
> **Scope:** `packages`
> **Depends on:** 32 (merged). Runs in parallel with 33, which edits `desktop/Carbon.Desktop.Networking`, `desktop/Carbon.Desktop.Hud` and localization.
> **Declared paths:**
> - `Directory.Packages.props`
> - `tests/**`

## Context

Dependabot carbon#320 and carbon#321 offer the same minor and patch updates. carbon#320 also moves Nalix to 14.4.4, which prompt 32 passed. carbon#321 adds package references to three projects that do not need them. This prompt takes the version changes alone and replaces both. The owner merges it.

## Findings

- Verified in the two pull requests, old to new:

  | Package | Old | New |
  | :--- | :--- | :--- |
  | `Silk.NET.Input`, `.OpenGL`, `.Windowing`, `.OpenAL`, `.OpenAL.Extensions.Enumeration` | 2.22.0 | 2.23.0 |
  | `StbImageSharp` | 2.30.15 | 2.30.16 |
  | `FluentAssertions` | 8.0.1 | 8.12.1 |
  | `Microsoft.NET.Test.Sdk` | 17.13.0 | 17.14.2 |
  | `xunit.runner.visualstudio` | 3.0.2 | 3.1.5 |
  | `Npgsql` | 10.0.3 | 10.0.4 |
  | `Microsoft.Data.Sqlite` | 10.0.13 | 10.0.16 |
  | `SQLitePCLRaw.bundle_e_sqlite3` | 3.0.3 | 3.0.5 |
  | `Microsoft.Extensions.Caching.Memory` | 10.0.10 | 10.0.16 |
  | `Microsoft.Extensions.Logging.Abstractions`, `.Console` | 10.0.13 | 10.0.16 |

- Verified: neither pull request moves `Silk.NET.Core` and `Silk.NET.Maths`, which stay at 2.22.0 in `Directory.Packages.props`.
- Verified: pull request CI runs no Native AOT publish and opens no window.
- Suspected: `tools/screenshots/capture.sh` takes GLFW from the `Ultz.Native.GLFW` package that Silk.NET brings in. Confirm that it still finds it.

## Tasks

1. Set the versions of the table. Move `Silk.NET.Core` and `Silk.NET.Maths` to 2.23.0 too, so the family stays on one version.
2. Fix what the new versions break, at the cause.
3. Show that the client still draws a frame and that the server still publishes and starts as a Native AOT binary.

## Constraints

- No major version, no other package and no new `PackageReference`, `VersionOverride` or project change. If a restore conflict seems to need one, that is a blocker issue.
- Wrong result to avoid: a green test run taken as proof for Silk.NET or SQLite. Tests replace the window, and only the published binary shows a trimming or native library problem.
- Do not suppress a warning or weaken an assertion to fit a new version.
- Do not close, comment on or push to the Dependabot pull requests.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `Directory.Packages.props` holds the versions of the table, and all `Silk.NET.*` entries except `OpenAL.Soft.Native` read 2.23.0.
- [ ] `dotnet list Carbon.slnx package --vulnerable --include-transitive` is run and its result is in the PR.
- [ ] `tools/screenshots/smoke.sh` passes.
- [ ] The published server starts, opens its listeners and creates a new SQLite database without error.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet publish server/Carbon.Host -c Release -r linux-x64
tools/screenshots/smoke.sh
tools/ci/verify.sh --merge-master
```

## Out of scope

- The major updates of carbon#316 and carbon#319, and the workflow actions of carbon#318.
