using Hangfire.Annotations;
using Hangfire.Dashboard;
using Hangfire.JobManagement.Core;
using Hangfire.JobManagement.Models;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Hangfire.JobManagement.Dashboard.Pages.Dispatchers;

internal sealed class GetJobForEdit : IDashboardDispatcher
{
    // logging
    private readonly ILogger<GetJobForEdit> _logger;

    public GetJobForEdit(ILogger<GetJobForEdit> logger)
    {
        _logger = logger;
    }

    public async Task Dispatch([NotNull] DashboardContext dashboardContext) 
    {
        using var activity = OTel.Application.StartActivity($"{nameof(GetJobForEdit)}.{nameof(Dispatch)}");

        var response = new Response() { Status = true };

        if (!"GET".Equals(dashboardContext.Request.Method, StringComparison.InvariantCultureIgnoreCase)) {
            dashboardContext.Response.StatusCode = 405;
            return;
        }

        var jobId = dashboardContext.Request.GetQuery("Id");
        RecurringJobDto recurringJob = null;

        // load just this job, not the whole list
        using (var connection = JobStorage.Current.GetConnection()) {
            if (!string.IsNullOrEmpty(jobId) && connection.GetAllItemsFromSet($"{JobAgent.tagRecurringJob}s").Contains(jobId)) {
                recurringJob = connection.GetRecurringJobs(new[] { jobId }).FirstOrDefault();
            }
        }

        if (recurringJob == null) {
            // stopped jobs are not in the recurring set, so look them up separately
            var stoppedJob = JobAgent.GetStoppedJobForEdit(jobId);

            if (stoppedJob != null) {
                response.Object = stoppedJob;
                await dashboardContext.Response.WriteAsync(JsonConvert.SerializeObject(response));
                return;
            }

            response.Status = false;
            response.Message = "Job not found";

            await dashboardContext.Response.WriteAsync(JsonConvert.SerializeObject(response));

            return;
        }

        // validate: method
        // TODO: this happens when the jobs can't be found.

        // validate: class
        // TODO: this happens when the jobs can't be found.

        var periodicJob = new PeriodicJob {
            Id = recurringJob.Id,
            Cron = recurringJob.Cron,
            CreatedAt = recurringJob.CreatedAt,
            Error = recurringJob.Error,
            //LastExecution = recurringJob.LastExecution,
            Method = recurringJob?.Job?.Method?.Name,
            Class = recurringJob?.Job?.Method?.ReflectedType?.FullName,
            Queue = recurringJob.Queue,
            LastJobId = recurringJob.LastJobId,
            LastJobState = recurringJob.LastJobState,
            //NextExecution = recurringJob.NextExecution,
            Removed = recurringJob.Removed,
            TimeZoneId = recurringJob.TimeZoneId
        };

        response.Object = periodicJob;

        await dashboardContext.Response.WriteAsync(JsonConvert.SerializeObject(response));
    }
}

