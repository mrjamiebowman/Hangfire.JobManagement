using Hangfire.Annotations;
using Hangfire.Dashboard;
using Hangfire.JobManagement.Core;
using Hangfire.JobManagement.Models;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Hangfire.JobManagement.Dashboard.Pages.Dispatchers;

internal sealed class GetJobDispatcher : IDashboardDispatcher
{
    // logging
    private readonly ILogger<GetJobDispatcher> _logger;

    public GetJobDispatcher(ILogger<GetJobDispatcher> logger) {
        _logger = logger;
    }

    public async Task Dispatch([NotNull] DashboardContext context) {
        using var activity = OTel.Application.StartActivity($"{nameof(GetJobDispatcher)}.{nameof(Dispatch)}");

        if (!"GET".Equals(context.Request.Method, StringComparison.InvariantCultureIgnoreCase)) {
            context.Response.StatusCode = 405;
            return;
        }

        HashSet<string> runningIds;
        HashSet<string> stoppedIds;

        using (var connection = JobStorage.Current.GetConnection()) {
            runningIds = connection.GetAllItemsFromSet($"{JobAgent.tagRecurringJob}s");
            stoppedIds = connection.GetAllItemsFromSet(JobAgent.tagStopJob);
        }

        // cross reference (this can happen when adding/deleting jobs while they are paused.)
        foreach (var jobId in stoppedIds.Where(runningIds.Contains).ToList()) {
            JobAgent.StartBackgroundJob(jobId);
            stoppedIds.Remove(jobId);
        }

        // running jobs, then the jobs that were stopped
        var periodicJob = JobAgent.LoadJobs(runningIds, "Running", includeMissing: true);
        periodicJob.AddRange(JobAgent.LoadJobs(stoppedIds, "Stopped", includeMissing: false));

        // sort
        periodicJob = periodicJob.OrderBy(x => x.Id).ToList();

        await context.Response.WriteAsync(JsonConvert.SerializeObject(periodicJob));
    }
}
