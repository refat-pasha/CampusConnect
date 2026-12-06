# Role & Permission Matrix

## 1. Roles

| Role | Purpose |
|---|---|
| `SuperAdmin` | Complete system control: users, roles, all modules, settings, audit |
| `Admin` | Institution operations: academic structure, users, scheduling, reports |
| `Registrar` | Academic records authority: registration windows, results, transcripts, policies |
| `DepartmentAdmin` | Scoped to one department: teachers, courses, schedules, results, students |
| `Teacher` | Own sections: attendance, assignments, marks, materials, students |
| `Student` | Own record: registration, timetable, attendance, results, fees, materials |
| `FinanceOfficer` | Fees, payments, scholarships, financial reports |

## 2. Permission matrix

Legend: **C** create · **R** read · **U** update · **D** delete/deactivate · **—** none

| Capability | SuperAdmin | Admin | Registrar | DeptAdmin | Teacher | Student | Finance |
|---|:---:|:---:|:---:|:---:|:---:|:---:|:---:|
| **Users & Roles** | C R U D | C R U D | R | R | — | — | — |
| **Audit logs** | R | R | R | — | — | — | R |
| **System settings** | C R U D | R U | R | — | — | — | — |
| **Departments** | C R U D | C R U D | R | R (own) | R | R | — |
| **Programs** | C R U D | C R U D | C R U | R (own) | — | R | — |
| **Batches** | C R U D | C R U D | C R U | R (own) | — | R | — |
| **Semesters & calendar** | C R U D | C R U D | C R U | R | R | R | — |
| **Classrooms** | C R U D | C R U D | R | R | R | R | — |
| **Courses** | C R U D | C R U D | C R U | C R U (own dept) | R | R | — |
| **Prerequisites** | C R U D | C R U D | C R U | C R U (own dept) | R | R | — |
| **Curriculum** | C R U D | C R U D | C R U | R (own dept) | — | R | — |
| **Students** | C R U D | C R U D | R U | R (own dept) | R (own sections) | R (self) | R |
| **Teachers** | C R U D | C R U D | R | C R U (own dept) | R (self) | R | — |
| **Course offerings** | C R U D | C R U D | C R U | C R U (own dept) | R (own) | R | — |
| **Registration window** | U | U | C R U | R | R | R | — |
| **Course registration** | R | R | C R U D | R (own dept) | R (own sections) | C R U D (self) | — |
| **Class schedules** | C R U D | C R U D | C R U | C R U (own dept) | R (own) | R | — |
| **Attendance** | C R U D | R | C R | R (own dept) | C R U (own sections) | R (self) | — |
| **Assignments** | C R U D | R | C R | C R U (own dept) | C R U D (own) | C R U (self submissions) | — |
| **Grade submissions** | C R U D | R | C R | R (own dept) | C R U (own) | R (after publish) | — |
| **Exams** | C R U D | C R U D | C R U D | C R U (own dept) | R (own) | R | — |
| **Seating plan** | C R U D | C R U D | C R U | R (own dept) | R (own) | R (self) | — |
| **Results** | C R U D | R | C R U | R (own dept) | R (own sections) | R (published only) | — |
| **Result publication** | U | — | U | — | — | — | — |
| **Grade scale** | C R U D | R | C R U D | R | R | R | — |
| **Transcript** | R | R | C R U | R (own dept) | — | R (self) | — |
| **Degree progress** | R | R | R | R (own dept) | — | R (self) | — |
| **Fee structures** | C R U D | C R U D | R | R | — | R | C R U D |
| **Student fees** | C R U D | R | R | R (own dept) | — | R (self) | C R U D |
| **Payments** | C R U D | R | R | — | — | R (self) | C R U D |
| **Scholarships** | C R U D | R | R | R (own dept) | — | R (own) | C R U D |
| **Notices** | C R U D | C R U D | C R U D | C R U (dept) | R | R (targeted) | R |
| **Notifications** | R | R | R | R | R | C R U (self) | R |
| **Study materials** | C R U D | R | R | R (own dept) | C R U D (own) | R (visible) | — |
| **Reports** | R | R | C R U | R (own dept) | R (own) | R (self) | C R U |
| **Report export** | R | R | R | R | R | R (self) | R |
| **Dashboards** | Full | Full | Academic | Dept scoped | Own sections | Own | Financial |

