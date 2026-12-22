# Dependency version policy

NuGet package updates target the latest **stable** version only; prereleases
(including newer .NET previews/RCs) are excluded — a .NET version jump is a
framework decision, not a dependency bump. The Microsoft .NET servicing train
(`Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore*`,
`Microsoft.Extensions.*`) moves **as one aligned version**; per-package drift
within the train is accidental, not policy. New **major** versions are deferred
out of catch-up sweeps: each gets its own migration planning pass, triggered by
a handoff document, because a major is a code change with a breaking-change
surface, not a version-string edit.

Known vulnerabilities in both NuGet and npm dependency graphs (direct and
transitive) are treated as build-breaking defects rather than advisory noise:

- **Backend (NuGet):** `Directory.Build.props` sets `NuGetAudit=true`,
  `NuGetAuditLevel=low`, `NuGetAuditMode=all`, and promotes `NU1901`–`NU1904`
  to errors on all `.csproj` projects so vulnerable packages cannot silently
  restore or pass tests. Root `nuget.config` enforces `minPublishAgeHours="168"`
  (7 days on .NET 11) on `nuget.org` so fresh package versions cool down before
  adoption. Prefer minimal-surface packages over umbrella packages that pull
  unneeded subsystems (for example, `MimeKit.Core` instead of the
  cryptography-bearing `MimeKit` meta-package).
- **Frontend (npm):** `src/hr-sat.Client/package.json` enforces
  `npm run audit` (`npm audit --audit-level=low`), and `src/hr-sat.Client/.npmrc`
  enforces `min-release-age=7` so fresh releases wait 7 days before `npm`
  resolves them (override with `--min-release-age=0` only for urgent security
  patches). Remove unused dependencies rather than carrying their transitive
  trees, resolve advisories by upgrading direct dependencies first, and restrict
  `overrides` to verified upstream transitive pins that have no direct-upgrade
  path.
- **Automation:** `mise run audit` checks both tiers locally,
  `.github/workflows/ci.yml` runs both audits on every push, pull request, and
  weekly schedule, and `.github/dependabot.yml` opens grouped weekly update PRs
  for NuGet, npm, and GitHub Actions with a 7-day `cooldown` on version updates
  (security updates bypass cooldown).

## Consequences

- Catch-up sweeps edit `Directory.Packages.props` (server) or
  `src/hr-sat.Client/package.json` and `package-lock.json` (client) and
  validate with `mise run audit`, restore, build, the full backend test suite
  (Testcontainers included), the client lint/type-check/test/build checks, and
  a smoke check for any runtime surface the sweep touches that tests do not
  cover.
- `Microsoft.OpenApi` is pinned for transitive resolution
  (`CentralPackageTransitivePinningEnabled`); its pin must stay at or above the
  floor required by `Microsoft.AspNetCore.OpenApi` (for example, `3.11.1` for
  the `11.0.1` servicing train).
