using Hangfire.Dashboard;
using Hangfire.JobManagement.Models;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace Hangfire.JobManagement.Dashboard.Pages.Dispatchers;

internal sealed class GetQueuesDispatcher : IDashboardDispatcher
{
    // logging
    private readonly ILogger<GetQueuesDispatcher> _logger;

    public GetQueuesDispatcher(ILogger<GetQueuesDispatcher> logger)
    {
        _logger = logger;
    }

    public async Task Dispatch([NotNull] DashboardContext context)
    {
        using var activity = OTel.Application.StartActivity($"{nameof(GetJobForEdit)}.{nameof(Dispatch)}");

        var response = new Response() { Status = true };

        if (!"GET".Equals(context.Request.Method, StringComparison.InvariantCultureIgnoreCase))
        {
            context.Response.StatusCode = 405;
            return;
        }

        // TODO: return the queues. (monitoringApi.Queues() only returns queues that are being used in
        // current jobs, and is expensive - don't call it here until its result is actually sent.)

        await context.Response.WriteAsync(JsonConvert.SerializeObject(response));
    }
}
