# Hangfire.JobManagement (.NET 10)

[![NuGet](https://img.shields.io/nuget/v/MyNugetPackage.svg)](https://github.com/mrjamiebowman/Hangfire.JobManagement/)
[![Build status](https://ci.appveyor.com/api/projects/status/u2xrias2vk727beg/branch/master?svg=true)](https://ci.appveyor.com/project/mrjamiebowman/hangfire-jobmanagement/branch/main)
[![Build Status](https://github.com/mrjamiebowman/Hangfire.JobManagement/actions/workflows/dotnet.yml/badge.svg)](https://github.com/mrjamiebowman/Hangfire.JobManagement/actions)
[![Official Site](https://img.shields.io/badge/site-hangfire.io-blue.svg)](http://hangfire.io)
[![License MIT](https://img.shields.io/badge/license-MIT-green.svg)](http://opensource.org/licenses/MIT)

A robust extension to .NET Hangfire that adds a Job Management Dashboard. 

![Hangfire Job Management Dashboard](.docs/mrjamiebowman-hangfire-dashboard.png)

#### Requirements
* .NET 10

## Instructions
Install a package from NuGet. 
```powershell
Install-Package mrjamiebowman.Hangfire.JobManagement
```

## Hangfire Server
This code is to configure the Hangfire Server (Dashboard) and the Job Management Dashboard. You can add this to your Program.cs file.

```csharp
// job management
builder.ConfigureJobManagement();

// hangfire
services.AddHangfire(h => h.UseSqlServerStorage(Configuration.GetConnectionString("HangfireConnection"))

    // job management
    .UseJobManagement(jobManagementConfig, b => {
        // assemblies
        b.ConfigureAssemblies(new Assembly[] {
            typeof(Program).Assembly
        });

        // database
        b.ConfigureDatabase();

        // features
        b.ConfigureFeatures(f => {
            f.Notifications = true;
            f.Settings = true;
        });
    })
```

## Read-Only Dashboard
Job Management follows Hangfire's read-only mode. When `DashboardOptions.IsReadOnlyFunc` returns `true` for a request, the Job Management and Settings pages hide every control that changes something (add, edit, start, stop, save, delete), and the routes behind those controls refuse the request with `403 Forbidden`. Jobs and settings can still be viewed.

```csharp
using Hangfire.Dashboard; // GetHttpContext()

app.UseHangfireDashboard("/hangfire", new DashboardOptions {
    IsReadOnlyFunc = ctx => !ctx.GetHttpContext().User.IsInRole("HangfireAdmin")
});
```

Routes that change state accept `POST` only.

## Controller Job Management
A controller can be used to rapidly set up (Add or Update) or remove jobs. This is useful for deploying to multiple environments.   

```csharp
app.MapGet("/setup/jobs", () =>
{
    var recurringJobOptions = new RecurringJobOptions();

    // jobs
    RecurringJob.AddOrUpdate<IJobLogCleanUp>("LogCleanup", job => job.ExecuteAsync(null, null, CancellationToken.None), Cron.Daily);
    RecurringJob.AddOrUpdate<IJobReports>("Reports", job => job.ExecuteAsync(null, null, CancellationToken.None), Cron.Daily);

    return "OK";
})
    .WithName("JobSetup")
    //.RequireAuthorization()
    .WithOpenApi();

app.MapGet("/setup/remove", () =>
{
    // remove if exists...
    RecurringJob.RemoveIfExists("LogCleanup");
    RecurringJob.RemoveIfExists("Reports");

    return "OK";
})
    .WithName("JobRemoval")
    //.RequireAuthorization()
    .WithOpenApi();

app.MapGet("/up", () => {
    return "UP";
})
    .WithName("up")
    .WithOpenApi();
```

## EntityFramework Core

```bash
# install tool
dotnet tool install --global dotnet-ef

# migrations
dotnet ef migrations add -v -p ./src/Hangfire.JobManagement/Hangfire.JobManagement.csproj -c JobManagementDbContext -s ../../src/MrJB.Hangfire/ -o ./src/Hangfire.JobManagement/Data/Migrations initial
```

## Credits
This project was inspired by other Hangfire projects and forked from Brayan Mota's RecurringJobAdmin.

 * Braulio Alvarez - original developer of Hangfire.RecurringJobAdmin
 * Brayan Mota (bamotav) - forked his project.

## License
This project is under MIT license. You can obtain the license copy [here](https://github.com/mrjamiebowman/mrjamiebowman.Hangfire.RecurringJobAdmin/blob/master/LICENSE).


## BUG FIXES

### 11/13/2026
* Improved the Dashboard and fixed bugs.

### 5/16/2026
* [Assembly exclusion list.](https://github.com/mrjamiebowman/Hangfire.JobManagement/commit/d990edfbab9aab66ce7a9536de2ef2f3d075065a)   
* [Default to loading all assemblies](https://github.com/mrjamiebowman/Hangfire.JobManagement/commit/c83251bfa4f276921fbbf74fd86fb9328e20a9bb)
