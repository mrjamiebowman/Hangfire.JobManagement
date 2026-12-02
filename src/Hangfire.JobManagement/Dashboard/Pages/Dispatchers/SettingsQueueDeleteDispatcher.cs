using Hangfire.Dashboard;
using Hangfire.JobManagement.Data.Repositories.Interfaces;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Hangfire.JobManagement.Dashboard.Pages.Dispatchers;

internal class SettingsQueueDeleteDispatcher : IDashboardDispatcher
{
    // logging
    private readonly ILogger<SettingsQueueDeleteDispatcher> _logger;

    private readonly IStorageConnection _connection;

    // repos
    private readonly ISettingsRepository _settingsRepository;
    private readonly ISettingsQueueRepository _settingsQueueRepository;

    public SettingsQueueDeleteDispatcher(ILogger<SettingsQueueDeleteDispatcher> logger, ISettingsRepository settingsRepository, ISettingsQueueRepository settingsQueueRepository)
    {
        _logger = logger;
        _connection = JobStorage.Current.GetConnection();
        _settingsRepository = settingsRepository;
        _settingsQueueRepository = settingsQueueRepository;
    }

    public async Task Dispatch(DashboardContext context)
    {
        using var activity = OTel.Application.StartActivity($"{nameof(SettingsQueueDeleteDispatcher)}.{nameof(Dispatch)}");

        // POST only (see WriteGuardDispatcher), so the value comes from the form body
        var id = (await context.Request.GetFormValuesAsync("id").ConfigureAwait(false)).FirstOrDefault();
        var idInt = Convert.ToInt32(id);

        // delete
        await _settingsQueueRepository.DeleteAsync(idInt);

        //await context.Response.WriteAsync(JsonConvert.SerializeObject(periodicJob));
        await context.Response.WriteAsync("OK");
    }
}
