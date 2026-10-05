# Security checklist

A review of the controls this project relies on, what enforces each one, and what is explicitly
**not** covered. Written during Phase 16. Each row names the code or test that proves it, because
a control nobody can verify is a comment rather than a safeguard.

## 1. Authentication

| Control | Status | Enforced by |
|---|---|---|
| Passwords hashed with a work factor | ✅ | ASP.NET Core Identity defaults |
| Account lockout after repeated failures | ✅ | `PasswordSignInAsync(..., lockoutOnFailure: true)` |
| Locked-out account returns 423, not 401 | ✅ | `Controllers/Api/AuthController.cs` |
| Inactive account cannot obtain a token | ✅ | `Login` checks `user.IsActive` |
| Failed and unknown-account logins are indistinguishable | ✅ | `ApiAuthTests.Login_ForAnUnknownAccount_...` |
| JWT signing key never committed | ✅ | `Jwt__SigningKey`; a missing key fails startup |
| JWT at least 32 characters for HS256 | ✅ | `JwtOptions.MinimumKeyLength` |
| Access token lifetime is short | ✅ | `JwtOptions.AccessTokenMinutes` = 15 |
| Refresh tokens rotate and are revocable | ✅ | `/refresh` revokes the presented token; `/revoke` revokes all |
| JWT validation uses the same options the token is minted from | ✅ | Fixed in Phase 15 — see below |

## 2. Authorization

| Control | Status | Enforced by |
|---|---|---|
| Named policies, no inline role strings in signatures | ✅ | `AppPolicies` + `AuthorizationServiceCollectionExtensions` |
| Role-scoped endpoints admit the right roles | ✅ | `ApiAuthorizationTests` — role × endpoint matrix, all seven roles |
| Ownership resolved from claims, never from request parameters | ✅ | `ICurrentUser`; claim-scoped `DashboardService` builders |
| Out-of-scope records return 404, not 403 | ✅ | Avoids leaking existence one bit per probed id |
| Student cannot read another student's record | ✅ | `ApiAuthorizationTests.Student_ShouldNotBeAbleToReadAnotherStudent` |
| Student cannot list the whole cohort | ✅ | `ApiAuthorizationTests.Student_ShouldNotBeAbleToListEveryStudent` |
| Student cannot create or modify students | ✅ | `AdminOnly` on the write actions |
| Privilege escalation requires SuperAdmin | ✅ | `ManageUsers`; only SuperAdmin assigns roles |
| Audit retention purge restricted to SuperAdmin | ✅ | `SuperAdminOnly` on `AuditController.Purge` |

**Watch out:** a policy that admits the wrong set is a silent failure. It looks correct in review
and returns 403 only to the affected role. Three such bugs shipped in Phase 14. Every new
role-scoped endpoint needs a row in `ApiAuthorizationTests`.

## 3. Injection

| Control | Status | Enforced by |
|---|---|---|
| All EF queries parameterised | ✅ | No raw SQL or string-built `WHERE` anywhere |
| Ordering never built from a client-supplied column name | ✅ | Whitelisted lambdas in every `ApplyOrdering` |
| Search terms parameterised, not interpolated | ✅ | `Contains(term)` on a captured variable |
| Upload path traversal blocked | ✅ | `LocalFileStorage.ResolveSafePath`; 15 cases in `FileUploadSecurityTests` |
| CSV formula injection neutralised | ✅ | Leading apostrophe for `=`, `+`, `-`, `@`; `CsvExporterTests` |

## 4. Uploads

| Control | Status | Enforced by |
|---|---|---|
| Extension allow-list | ✅ | `StorageOptions.AllowedExtensions`; 15 executable types refused in `FileUploadSecurityTests` |
| Content signature (magic number) verified | ✅ | `MaterialUploadPolicy.SignatureMatches` |
| Size cap enforced | ✅ | `StorageOptions.MaxFileSizeInBytes` |
| Stored name randomised; client name never used on disk | ✅ | `{Guid:N}{ext}`; asserted by regex in `FileUploadSecurityTests` |
| Storage root outside `wwwroot` | ✅ | Not reachable by the static file middleware |
| Files served only through an authorized action | ✅ | `MaterialsController.Download`, `StudentAssignmentsController` |
| Response `Content-Type` never taken from client input | ✅ | `StoredFileContentType`; see below |
| `Content-Disposition` filename sanitised | ✅ | `SanitiseDownloadName` |

