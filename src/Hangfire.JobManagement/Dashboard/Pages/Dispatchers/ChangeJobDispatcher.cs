using Hangfire.Annotations;
using Hangfire.Common;
using Hangfire.Dashboard;
using Hangfire.JobManagement.Core;
using Hangfire.JobManagement.Models;
using Hangfire.States;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace Hangfire.JobManagement.Dashboard.Pages.Dispatchers;

internal sealed class ChangeJobDispatcher : IDashboardDispatcher
{
    // logging
    private readonly ILogger<ChangeJobDispatcher> _logger;

    // hangfire
    private readonly IStorageConnection _connection;
    private readonly RecurringJobRegistry _recurringJobRegistry;

    public ChangeJobDispatcher(ILogger<ChangeJobDispatcher> logger) {
        _logger = logger;
        _connection = JobStorage.Current.GetConnection();
        _recurringJobRegistry = new RecurringJobRegistry();
    }

    public async Task Dispatch([NotNull] DashboardContext context) {
        using var activity = OTel.Application.StartActivity($"{nameof(ChangeJobDispatcher)}.{nameof(Dispatch)}");

        var response = new Response() { Status = true };

        // POST only (see WriteGuardDispatcher), so the values come from the form body
        async Task<string> Form(string name) => (await context.Request.GetFormValuesAsync(name).ConfigureAwait(false)).FirstOrDefault();

        var job = new PeriodicJob();
        job.Id = await Form("Id");
        job.Cron = await Form("Cron");
        job.Class = await Form("Class");
        job.Method = await Form("Method");
        job.Queue = await Form("Queue");
        job.TimeZoneId = await Form("TimeZoneId");

        var timeZone = TimeZoneInfo.Utc;

        if (!Utility.IsValidSchedule(job.Cron)) {
            response.Status = false;
            response.Message = "Invalid CRON";

            _logger.LogWarning("{className}.{methodName}, Error: {error}",
                nameof(ChangeJobDispatcher),
                nameof(Dispatch),
                response.Message
            );

            await context.Response.WriteAsync(JsonConvert.SerializeObject(response));

            return;
        }

        try {
            if (!string.IsNullOrEmpty(job.TimeZoneId)) {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(job.TimeZoneId);
            }
        } catch (Exception ex) {
            response.Status = false;
            response.Message = ex.Message;

            _logger.LogError("{className}.{methodName}, Error: {error}",
                nameof(ChangeJobDispatcher),
                nameof(Dispatch),
                ex.Message
            );

            await context.Response.WriteAsync(JsonConvert.SerializeObject(response));

            return;
        }

        // verify class
        if (!StorageAssemblySingleton.GetInstance().IsValidType(job.Class)) {
            response.Status = false;
            response.Message = "The Class not found";

            _logger.LogWarning("{className}.{methodName}, Job Class not found. (Job Class: {jobClass})",
                nameof(ChangeJobDispatcher),
                nameof(Dispatch),
                job.Class
            );

            await context.Response.WriteAsync(JsonConvert.SerializeObject(response));

            return;
        }

        // verify method
        if (!StorageAssemblySingleton.GetInstance().IsValidMethod(job.Class, job.Method)) {
            response.Status = false;
            response.Message = "The Method not found";

            _logger.LogWarning("{className}.{methodName}, Job Method not found. (Job Method: {jobMethod}) on class (Job Class: {jobClass}).",
                nameof(ChangeJobDispatcher),
                nameof(Dispatch),
                job.Method,
                job.Class
            );

            await context.Response.WriteAsync(JsonConvert.SerializeObject(response));

            return;
        }

        var methodInfo = StorageAssemblySingleton.GetInstance().currentAssembly
                                                                            .Where(x => x?.GetType(job.Class)?.GetMethod(job.Method) != null)
                                                                            .FirstOrDefault()
                                                                            .GetType(job.Class)
                                                                            .GetMethod(job.Method);

        var queue = string.IsNullOrWhiteSpace(job.Queue) ? EnqueuedState.DefaultQueue : job.Queue;

        try {
            // registering puts the job back into the recurring set, which would silently restart a stopped job
            var wasStopped = JobAgent.IsStopped(job.Id);

            var existingJob = JobAgent.GetRegisteredJob(job.Id);

            if (existingJob != null && existingJob.Type.FullName == job.Class && existingJob.Method.Name == job.Method) {
                // same class and method: keep the job's existing arguments and only change cron, time zone and queue
                // a job registered with its own queue keeps one (updated); otherwise the queue lives on the recurring job only
                var updatedJob = existingJob.Queue != null
                    ? new Job(existingJob.Type, existingJob.Method, existingJob.Args.ToArray(), queue)
                    : new Job(existingJob.Type, existingJob.Method, existingJob.Args.ToArray());

                // the recurring job's own Queue field is what the job list shows and what the scheduler enqueues to,
                // and it is the same field the registry path below writes
#pragma warning disable CS0618 // QueueName is obsolete but is the field existing jobs use
                var options = new RecurringJobOptions { TimeZone = timeZone, QueueName = queue };
#pragma warning restore CS0618

                new RecurringJobManager().AddOrUpdate(job.Id, updatedJob, job.Cron, options);
            } else {
                _recurringJobRegistry.Register(
                          job.Id,
                          methodInfo,
                          job.Cron,
                          timeZone,
                          queue);
            }

            if (wasStopped) {
                JobAgent.StopBackgroundJob(job.Id);
            }
        } catch (Exception ex) {
            response.Status = false;
            response.Message = ex.InnerException?.Message ?? ex.Message;

            _logger.LogError(ex, "{className}.{methodName}, failed to save job {jobId}.",
                nameof(ChangeJobDispatcher),
                nameof(Dispatch),
                job.Id
            );

            await context.Response.WriteAsync(JsonConvert.SerializeObject(response));

            return;
        }

        context.Response.StatusCode = (int)HttpStatusCode.OK;

        await context.Response.WriteAsync(JsonConvert.SerializeObject(response));
    }
}
