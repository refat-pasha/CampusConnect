# Security Policy

## Supported versions

This is a portfolio project, not a maintained product. Fixes are applied to `main` only.

| Version | Supported |
|---|---|
| `main` | ✅ |

## Reporting a vulnerability

**Please do not open a public issue.** Use GitHub's private
[security advisory](https://github.com/<owner>/<repo>/security/advisories/new) form instead.

Please include: what you found, how to reproduce it, and the impact you believe it has. A proof of
concept is helpful. Expect a response within a few days; this is a volunteer project, so patience is
appreciated.

## What is already handled

The controls below are implemented and, where practical, covered by tests. See
[docs/SECURITY-CHECKLIST.md](docs/SECURITY-CHECKLIST.md) for the full list with the code that
enforces each one.

- **Passwords** — ASP.NET Core Identity with PBKDF2 hashing; no plaintext anywhere.
- **Uploads** — validated by file signature, not the client-declared `ContentType`; served only
  through authorised actions; random filenames on disk.
- **Authorization** — 7 roles behind 15 named policies. Enforced server-side; ownership resolved
  from claims, never from a URL.
- **Soft delete** — enforced by an EF interceptor, with a contract test that fails the build if it
  regresses.
- **Audit trail** — every state change recorded by a `SaveChanges` interceptor.
- **CSV export** — formula-injection neutralised.
- **Secrets** — connection string, JWT key and demo password are all supplied by environment
  variable; none are committed.
- **Transport** — HTTPS redirection and HSTS enabled outside Development.

## Known gaps

Stated plainly rather than omitted. These are **not** fixed:

- **No CSP or `X-Frame-Options` headers.** Front-end libraries are vendored rather than loaded from
  CDNs, which removes the supply-chain risk, but the headers themselves are expected from a reverse
  proxy in front of the app.
- **Rate limiting is per-process.** A multi-instance deployment needs a distributed store.
- **Account lockout has no automated test.** Verified by hand only.
- **`Exam.RequiresAttendanceEligibility` is not applied.** A rule that exists and does nothing.
- **Audit retention is not scheduled.** `AuditLogs` grows until someone runs the manual purge.

## If you are deploying this

Read [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) first. In particular:

- Never run demo seeding in Production — demo accounts share one password.
- Put a reverse proxy in front of it and set the security headers there.
- Replace the JWT signing key and database password before exposing it to anyone.