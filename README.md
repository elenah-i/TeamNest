# TeamNest

**Multi-tenant project management for small teams, built with ASP.NET Core MVC.**

Companies create a private workspace, invite their team with a code, and manage projects on a live drag-and-drop task board. Every company's data is isolated from every other company's, and a separate Admin portal lets platform administrators oversee all workspaces.

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-5C2D91)
![SQL Server](https://img.shields.io/badge/SQL%20Server-Dapper%20%2B%20EF%20Core-CC2927)
![SignalR](https://img.shields.io/badge/Real--time-SignalR-0078D4)
![Azure](https://img.shields.io/badge/Deployed%20on-Azure%20App%20Service-0089D6)
![Tests](https://img.shields.io/badge/tests-xUnit-5E1F87)

<!-- Replace with your own Azure address -->
**Live demo:** `https://<your-app-name>.azurewebsites.net`

![Task board](docs/screenshots/board.png)

---

## Contents

- [Features](#features)
- [Roles and permissions](#roles-and-permissions)
- [Tech stack](#tech-stack)
- [Architecture](#architecture)
- [Project structure](#project-structure)
- [Getting started](#getting-started)
- [Running the tests](#running-the-tests)
- [Deployment](#deployment)
- [Security](#security)
- [Screenshots](#screenshots)
- [Project milestones](#project-milestones)

---

## Features

**Workspaces and teams**
- Sign up and create an organization (you become its **Owner**), or join one with an invite code
- Each organization's projects, tasks and people are completely isolated (multi-tenancy)
- The Owner manages the team: make someone an Admin, grant invite access, or remove them
- Regenerate the invite code at any time; the old code stops working immediately

**Projects and tasks**
- Projects with status, start and due dates, and a progress bar
- Kanban board with four columns (To do, In progress, Review, Done) and drag and drop
- Tasks with assignee, priority, due date and description, edited in a modal
- "Only my tasks" filter and a "Recently opened" list, kept for the browser session
- Live search and filtering without page reloads (AJAX)

**Real-time collaboration**
- Assigning a task notifies that person instantly with a toast and the notification bell (SignalR)
- When anyone moves a card, everyone viewing that board sees it move without refreshing

**Admin portal** (`/Admin`, platform admins only)
- Platform overview: organizations, users, projects, tasks
- Search organizations, view their members, and **suspend** or reactivate a workspace
- Search users and **lock** or unlock accounts

---

## Roles and permissions

| Action | Member | Admin | Owner | Platform admin |
| --- | :---: | :---: | :---: | :---: |
| View projects and boards | ✓ | ✓ | ✓ | |
| Move tasks assigned to them | ✓ | ✓ | ✓ | |
| Move any task | | ✓ | ✓ | |
| Create, edit, delete projects and tasks | | ✓ | ✓ | |
| See and share the invite code | if granted | if granted | ✓ | |
| Change roles, remove members, new invite code | | | ✓ | |
| Admin portal: suspend workspaces, lock users | | | | ✓ |

These rules use all three kinds of ASP.NET Core authorization:

| Type | Example in TeamNest |
| --- | --- |
| **Role-based** | `[Authorize(Roles = AppRoles.SuperAdmin)]` on the Admin portal; `[Authorize(Roles = AppRoles.Owner)]` on member management |
| **Claim-based** | `HasWorkspace` policy requires the `OrganizationId` claim; `CanInviteMembers` checks a permission claim stored in `AspNetUserClaims` |
| **Policy-based** | Named policies in `Program.cs`, plus a custom `TaskMoveRequirement` handler that checks the specific task being moved |

---

## Tech stack

| Layer | Technology |
| --- | --- |
| Framework | ASP.NET Core MVC (.NET 8), C# |
| Views | Razor, Bootstrap 5, view components, partial views, a custom tag helper |
| Data access | **Dapper** with a generic `IRepository<T>` / `Repository<T>` |
| Schema and identity | Entity Framework Core (migrations) + ASP.NET Core Identity |
| Database | SQL Server (Express locally, Azure SQL Database in the cloud) |
| Real-time | SignalR |
| Front end | JavaScript (Fetch API), SortableJS, jQuery Validation |
| State and performance | `IMemoryCache`, Session |
| Testing | xUnit |
| Hosting | IIS (local) and Azure App Service |

---

## Architecture

```mermaid
flowchart TD
    B[Browser<br/>Razor pages, JavaScript, SignalR client] --> M[Middleware<br/>timing, security headers, auth, suspended check, session]
    M --> C[Controllers]
    C --> V[Views and view components]
    C --> S[Services<br/>current user, cache, notifications]
    S --> R["Repository&lt;T&gt; + specific repositories (Dapper)"]
    R --> D[(SQL Server)]
    S --> H[SignalR hub]
    H -. live updates .-> B
```

Key design decisions:

- **Multi-tenancy:** one shared database with an `OrganizationId` column on every company-owned table. The tenant always comes from the login cookie, never from the browser, and the generic repository adds the filter to every query automatically.
- **Generic repository:** `Repository<T>` builds its SQL with reflection, once per entity type. Entities marked `ITenantEntity` get the tenant filter, and entities marked `ISoftDelete` are hidden instead of deleted.
- **EF Core + Dapper:** EF Core handles Identity and creates the schema through migrations; Dapper runs the app's queries with explicit, parameterized SQL.
- **Custom middleware:** request timing (adds an `X-Response-Time` header), security headers, and blocking members of suspended workspaces.
- **Caching:** cache-aside with `IMemoryCache` for data read on almost every page, removed whenever it changes.

---

## Project structure

```
TeamNest/
├── Areas/Admin/            Admin portal: controllers, views, its own layout
├── Authorization/          Custom policy requirement and handler
├── Controllers/            Account, Dashboard, Projects, Tasks, Team, Notifications
├── Data/                   EF Core context, Dapper connection factory, seeding
├── Hubs/                   SignalR hub
├── Identity/               Custom claims factory (adds OrganizationId to the cookie)
├── Middleware/             Request timing, security headers, suspended workspace
├── Migrations/             EF Core migrations
├── Models/
│   ├── Entities/           Database tables (Organization, Project, TaskItem, ...)
│   ├── ViewModels/         Form and page models with validation
│   └── Dtos/               Query results
├── Repositories/
│   └── Generic/            IRepository<T>, Repository<T>
├── Services/               Current user, workspace cache, notifications, session helpers
├── TagHelpers/             <project-status> badge
├── ViewComponents/         Workspace card, notification bell, recent projects, my tasks
├── Views/                  Razor views and layouts
└── wwwroot/                CSS and JavaScript

TeamNest.Tests/             xUnit tests
DEPLOY-AZURE.md             Step-by-step Azure deployment guide
```

---

## Getting started

### Prerequisites

- [Visual Studio 2022](https://visualstudio.microsoft.com/) with the **ASP.NET and web development** workload
- .NET 8 SDK
- SQL Server Express (or any SQL Server)

### Setup

1. **Clone the repository**
   ```bash
   git clone https://github.com/elenah-i/TeamNest.git
   ```
2. **Open `TeamNest.sln`** in Visual Studio. NuGet packages restore automatically.
3. **Check the connection string** in `TeamNest/appsettings.json`. It points to `.\SQLEXPRESS` by default.
4. **Create the database.** In **Tools → NuGet Package Manager → Package Manager Console**, run:
   ```powershell
   Update-Database
   ```
5. **Run** with **F5**.

### First login

- Click **Sign up free** and create an organization. You'll be its Owner.
- To test the Member role, sign up in a private window with **Join with a code**, using the code shown on your dashboard.
- **Platform admin:** created at startup from the `SeedAdmin` section of `appsettings.json` (default `admin@teamnest.local` / `Admin@12345`). Change this password before using the app anywhere public.

---

## Running the tests

Open **Test → Test Explorer** and click **Run All Tests**, or run:

```bash
dotnet test
```

| Test class | What it checks |
| --- | --- |
| `ProjectRepositoryTests` | Create, read, update and (soft) delete through the repository, plus that one organization can't read or change another's projects |
| `GeneratedSqlTests` | The SQL built by `Repository<T>` always includes the tenant filter and soft delete |
| `TaskMoveAuthorizationHandlerTests` | The custom policy: who may move which task |
| `InviteCodeGeneratorTests` | Invite code format and normalization |

The repository tests create a separate database, `TeamNestTestDb`, on every run, so your real data is never touched. To use another server, set the environment variable `TEAMNEST_TEST_CONNECTION` to a connection string whose database name contains "Test".

---

## Deployment

**Azure App Service + Azure SQL Database:** follow [DEPLOY-AZURE.md](DEPLOY-AZURE.md) for the full walkthrough, from creating the database to uploading the app. Secrets such as the connection string and admin password are set as App Service settings, so they never live in the repository.

**Local IIS:** install the .NET 8 Hosting Bundle, then publish:
```bash
dotnet publish TeamNest/TeamNest.csproj -c Release -o C:\Publish\TeamNest
```
Create an IIS site with an application pool set to **No Managed Code**, and give the pool's account read/write access to the database.

---

## Security

- Passwords hashed by ASP.NET Core Identity; account lockout after 5 failed attempts
- Tenant isolation enforced in the data layer, not just the UI
- Server-side permission checks, including for drag-and-drop moves sent from JavaScript
- Anti-forgery tokens on every POST, including AJAX requests
- Parameterized SQL everywhere (no SQL injection)
- Security headers on every response (`X-Frame-Options`, `X-Content-Type-Options`, ...)
- Login cookies re-checked every minute, so locked or removed users are signed out quickly
- Least-privilege database account for the hosted app (read/write only)

---

## Screenshots

| Dashboard | Team management |
| --- | --- |
| ![Dashboard](docs/screenshots/dashboard.png) | ![Team page](docs/screenshots/team.png) |

| Admin portal | Landing page |
| --- | --- |
| ![Admin portal](docs/screenshots/admin-portal.png) | ![Home page](docs/screenshots/home.png) |

---

## Project milestones

Built incrementally over the semester, with one commit per deliverable:

| Milestone | What was added |
| --- | --- |
| Prototype | Static HTML pages: home, login, sign up |
| MVC foundation (25%) | Layouts, Identity customization, Dapper repositories, AJAX, organizations, projects, team |
| Local deployment | SQL Server Express, migrations, hosting on IIS |
| Collaboration (50%) | Task board, generic repository, view components, session, SignalR, in-memory cache |
| Final (100%) | Role, claim and policy authorization, member management, Admin portal, custom middleware, unit tests, Azure deployment |

---

Built by [elenah-i](https://github.com/elenah-i) as a Web Technologies course project.
