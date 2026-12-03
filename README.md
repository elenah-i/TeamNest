# TeamNest – Multi-tenant project management (ASP.NET Core MVC)

- **Deliverable 3 (25%)**: layouts, Identity customization, Dapper repositories, AJAX,
  organizations, projects and team pages, deployed to local IIS.
- **Deliverable 4 (50%)**: task board with drag and drop, generic repository, view components,
  session, SignalR notifications, in-memory cache, Azure deployment.

## Where each Deliverable 4 requirement is

| Requirement | Where to look |
| --- | --- |
| Generic repository | `Repositories/Generic/IRepository.cs` and `Repository.cs` (builds Dapper SQL with reflection, adds the tenant filter and soft delete automatically). `ProjectRepository`, `TaskRepository`, `NotificationRepository` and `OrganizationRepository` inherit from it. Open generic DI registration in `Program.cs`; `TasksController` uses `IRepository<Project>` directly. |
| View components | `ViewComponents/`: `WorkspaceSummary` (cached), `NotificationBell` (also returned by `NotificationsController.Bell`), `RecentProjects` (session), `MyTasks` (takes a `count` parameter). Views in `Views/Shared/Components/`. |
| Sessions | `Services/RecentProjectsService.cs` (sidebar "Recently opened"), `TasksController.MineOnly` ("Only my tasks" per board), `Helpers/SessionExtensions.cs`. Session is cleared on login and logout. |
| SignalR | `Hubs/NotificationHub.cs`, `Services/NotificationService.cs` (uses `IHubContext`), `wwwroot/js/notifications.js`, `wwwroot/js/board.js`. Personal notifications use `Clients.User`; live boards use one group per project. |
| In-memory cache | `Services/WorkspaceCache.cs` (`IMemoryCache`, cache-aside, removed when data changes). |
| Azure | `DEPLOY-AZURE.md` (App Service + Azure SQL, connection string as an App Service setting). |

## Updating from Deliverable 3

After copying the new files over the project, create the new tables:
```
Add-Migration AddTasksAndNotifications
Update-Database
```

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
| `Hubs` | SignalR hub for notifications and live boards |
| `Services` | Current user, in-memory cache, recent projects (session), notifications |
| `TagHelpers` | `<project-status>` custom tag helper |
| `ViewComponents` | Workspace card, notification bell, recent projects, my tasks |
| `Views/Shared` | `_Layout` (base) + `_PublicLayout`, `_AuthLayout`, `_AppLayout` (nested) |
| `wwwroot/js` | `site.js` (AJAX helpers, toasts), `projects.js`, `register.js`, `notifications.js` (SignalR), `board.js` (drag and drop) |

## Connection string

`appsettings.json` uses SQL Server Express. To use a different SQL Server,
change `DefaultConnection`, for example:
`Server=.;Database=TeamNestDb;Trusted_Connection=True;TrustServerCertificate=True`
