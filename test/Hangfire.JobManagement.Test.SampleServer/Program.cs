using Hangfire;
using Hangfire.Console;
using Hangfire.Dashboard;
using Hangfire.JobManagement;
using Hangfire.JobManagement.Test.Jobs.Configuration;
using Hangfire.JobManagement.Test.SampleServer;
using Serilog;
using System.Security.Claims;
using Serilog.Sinks.SystemConsole.Themes;

var builder = WebApplication.CreateBuilder(args);

// service defaults
builder.AddServiceDefaults();

/************************************************/
/*                  logging                     */
/************************************************/

// serilog
var loggerConfiguration = new LoggerConfiguration()
        .MinimumLevel.Debug()
        .WriteTo.Console()
        .ReadFrom.Configuration(builder.Configuration)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Service Name", "Job Manager")
        .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level}] {SourceContext}{NewLine}{Message:lj}{NewLine}{Exception}{NewLine}", theme: AnsiConsoleTheme.Code);

Log.Logger = loggerConfiguration.CreateLogger();

// starting identity server
Log.Information("Starting Job Manager (Hangfire)...");

// serilog
builder.Logging
    .ClearProviders()
    .AddSerilog(Log.Logger);

/************************************************/
/*                  app                         */
/************************************************/

builder.Services.AddControllers();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

/************************************************/
/*                  hangfire                    */
/************************************************/

// hangfire configuration
var hangfireConfiguration = new HangfireConfiguration();
builder.Configuration.GetSection(HangfireConfiguration.Position).Bind(hangfireConfiguration);
builder.Services.AddSingleton<HangfireConfiguration>(hangfireConfiguration);

// job management
builder.ConfigureJobManagement();

GlobalJobFilters.Filters.Add(new AutomaticRetryAttribute {
    Attempts = 0
});

builder.Services.AddHangfire(config =>
{
    config
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseColouredConsoleLogProvider()
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSqlServerStorage(hangfireConfiguration.ConnectionString)

        // Job Management
        .UseJobManagement(builder, o => {
            o.Assemblies.Add(typeof(Program).Assembly);
        })

        // Console - https://github.com/pieceofsummer/Hangfire.Console
        .UseConsole()
    ;
});

// Add the processing server as IHostedService
builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = 3;
    options.Queues = new[] { "default", "alt-queue" };
});

// jobs
builder.ConfigureJobs();

/************************************************/
/*                  build                       */
/************************************************/

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
//app.UseAuthorization();
app.MapControllers();
app.UseRouting();

app.UseEndpoints(endpoints =>
{
    endpoints.MapControllers();
});

// dashboard options
DashboardOptions dashboardOptions = new DashboardOptions();

// fake auth (local testing only): signs every request in as a fake user with the role from FakeAuth:Role,
// so the read-only dashboard can be tried without a real login. Only users in the "HangfireAdmin" role
// can change jobs or settings. Off unless FakeAuth:Enabled is true, and never outside Development.
// The role is read on every request, so edit appsettings.Development.json and refresh to switch it.
var fakeAuthEnabled = app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("FakeAuth:Enabled");

if (fakeAuthEnabled)
{
    Log.Warning("FakeAuth is enabled: every dashboard request is signed in as a fake user. Local testing only.");

    app.Use(async (context, next) =>
    {
        var role = app.Configuration["FakeAuth:Role"];
        if (!string.IsNullOrEmpty(role))
        {
            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "local-dev"), new Claim(ClaimTypes.Role, role)],
                authenticationType: "FakeAuth"); // a non-null type makes IsAuthenticated true
            context.User = new ClaimsPrincipal(identity);
        }

        await next();
    });

    dashboardOptions.IsReadOnlyFunc = ctx => !ctx.GetHttpContext().User.IsInRole("HangfireAdmin");
}

// hangfire
app.UseHangfireDashboard(hangfireConfiguration.DashboardUrl, dashboardOptions);

app.MapDefaultEndpoints();

try
{
    await app.RunAsync();
} catch (Exception ex)
{
    Log.Logger.Fatal(ex, "FATAL ERROR: {error}", ex.Message);
}
finally
{
    await Log.CloseAndFlushAsync();
}

