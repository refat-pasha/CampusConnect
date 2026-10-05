# Contributing

Thanks for considering a contribution. This is a portfolio project, so small, well-explained
changes are far more valuable than large ones.

## Before you start

Open an issue first for anything beyond a typo fix. It avoids work being discarded, and the
discussion usually improves the approach.

## Ground rules

1. **Build must be clean.** `dotnet build` with **0 warnings, 0 errors**. Warnings are treated as
   failures here — there are none to fix.
2. **Tests must pass.** `dotnet test`.
3. **Coverage must not drop.** Run `.\test-coverage.ps1 -Threshold 50`. The floor is 50% and CI
   fails below it.
4. **Do not weaken a contract test to make your change pass.** Several tests exist to fail when an
   invariant breaks (soft delete, shadow foreign keys, role coverage). If one fails, the invariant
   broke — fix the cause, not the assertion.
5. **New behaviour needs a test.** Especially for rules, because a rule engine with no test is just
   a guess.

## Style

Follow the existing code. There is an `.editorconfig`; your IDE should pick it up.

- Match the surrounding naming and comment style. Comments explain **why**, not **what**.
- EF Core queries must be awaited **sequentially**, never with `Task.WhenAll` — one scoped
  `DbContext` per request cannot be used concurrently, and it fails at runtime rather than compile
  time.
- Ordering uses whitelisted lambdas. Never build a runtime expression from a client-supplied column
  name.
- Prefer `ExecuteUpdateAsync` for bulk reads-free updates, matching what is already there.

## Commit and PR

- Branch from `main`: `feature/short-description` or `fix/short-description`.
- Write commit messages in the imperative: *"Add seating plan conflict check"*.
- In the PR description, state **what changed and why**. If it fixes a bug, include what the
  symptom was and how you confirmed the fix.
- Note anything you could not verify. An honest "this part is untested" is far more useful than an
  unqualified "done".

## Adding a migration

```powershell
dotnet ef migrations add <Name> --project CampusConnect.Infrastructure --startup-project CampusConnect.Web
dotnet ef database update --project CampusConnect.Infrastructure --startup-project CampusConnect.Web
```

CI fails on pending model changes, so a migration left uncommitted will be caught.

## Reporting a security issue

Please do **not** open a public issue. See [SECURITY.md](SECURITY.md).

## Code of conduct

Be respectful and assume good faith. This project follows the
[Contributor Covenant](https://www.contributor-covenant.org/version/2/1/code_of_conduct/).