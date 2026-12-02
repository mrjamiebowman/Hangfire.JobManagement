using Hangfire.Annotations;
using Hangfire.Dashboard;
using Hangfire.JobManagement.Core;
using Hangfire.JobManagement.Models;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace Hangfire.JobManagement.Dashboard.Pages.Dispatchers;

internal sealed class JobAgentDispatcher : IDashboardDispatcher
{
    // logging
    private readonly ILogger<JobAgentDispatcher> _logger;

    // hangfire

    public JobAgentDispatcher(ILogger<JobAgentDispatcher> logger)
    {
        _logger = logger;
    }

    public async Task Dispatch([NotNull] DashboardContext context) {
        using var activity = OTel.Application.StartActivity($"{nameof(JobAgentDispatcher)}.{nameof(Dispatch)}");

        var response = new Response() { Status = true };

        // POST only (see WriteGuardDispatcher), so the values come from the form body
        var jobId = (await context.Request.GetFormValuesAsync("Id").ConfigureAwait(false)).FirstOrDefault();
        var action = (await context.Request.GetFormValuesAsync("Action").ConfigureAwait(false)).FirstOrDefault();

        if (!JobAgent.IsValidJobId(jobId)) {
            response.Status = false;
            response.Message = $"The Job Id {jobId} not found";

            await context.Response.WriteAsync(JsonConvert.SerializeObject(response));

            return;
        }

        if ("Stop".Equals(action)) {
            JobAgent.StopBackgroundJob(jobId);
        }

        if ("Start".Equals(action)) {
            JobAgent.StartBackgroundJob(jobId);
        }

        context.Response.StatusCode = (int)HttpStatusCode.OK;

        await context.Response.WriteAsync(JsonConvert.SerializeObject(response));
    }
}
