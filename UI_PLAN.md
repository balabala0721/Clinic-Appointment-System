# UI redesign plan

Branch: `ui-redesign`. Goal: one calm, consistent interface for Patient, Doctor and Admin (Staff was planned, then dropped on 2 Dec – see section 4).

## 1. Audit (state before the redesign)

### Views per role

| Role | Pages (controller/action → view) | Module owner |
|---|---|---|
| Anonymous | `Account/Login` (dev test login), `Acc/Login`, `Acc/Register` | Account (dev login) / Auth module (teammate) |
| Patient | `PatientAcc/Index` (placeholder "Welcome, Patient"), `Appointments/Book`, `Appointments/My`, `DoctorRecommendation/Index`, `DoctorSchedules/Doctor/{id}` (Week view), `Reports/*` | Appointments + AI (you), Auth + Reports (teammates) |
| Doctor | `DoctorAcc/Index` (renders `_Layout.cshtml` as its page – blank), `Appointments/Doctor`, `DoctorSchedules/Mine` (Week view + leave form/list), `Drugs/*`, `Reports/*` | Appointments + Schedules (you), Drugs + Reports (teammate) |
| Staff | `DoctorSchedules/Index` (view-only), `DoctorSchedules/Conflicts` | Schedules (you) |
| Admin | `AdminAcc/Index` (renders `_Layout.cshtml` – blank; `AdminAcc/AdminAcc.cshtml` = "Hello World", unused), `Appointments/Manage`, `DoctorSchedules/Index`, `/Edit`, `/Leaves`, `/Conflicts`, `Drugs/*`, `Reports/*` | mixed |

### Shared layout, partials, assets

- `Views/Shared/_Layout.cshtml` – self-described "placeholder": top navbar, role links, "Switch user" button. No Staff menu, no active-page highlight, no mobile menu (links overflow at 375px), shows the email instead of the user's name.
- `_Alerts` (TempData Success/Error + `#ajax-alert`), `_SupportChat` (floating AI chat, patients only), `_ValidationScriptsPartial`.
- CSS: `wwwroot/css/clinic-modules.css` (small, a few variables, hard-coded colours such as `#fff`, `#f8f9fb`, `#dc3545`).
- JS: `clinic.js` (token, postJson, showAlert, loadSlots), `booking.js`, `my-appointments.js`, `manage-appointments.js`, `recommendation.js`, `support-chat.js`.
- Libraries: Bootstrap **5.1.0** (teammates already use 5.3-only classes such as `text-body-secondary`), jQuery, jquery-validation. **Bootstrap Icons are used by the Drugs pages (`<i class="bi ...">`) but never loaded**, so those icons are invisible.

### JavaScript dependencies that must keep working

| Script | Selectors / attributes it relies on |
|---|---|
| clinic.js | `input[name=__RequestVerificationToken]` (rendered once in the layout), `#ajax-alert`, `.slot-btn` inside a slot container |
| booking.js | `#specialisation`, `#doctor` + `option[data-spec]`, `#date`, `#slots`, `#book-btn`, `#doctor-schedule-link`, `#reason`; event `clinic:appointmentsChanged` |
| my-appointments.js | `.appt-row[data-id][data-doctor]`, `.js-cancel`, `.js-reschedule`, `.reschedule-panel`, `.js-new-date`, `.js-new-slots`, `.js-confirm-reschedule`; event `clinic:appointmentsChanged` |
| manage-appointments.js | `.js-reschedule[data-id]`, `.reschedule-row[data-id][data-doctor]`, `.js-new-date`, `.js-new-slots`, `.js-confirm-reschedule` |
| recommendation.js | `#recommend-form`, `#symptoms`, `#recommend-btn`, `#recommend-result`, `.slot-grid` |
| support-chat.js | `#support-chat[data-user]`, `#sc-toggle`, `#sc-badge`, `#sc-panel`, `#sc-clear`, `#sc-close`, `#sc-log`, `#sc-chips .sc-chip`, `#sc-form`, `#sc-input`, `#sc-send`, `.chat-msg`, `.chat-note`, `.chat-proposal`, `.sc-*`; dispatches `clinic:appointmentsChanged` |