## 3. Authorization policies

Registered in one place (`AuthorizationServiceCollectionExtensions`) and referenced
by name in controllers — no inline role strings in action signatures.

| Policy | Requirement |
|---|---|
| `SuperAdminOnly` | Role `SuperAdmin` |
| `AdminOnly` | Role `SuperAdmin` or `Admin` |
| `RegistrarOnly` | Role `SuperAdmin` or `Registrar` |
| `FinanceOnly` | Role `SuperAdmin` or `FinanceOfficer` |
| `DepartmentAdminOnly` | Role `DepartmentAdmin` |
| `TeacherOnly` | Role `Teacher` |
| `StudentOnly` | Role `Student` |
| `AcademicStaff` | Admin, Registrar, DepartmentAdmin |
| `ManageUsers` | SuperAdmin, Admin |
| `ViewAudit` | SuperAdmin, Admin, Registrar |
| `ManageFees` | SuperAdmin, FinanceOfficer |
| `PublishResults` | SuperAdmin, Registrar |
| `ManageSchedule` | SuperAdmin, Admin, Registrar, DepartmentAdmin |
| `ViewReports` | any staff role |
| `AnyAuthenticatedUser` | **all seven roles** |

### Why `AnyAuthenticatedUser` exists

Some endpoints are scoped *by* role rather than *to* a role. The dashboard is the case: every role
has a legitimate dashboard, and the controller decides which one from the claims. Neither
`ViewReports` nor `StudentOnly` can express that:

- `ViewReports` excludes `Student` → a student gets 403 on their own dashboard.
- `StudentOnly` admits only `SuperAdmin` and `Student` → an administrator gets 403 on any student.

Both of these were bugs before the policy was added, found by calling the API as each role. The
same reasoning applies to `GET /api/students/{id}`, which permits "self or any staff member" —
again a set no single existing policy describes.

**When choosing a policy for a new endpoint:** if the content is scoped by role, use
`AnyAuthenticatedUser` and make the decision in the action from claims. If the content is scoped
*to* a role, use the narrowest policy that admits the intended set.

## 4. Row-level (ownership) rules

Role checks alone are insufficient. Services enforce ownership by taking the acting
identity from `ICurrentUser`, never from a request parameter:

```text
Student    → may load only Student where Id == currentUser.StudentId
Teacher    → may load only CourseOffering where TeacherId == currentUser.TeacherId
DeptAdmin  → scoped to DepartmentId == currentUser.DepartmentId
Finance    → fees/payments/scholarships only
Registrar  → academic records across departments
```

Enforced in two layers: the service loads by claims-derived id, and a
`NotFoundException` (not `Forbid`) is returned for out-of-scope ids so resource
existence is not leaked.

## 5. Role → landing page

| Role | Landing dashboard |
|---|---|
| SuperAdmin / Admin | Admin dashboard |
| Registrar | Registrar dashboard (academic analytics) |
| DepartmentAdmin | Department dashboard |
| Teacher | Teacher dashboard |
| Student | Student dashboard |
| FinanceOfficer | Finance dashboard |

Implemented with a single policy-based `DashboardController` that switches by role,
so there is no user-supplied redirect target to abuse.

**Why the switch lives in the controller, not the service.** `DashboardService` exposes one
method per role (`BuildInstitutionAsync`, `BuildStudentAsync`, …) rather than switching on the
role itself. Role names live in `Infrastructure.Identity.AppRoles`, and the Application layer is
forbidden from referencing Infrastructure (`CleanArchitectureTests` enforces it), so a
role switch inside the service would mean either duplicating the role constants or inlining
string literals. The controller already depends on `AppRoles`, so the switch sits there and the
service stays ignorant of roles.

`SuperAdmin` is tested first, because it satisfies every other policy; otherwise an
administrator who also holds a narrower role would silently be downgraded to it.

Scope is still enforced in the service, from `ICurrentUser` claims — never from a route or
query-string value — so choosing which builder to call cannot widen what a user sees.

## 6. Privilege-escalation guards

- Only `SuperAdmin` can create/modify users or assign roles
- A user cannot grant a role they do not hold themselves
- Seeded demo users are flagged and cannot be edited by non-SuperAdmins
- Role changes invalidate the security stamp, forcing re-authentication
- `Student`/`Teacher` role assignment requires a linked `Student`/`Teacher` record