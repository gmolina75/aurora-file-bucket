# Security Policy

- All endpoints require TLS 1.3 and rotatable JWT/Refresh tokens (`POST /v1/auth/refresh`) scoped to specific vaults.
- Report security vulnerabilities privately to the repository maintainers before public disclosure.

## Supported versions

| Version | Supported |
| :--- | :--- |
| v0.1.x (current) | Yes |
| legacy `.NET Framework 4.8` server | Maintenance only; prefer `server-dotnet/` for new deployments |

## Dependency policy

The receiver stores its state in SQLite and signs its tokens with the Microsoft IdentityModel
stack. Both are security-relevant, so their versions are pinned and audited on every CI run:

- `Microsoft.Data.Sqlite` 10.0.15 — the first line whose transitive `SQLitePCLRaw` (2.1.13) ships
  SQLite 3.50.2+, which clears **CVE-2025-6965 (GHSA-2m69-gcr7-jv3q)**. Every
  `Microsoft.Data.Sqlite` 8.0.x release still drags the vulnerable `SQLitePCLRaw` 2.1.6.
- `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 and `System.IdentityModel.Tokens.Jwt`
  8.25.0 — kept on the same major version as the target framework.
- `Microsoft.AspNetCore.Mvc.Testing` must match the target framework. An 8.0.x `TestHost` running
  on the .NET 10 runtime fails every JSON response with a 500, because its `PipeWriter` does not
  implement `UnflushedBytes`.

CI runs `dotnet list package --vulnerable --include-transitive` on the server and the client, so a
newly published advisory fails the build before it reaches a release.

## Reporting

Report vulnerabilities privately to the repository maintainers before public disclosure. Do not
open a public issue for a security report.
