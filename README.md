# TeamNest – Multi-tenant project management (ASP.NET Core MVC)

- **Deliverable 3 (25%)**: layouts, Identity customization, Dapper repositories, AJAX,
  organizations, projects and team pages, deployed to local IIS.
- **Deliverable 4 (50%)**: task board with drag and drop, generic repository, view components,
  session, SignalR notifications, in-memory cache, Azure deployment.
- **Final (100%)**: role-, claim- and policy-based authorization, member management, Admin portal,
  custom middleware, unit tests, Azure App Service deployment.

## Where each final requirement is

| Requirement | Where to look |
| --- | --- |
| Role-based authorization | `[Authorize(Roles = AppRoles.SuperAdmin)]` on every Admin portal controller (`Areas/Admin/Controllers/AdminControllerBase.cs`); `[Authorize(Roles = AppRoles.Owner)]` on member management in `TeamController`. Roles: Owner, Admin, Member, SuperAdmin (`Models/AppConstants.cs`). |
| Claim-based authorization | Policy `HasWorkspace` = `RequireClaim(OrganizationId)` on all workspace controllers and the SignalR hub. Policy `CanInviteMembers` = Owner role OR the `teamnest:permission = invite_members` claim, which the Owner grants on the Team page (stored in `AspNetUserClaims`). |
| Policy-based authorization | All policies are registered in `Program.cs`. Custom requirement + handler: `Authorization/TaskMoveAuthorization.cs` (resource-based: Members may move only their own tasks), used in `TasksController.Move`. |
| Cache | `Services/WorkspaceCache.cs` (`IMemoryCache`, cache-aside, invalidated on change); Admin overview totals cached for 1 minute (`Areas/Admin/Controllers/DashboardController.cs`); the suspension middleware reads the organization from the cache. |
| Unit testing | `TeamNest.Tests` (xUnit). `ProjectRepositoryTests`: Create, Read, Update, Delete of one repository against a throwaway test database, plus tenant isolation. Also pure unit tests: generated SQL, the task-move policy handler, invite codes. |
| Deployment (Azure) | `DEPLOY-AZURE.md`: Azure App Service + Azure SQL Database. |
| Admin portal | MVC **Area** `Areas/Admin`: overview, organizations (search, details, suspend/reactivate), users (search, lock/unlock). Own layout `_AdminLayout`. |
| Middleware | `Middleware/`: `RequestTimingMiddleware` (X-Response-Time header + request logging), `SecurityHeadersMiddleware`, `SuspendedWorkspaceMiddleware` (blocks suspended workspaces). Order in `Program.cs`. |

**Platform admin login** (created at startup from `SeedAdmin` in `appsettings.json`):
`admin@teamnest.local` / `Admin@12345`. Change the password in `appsettings.json` before the first run if the repository is public.

## Where each Deliverable 4 requirement is

| Requirement | Where to look |
| --- | --- |
| Generic repository | `Repositories/Generic/IRepository.cs` and `Repository.cs` (builds Dapper SQL with reflection, adds the tenant filter and soft delete automatically). `ProjectRepository`, `TaskRepository`, `NotificationRepository` and `OrganizationRepository` inherit from it. Open generic DI registration in `Program.cs`; `TasksController` uses `IRepository<Project>` directly. |
| View components | `ViewComponents/`: `WorkspaceSummary` (cached), `NotificationBell` (also returned by `NotificationsController.Bell`), `RecentProjects` (session), `MyTasks` (takes a `count` parameter). Views in `Views/Shared/Components/`. |
| Sessions | `Services/RecentProjectsService.cs` (sidebar "Recently opened"), `TasksController.MineOnly` ("Only my tasks" per board), `Helpers/SessionExtensions.cs`. Session is cleared on login and logout. |
| SignalR | `Hubs/NotificationHub.cs`, `Services/NotificationService.cs` (uses `IHubContext`), `wwwroot/js/notifications.js`, `wwwroot/js/board.js`. Personal notifications use `Clients.User`; live boards use one group per project. |
| In-memory cache | `Services/WorkspaceCache.cs` (`IMemoryCache`, cache-aside, removed when data changes). |
| Azure | `DEPLOY-AZURE.md` (App Service + Azure SQL, connection string as an App Service setting). |

## Updating from Deliverable 4

After copying the new files over the project, add the new `IsSuspended` column:
```
Add-Migration AddAdminPortal
Update-Database
```

## Run the unit tests

1. Build the solution, then open **Test → Test Explorer** and click **Run All Tests**.
2. The repository tests create their own database `TeamNestTestDb` on `.\SQLEXPRESS` every run
   (your real `TeamNestDb` is never touched). To use another server, set the environment variable
   `TEAMNEST_TEST_CONNECTION` to a connection string whose database name contains "Test".

## Run it in Visual Studio

1. Open `TeamNest.sln`. NuGet packages restore automatically.
2. Open **Tools → NuGet Package Manager → Package Manager Console** and run:
   ```
   Add-Migration InitialCreate
   Update-Database
   ```
   This creates the `TeamNestDb` database in SQL Server Express (`.\SQLEXPRESS`).
3. Press **F5** and click **Sign up free**.

To test roles: sign up once with "Create a new one" (you become Owner), copy the invite code
from the dashboard, then sign up in a private browser window with "Join with a code" (Member).

## Where things are

| Folder | What it holds |
| --- | --- |
| `Controllers` | Home, Account (login/register), Dashboard, Projects, Team |
| `Data` | EF Core context (Identity + migrations), Dapper connection factory, role seeding |
| `Identity` | Custom claims factory that adds OrganizationId to the login cookie |
| `Models/Entities` | Database tables: ApplicationUser, Organization, Project |
| `Models/ViewModels` | Form and page models with validation rules |
| `Models/Dtos` | Query results filled by Dapper |
| `Repositories` | All SQL, written with Dapper, always filtered by organization |
| `Repositories/Generic` | `IRepository<T>` / `Repository<T>` shared by all repositories |
| `Areas/Admin` | Admin portal: controllers, views, its own layout (SuperAdmin only) |
| `Authorization` | Custom policy requirement and handler for moving tasks |
| `Middleware` | Request timing, security headers, suspended-workspace check |
| `Hubs` | SignalR hub for notifications and live boards |
| `Services` | Current user, in-memory cache, recent projects (session), notifications |
| `TagHelpers` | `<project-status>` custom tag helper |
| `ViewComponents` | Workspace card, notification bell, recent projects, my tasks |
| `Views/Shared` | `_Layout` (base) + `_PublicLayout`, `_AuthLayout`, `_AppLayout` (nested) |
| `wwwroot/js` | `site.js` (AJAX helpers, toasts), `projects.js`, `register.js`, `notifications.js` (SignalR), `board.js` (drag and drop), `team.js` (member management) |
| `TeamNest.Tests` (separate project) | xUnit tests: repository CRUD, generated SQL, policy handler, invite codes |

## Connection string

`appsettings.json` uses SQL Server Express. To use a different SQL Server,
change `DefaultConnection`, for example:
`Server=.;Database=TeamNestDb;Trusted_Connection=True;TrustServerCertificate=True`