**Known limitation:** `.txt` has no magic number, so a `.txt` upload is accepted on its extension
alone. This is stated in `MaterialUploadPolicy` rather than hidden. `.txt` is served as
`text/plain`, which browsers do not execute, so it is not currently exploitable — but any format
later added to the allow-list without a signature check must be treated the same way.

## 5. Transport and headers

| Control | Status | Enforced by |
|---|---|---|
| HTTPS redirection | ✅ | `app.UseHttpsRedirection()` |
| HSTS in production | ✅ | `app.UseHsts()` |
| Swagger disabled in production | ✅ | Development-only branch in `Program.cs` |
| Correlation id on every request and response | ✅ | `CorrelationIdMiddleware` |
| Rate limit on credential endpoints | ✅ | 10/min on `/api/auth/login` and `/refresh`; 429 with `Retry-After` |
| Rate limit on general API | ✅ | 120/min on `/api/*` |

**Known limitation:** `RequestContext.IpAddress` trusts `X-Forwarded-For`. That is correct only
while the app is not directly reachable behind an untrusted proxy. A deployment that changes this
needs header allow-listing, or the audit trail records the proxy's IP rather than the client's.

## 6. Error handling

| Control | Status | Enforced by |
|---|---|---|
| No stack traces in responses | ✅ | `GlobalExceptionHandlerMiddleware` maps unknown exceptions to a generic message plus correlation id |
| Expected failures carry a specific status | ✅ | 404 / 409 / 422 / 403 mapped per `ErrorType` |
| Validation failures use the same envelope as everything else | ✅ | `ApiValidation.InvalidModelStateResponseFactory` |
| Unhandled exceptions logged with correlation id | ✅ | `logger.LogError` before the generic response |

## 7. Data protection

| Control | Status | Enforced by |
|---|---|---|
| Soft delete preserves business history | ✅ | `SoftDeleteInterceptor`; `SoftDeleteContractTests` |
| Audit rows cannot hide or record themselves | ✅ | `AuditLog` is not `ISoftDeletable`; contract tests |
| Money is `decimal` end to end | ✅ | `ModelShapeContractTests.MoneyColumns_ShouldUseDecimalPrecision_NotFloat` |
| Deleted rows excluded from normal queries | ✅ | Global query filter in `AppDbContext` |
| Every change is attributable | ✅ | `AuditSaveChangesInterceptor`; `AuditInterceptorTests` |

## 8. Gaps and deferred items

Stated plainly rather than left to be discovered:

- **No CSP, X-Frame-Options or other response security headers.** Bootstrap, jQuery and Chart.js
  are vendored rather than loaded from CDNs, which removes the supply-chain risk, but the headers
  themselves are unset. Phase 17 did not add them either — they belong to the reverse proxy in
  front of the app, and are listed as a production step in `docs/DEPLOYMENT.md`.
- **No account lockout test in the integration suite.** Lockout was verified by hand against a
  running instance, not by an automated test.
- **Rate limiting is per-process.** Behind several instances the effective limit is per instance,
  not global. A distributed store is needed for a multi-instance deployment.
- **Audit retention is not scheduled**, so `AuditLogs` grows unbounded. Phase 17 deliberately did
  not add a background host: inside a container a hosted timer duplicates across replicas and needs
  its own lock. It remains a manual SuperAdmin action on the audit page, and the deployment docs
  name it as a required production step.
- **`Exam.RequiresAttendanceEligibility` is still not applied.** Carried from Phase 8; not a
  security defect, but a rule that exists and does nothing.

## 9. Bugs found by these checks

Two defects that shipped and looked correct, both now fixed and covered by tests:

1. **Stored XSS via a client-declared content type.** `AssignmentSubmission.ContentType` holds the
   value the uploading browser claimed, and the download action echoed it straight into the
   response header. A student could upload a file declaring `text/html` and have it rendered as a
   page in the application's own origin, running with the victim's session. Fixed by
   `StoredFileContentType`, which derives the served type from the extension and forces anything
   not provably inert to `application/octet-stream`.
2. **Every soft delete audited as `HardDeleted`.** EF runs `SavingChanges` interceptors in reverse
   registration order, so the audit interceptor ran before the soft-delete conversion. The rows
   looked entirely plausible, which is what made it silent. `ResolveAction` now classifies on
   entity type rather than on the state EF happens to report.