All existing scripts already write user/AI text with `.text()` – keep it that way.

### Inconsistencies and usability problems

1. No real landing page for any role: patients land on Book, doctors on their schedule, staff/admin on Manage. Teammates' `PatientAcc/DoctorAcc/AdminAcc` dashboards are empty.
2. Navigation differs per role only by link list; current page not highlighted; no mobile menu; Staff has no menu at all.
3. Four different date formats (`ddd, d MMM yyyy`, `d MMM`, `d MMM yy`, `dddd, d MMMM yyyy`) and 24-hour times. Money as `RM 40` / `RM @x.ToString("F2")`.
4. Status shown as raw text (`CheckedIn`, `NoShow`) or as ad-hoc badges with different colours per page (`bg-light`, `bg-warning`, …).
5. Browser `confirm()` used for cancel, remove working day, reset demo data and clear chat; Reject leave and Cancel/No-show status changes have no confirmation at all.
6. AJAX feedback goes to a single `#ajax-alert` at the top of the page and scrolls the user away from what they clicked; buttons are not consistently disabled while a request runs.
7. Booking is one long form; slots are an unordered row of 24-hour buttons.
8. My Appointments shows Upcoming and History stacked; the cancellation rule is a small footnote.
9. Admin status change is a `<select>` + Update button – destructive choices (Cancelled, NoShow) look the same as harmless ones.
10. Empty states are plain grey text without a next action.
11. 404 shows the browser/ASP.NET default page; `Program.cs` points production errors at `/Home/Error`, which does not exist.
12. Teammates' pages use their own containers, headings (`h2`), `shadow-sm` cards and `table-bordered` tables – they look like a different app.
13. Mobile: the floating chat button can cover the last button on a page.
14. **Staff role is broken end to end:** `Role` enum has no `Staff` value (DB constraint allows it), there is no Staff user in the demo data, real login (`AccController`) has no Staff redirect, and a teammate's commit changed `Cancel`, `Reschedule`, `Manage`, `UpdateStatus` from `StaffOrAdmin` to `Admin`.

## 2. Decisions (agreed before building)

- **Minimal wiring allowed:** only landing redirects, dashboard actions returning their own view (+ a new `StaffAccController`), a status-code page for 404/500, and the dev login's `Name` claim (full name, like the real login). No business logic, no DB schema change, no migration.
- **Restore Staff access:** add `Staff` to the `Role` enum (stored as a string – no schema change), add one demo Staff user, add the Staff redirect to the real login, and change the four actions back to `Roles.StaffOrAdmin`. *This reverts a teammate's authorization change – confirm with them.*
- **Dashboard data:** dashboards inject existing read-only services, plus small read-only `ClinicDbContext` queries for recent bills and the admin charts. Nothing is written.

## 3. Phased plan (one commit each)

1. **Audit + plan** – this file.
2. **Design system** – `wwwroot/css/theme.css` (all tokens at the top; Bootstrap 5.3 variables mapped onto them; components: buttons, cards, tables, forms, badges, alerts, modal, toasts, empty states, spinner/skeleton). Upgrade Bootstrap 5.1 → 5.3.3, add Bootstrap Icons and Chart.js locally. `Ui` helper for dates (dd/MM/yyyy), times (2:30 PM), money (RM 50.00) and the single status badge. `clinic.js`: toast, confirm modal, button busy state, 12-hour slot chips grouped Morning/Afternoon/Evening, `data-confirm` for plain forms.
3. **Layout + navigation + wiring** – sidebar layout with role menus, active page, user name/role/log out, mobile off-canvas menu, auth pages without sidebar; role dashboards as landing pages; Staff role restored; friendly 403/404/500.
4. **Role screens** – Patient dashboard, step-by-step booking, My Appointments tabs; Doctor dashboard timeline, schedule week, leave; Staff front desk; Admin overview with charts, management tables, leave review queue.
5. **Interaction pass + teammate pages** – loading/toast/inline errors on every AJAX action, confirm modals, empty states, form labels/placeholders, focus styles, ARIA; teammate pages restyled mostly through CSS.
6. **Verify** – `dotnet build`, every page per role at 1280px and 375px, fix, push `ui-redesign`.

