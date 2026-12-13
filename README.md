# TimeTrack

TimeTrack is an ASP.NET Core 8 MVC application for managing employee timesheets, approvals, users, and projects. It uses Razor views, Entity Framework Core, SQL Server, and ASP.NET Core Identity.

## Requirements

- .NET 8 SDK
- SQL Server LocalDB

## Run the application

### Visual Studio

Open `TimeTrack\TimeTrack.Web.csproj`, select the **TimeTrack.Web** launch profile, then press **F5** or **Ctrl+F5**. The profile runs the app in Development and opens a browser.

### Terminal

From the repository root (`D:\Time Sheets`), run:

```powershell
dotnet restore .\TimeTrack\TimeTrack.Web.csproj
dotnet run --project .\TimeTrack\TimeTrack.Web.csproj
dotnet run --project .\TimeTrack.Web.csproj
```

Browse to [http://localhost:5000](http://localhost:5000) if a browser does not open automatically.

On the first Development startup, the app applies database migrations and seeds demo users and projects. Demo account emails and password details are documented in [`TimeTrack\README.md`](TimeTrack/README.md).

## More information

See [`TimeTrack\README.md`](TimeTrack/README.md) for demo-account details and production deployment guidance.
