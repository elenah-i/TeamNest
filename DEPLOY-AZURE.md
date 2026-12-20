# Deploying TeamNest to Azure

This puts TeamNest online at an address like `https://teamnest-yourname.azurewebsites.net`, using:

- **Azure SQL Database** for the data (instead of SQL Server Express)
- **Azure App Service** to run the website (instead of IIS on your laptop)

Both can be free for a student project. Do the parts in order.

> **About .NET 8 on Azure.** Microsoft ended support for .NET 8 on November 10, 2026, and App Service asks
> apps to move to .NET 10. To avoid depending on which runtimes Azure offers, Part 6 publishes the app
> **self-contained**: the .NET runtime is copied into the upload together with your app, so it runs no matter
> what Azure has installed. Upgrading the project to .NET 10 later is still a good idea.

---

## Part 1: Get an Azure account

1. Go to **azure.microsoft.com/free/students** and sign up with your university email.
   Azure for Students gives you free credit and doesn't need a credit card.
2. When it's done, open **portal.azure.com**. Everything below happens in this portal.

## Part 2: Create the database

1. In the search bar at the top, type **SQL databases** and open it. Click **+ Create**.
2. **Basics** tab:
   - **Resource group**: click *Create new*, name it `teamnest-rg`. (A resource group is a folder for everything this project uses.)
   - **Database name**: `TeamNestDb`
   - **Server**: click *Create new*:
     - **Server name**: something unique, like `teamnest-yourname` (lowercase, no spaces)
     - **Location**: pick a region near you
     - **Authentication method**: *Use SQL authentication*
     - **Server admin login** and **Password**: choose them and **write them down**
     - Click **OK**
   - **Workload environment**: *Development*
   - If you see a banner offering a **free Azure SQL Database**, click **Apply offer**.
3. **Networking** tab:
   - **Connectivity method**: *Public endpoint*
   - **Allow Azure services and resources to access this server**: **Yes** (lets your website reach the database)
   - **Add current client IP address**: **Yes** (lets *your laptop* reach it, for Part 3)
4. Click **Review + create**, then **Create**. It takes a few minutes.
5. When it finishes, click **Go to resource**. In the left menu choose **Settings → Connection strings**.
   Copy the **ADO.NET (SQL authentication)** string into Notepad and replace `{your_password}` with your real password.
   This is your **Azure connection string**.

## Part 3: Create the tables in Azure

You already have migrations from every deliverable (including `AddAdminPortal`), so EF Core can build the same tables in Azure.

1. Open TeamNest in Visual Studio, then **Tools → NuGet Package Manager → Package Manager Console**.
2. Run this, pasting your Azure connection string between the quotes:

   ```
   Update-Database -Connection "PASTE-YOUR-AZURE-CONNECTION-STRING-HERE"
   ```

3. It ends with **Done.** Your local SQL Express database is not touched.

If it says your IP address isn't allowed, go back to the SQL server in the portal, open
**Security → Networking**, click **Add your client IPv4 address**, and **Save**.

## Part 4: Create the website (App Service)

1. In the portal search bar, type **App Services**, open it, click **+ Create → Web App**.
2. **Basics** tab:
   - **Resource group**: `teamnest-rg`
   - **Name**: e.g. `teamnest-yourname` (this becomes your web address)
   - **Publish**: *Code*
   - **Runtime stack**: the newest **.NET** offered (e.g. .NET 10). Our self-contained upload doesn't depend on it.
   - **Operating System**: *Windows*
   - **Region**: the same one as your database
   - **Pricing plan**: choose **Free F1**
3. Click **Review + create**, then **Create**, then **Go to resource**.

## Part 5: Settings for TeamNest

**Connection string** (overrides the one in `appsettings.json`, so your password never goes to GitHub):

1. In your Web App, open **Settings → Environment variables**, then the **Connection strings** tab.
2. Click **+ Add**:
   - **Name**: `DefaultConnection` (exactly this)
   - **Value**: your Azure connection string
   - **Type**: `SQLAzure`
3. Click **Apply**, then **Apply** again at the bottom, and **Confirm**.

**Platform admin account** (for the Admin portal). Add these on the **App settings** tab, before the site runs for the first time,
so the admin password on Azure isn't the one in GitHub:

| Name | Value |
| --- | --- |
| `SeedAdmin__Email` | the admin email you want, e.g. `admin@teamnest.local` |
| `SeedAdmin__Password` | a new password, at least 8 characters with a number |

The double underscore `__` means "inside the SeedAdmin section". The account is created once, at the first start.

**Web sockets** (for SignalR live updates):

1. Open **Settings → Configuration**, then **General settings**.
2. Set **Web sockets** to **On**.
3. Check that **Platform** says **32 Bit** (the free plan only runs 32-bit; Part 6 matches this).
4. Click **Save** and **Continue**.

## Part 6: Publish and upload

1. Open Command Prompt in your project folder (the one with `TeamNest.csproj`) and run:

   ```
   dotnet publish -c Release -r win-x86 --self-contained true -o C:\Publish\TeamNest-azure
   ```

   `win-x86` = 32-bit Windows, to match the free plan. `--self-contained` = include the .NET runtime.

2. Open `C:\Publish\TeamNest-azure` in File Explorer, press **Ctrl+A** to select everything *inside* it,
   right-click → **Send to → Compressed (zipped) folder**, and name it `deploy.zip`.
   (Zip the files, not the folder itself.)
3. In your browser, open `https://YOUR-APP-NAME.scm.azurewebsites.net/ZipDeployUI`
   (the same name as your Web App, with **.scm** added). Sign in if asked.
4. Drag `deploy.zip` onto the file list in the middle of that page. Wait until it finishes unzipping.

## Part 7: Open it

1. Go to `https://YOUR-APP-NAME.azurewebsites.net`.
2. Sign up, create a project and some tasks.
3. To test SignalR, sign up a second user in another browser (or a private window) with your invite code,
   assign them a task, and watch the notification arrive.
4. Log out and log in with the `SeedAdmin__Email` account: you land in the Admin portal at `/Admin`.

---

## If something goes wrong

**See the real error:** in your Web App, open **Monitoring → App Service logs**, turn **Application logging (Filesystem)** on,
**Save**, then open **Monitoring → Log stream** and load the page again.

| What you see | Likely cause | Fix |
|---|---|---|
| HTTP Error 500.30 | The app crashed at startup, usually a bad connection string | Check the `DefaultConnection` value and password in Part 5 |
| HTTP Error 500.32 | 64-bit / 32-bit mismatch | Platform must be **32 Bit** and the publish must use `-r win-x86` |
| "Cannot open server" or "Login failed" in the log | Database firewall or password | Part 2 step 3 (Allow Azure services = Yes) and the password in the string |
| Notifications only arrive after refreshing | Web sockets are off | Part 5, Web sockets = On (SignalR still works without them, just slower) |
| Old version still showing | Upload didn't replace files | Repeat Part 6 and wait for the unzip to finish |
| "RequestDisallowedByAzure" when creating something | Student subscriptions only allow certain regions | Pick another region (the error lists the allowed ones) and use it for both the database and the web app |
| Admin login fails on Azure | The admin account was created before you added the settings | It's made only once; in Azure SQL, delete that user from `AspNetUsers` and restart the app, or use the password from `appsettings.json` |

## Updating the site later

Run the publish command again, zip the folder contents again, and drag the new `deploy.zip` onto the ZipDeployUI page.
If you added tables, run `Update-Database -Connection "..."` first.

## When the semester is over

Delete the **teamnest-rg** resource group in the portal. That removes the website and the database in one go,
so nothing keeps using your credit.