## 4. Progress

| Phase | Commit |
|---|---|
| 1 Audit + plan | `aef831c` |
| 2 Design system | `eb7d427` |
| 3 Layout, navigation, wiring | `5a93dce` |
| 4 Role screens | `7495117` |
| 5 Interaction pass + teammate pages + verification fixes | `d7f7e39` |
| 6 Verify + push | done – `ui-redesign` pushed to origin |
| Follow-up: content aligned to the sidebar on wide screens (`--content-max` 1320px) | `ace814a` |
| 7 Merge `origin/main` (20 teammate commits) + remove Staff role | `1eb6291` |
| 8 Teammate files reverted to `main`; dashboards moved to `DashboardController` | next commit |

**Status (2 Dec 2026):** `origin/main` merged into `ui-redesign`; `dotnet build` 0 errors (8 warnings, all in teammates' code). Not yet run against a database or checked in the browser after the merge.

### Merge of `main` (2 Dec 2026)

`main` had 20 teammate commits since this branch split off (`816b0a6`): reworked auth (`AccController` → `AccountController`, dev test login and `*Acc` dashboard controllers deleted, new `Home/Index` landing), string IDs and new migrations, and new modules (Medical visits, Payment, Users Management, Profile, PDF reports). 16 files conflicted.

How they were resolved (revised 2 Dec: teammates' modules left exactly as on `main`):

- **Teammate files untouched:** `AccountController`, `HomeController`, `Views/Account/Login`, `Register`, and all of Drugs, Reports, MedicalVisit, UsersManagement, Profile, Payment, migrations, models and the seeder are byte-for-byte `main`.
- **Dashboards:** moved into this module's own `DashboardController` (`Views/Dashboard/Admin`, `Doctor`, `Patient`). The sidebar "Home/Today/Overview" item and the 403 page link to `Dashboard/Index`.
- **Staff role removed** (decision 2 Dec). `AppointmentsController` matches `main`.
- **Menus** (`Helpers/AppNav.cs`): link to `main`'s Medical records, Profile and Users pages.
- **Layout / CSS:** redesigned `_Layout` kept; `clinic-modules.css` deleted (its invalid-input styles exist in `theme.css`).
- **String IDs:** fixed in this module's views (`Manage`, `DoctorSchedules/Index`, `Edit`, `Week`, `Dashboard/Patient`) and `booking.js`.

**Missing in teammates' modules (to report, not fixed here)**

| Module | Problem |
|---|---|
| Migrations | `createdb` and `InitialCreate` both create the same 17 tables. On a fresh database the second fails ("object already exists"), and `Program.cs` then stops the app. |
| Auth (`AccountController`) | No `Logout` action – the layout's Log out button posts to `/Account/Logout` and gets 404. No `AccessDenied` action – the 403 redirect gets 404 (the view exists). |
| Auth | Login lands on `Home/Index` (`MainMenu`, a placeholder). It should go to `Dashboard/Index` (or `Home/Index` should redirect there). |
| Auth / seeder | Demo users have `PasswordHash = "DEV-ONLY-NO-PASSWORD"`, which is not a valid hash, so the password check throws (500) when they log in. No seeded admin or doctor can sign in. |
| Auth | Build warning CS8602 at `AccountController.cs:144` (`user.FullName` may be null). |
| Reports | `Controllers/ReportsController.cs` deleted and added to `.gitignore` (`c9807d3`). Every `/Reports/*` page is 404 for everyone except its author. |
| Profile | `Index(string? id)` looks up `Users.FindAsync(id)`; the menu link has no id, so it always 404s. With an id, any patient can view any user's record. No edit page. |
| Payment | `PaymentController` is an empty class (not a `Controller`), no views. |
| MedicalVisit | No link to `Create` anywhere in the UI (admin must type the URL). |
| Drugs | No `[Authorize]` on `Index` or `Details`, so signed-out visitors can open the drug list and details. |
| Home | `MainMenu.cshtml` is a placeholder ("Welcome to the Clinic Management System"). |
| Seeder | User IDs mix widths (`USR00001` vs `USR0002`). |

**Open items**

- Write tests for this module (none exist; no test project yet).
- Run the app (blocked by the migration problem above) and recheck every page per role at 1280px and 375px.
- Open (or finish) a PR `ui-redesign` → `main`.

### Verification (phase 6, before the merge)

- `dotnet build`: 0 errors, 0 warnings.
- Every page per role loaded in headless Chrome at 1280px and 375px: no JS errors, no horizontal page scroll, chat button covers no control.
- Driven end to end: patient booking (all 5 steps + confirmation), cancel via modal, Upcoming/Past tabs, reschedule panel, chat clear modal; admin Reject-leave modal (Go back sends nothing; Confirm posts `approve=false`).
- Known limits: bare `/Controller` URLs 404 because the default route is `Account/Login` (unchanged routing; menus link to `/Index`). Native date pickers follow the browser's locale. Demo DB has no drugs, so Drugs Details/Edit/Delete were not opened.

## Phase 7 - whole system (teammates' modules), 3 Dec 2026

Scope: Account (log in, register, log out, access denied), Profile, Medical records, Drugs, Reports, Users. Views restyled; controller changes limited to wiring.

### Verification (scratch DB `ClinicDb_UiCheck`, headless Chrome, 1280px and 375px)

- Patient: registered through the form (empty submit shows every error), logged in, Home, Profile, Medical records, New report -> report opens with toast, Report history, Access denied on admin pages, Log out.
- Admin: Overview, Users (role filter + search), Add user (role guard, doctor section, extra qualification row) -> doctor created, Edit patient -> saved, Drugs (sort + filter), Drug details -> Make unavailable/available through the confirm dialog, Edit drug, Low stock, Add visit record -> Details, Reports (drug inventory), History bulk select.
- Doctor: Today, Medical records, Reports, Profile; Users -> Access denied.
- No JS errors and no horizontal scroll on any page checked.

### Fixed while testing

- Adding a doctor always crashed (no specialisation sent -> foreign key error). Added a Specialisation dropdown and a server check.
- Saving any seeded patient failed: phones stored as "012-345 6789" fail the digits-only rule. Phone fields now drop spaces and dashes before checking (clinic.js).
- Qualifications stored with commas showed as one item: now split on `;` and `,`.
- `/Reports`, `/Profile` etc. returned 404: added a `{controller}/{action=Index}` route.

### Bugs left for the module owners

| Where | Problem |
|---|---|
| Program.cs | Crashes on a brand-new database (`HasTablesAsync` before the DB exists). |
| Seeder | Demo users' `PasswordHash` is "DEV-ONLY-NO-PASSWORD", so seeded admin/doctors cannot log in. |
| DrugsController | Index and Details have no `[Authorize]`. |
| PaymentController | Empty. |
| ReportsController | Consultation, MedicalVisit, Prescription, PatientMedicalHistory, ClinicOverallPerformance return views that do not exist (not linked). |
| Reports | Drug inventory report filters by AddedDate, not stock at a date. |
| Enums | `Nationality` spells "Combodian". |
| AccountController | CS8602 warning. |

### Run check (3 Dec 2026)

- Build: 0 errors, 9 warnings (EF1002 / CS0618 in startup SQL, CS8618 in Doctor.cs; none block running).
- Fixed: app crashed on a brand-new database (`HasTablesAsync` before the DB exists) - now guarded by `ExistsAsync`.
- Fixed: logging in as a seeded account threw an exception (placeholder hash is not base64). Demo accounts now get a real hash of `DevDataSeeder.DemoPassword` (`Clinic123!`, set by the seeder from main) in Development; a malformed hash counts as a wrong password.
- Fixed: startup marked an old-schema database (int IDs) as migrated, then crashed. `Data/SchemaCheck.cs` now compares columns before history is rewritten and stops with a clear message, changing nothing.
- Verified: brand-new database is created and seeded; admin, doctor and patient demo logins work; all 22 menu links return 200; a matching database with lost history still starts.
- Known: the startup reconciliation records *all* known migrations whenever every table exists. Fine with one migration; once a second migration is added it could mark it applied without running it. Worth revisiting by the module owner.
