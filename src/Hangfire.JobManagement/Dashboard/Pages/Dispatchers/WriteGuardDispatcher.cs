using Hangfire.Annotations;
using Hangfire.Dashboard;
using System;
using System.Net;
using System.Threading.Tasks;

namespace Hangfire.JobManagement.Dashboard.Pages.Dispatchers;

/// <summary>
/// Wraps a dispatcher that changes state (starts/stops a job, saves a job or settings, deletes a queue).
/// It refuses the request when the dashboard is read-only (<see cref="DashboardOptions.IsReadOnlyFunc"/>)
/// and accepts POST only, so a link, image or prefetch can never trigger the change and Hangfire's
/// antiforgery check applies to it.
/// </summary>
internal sealed class WriteGuardDispatcher : IDashboardDispatcher
{
    private readonly IDashboardDispatcher _inner;

    public WriteGuardDispatcher([NotNull] IDashboardDispatcher inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public Task Dispatch([NotNull] DashboardContext context)
    {
        if (context.IsReadOnly) {
            context.Response.StatusCode = (int)HttpStatusCode.Forbidden;
            return Task.CompletedTask;
        }

        if (!"POST".Equals(context.Request.Method, StringComparison.OrdinalIgnoreCase)) {
            context.Response.StatusCode = (int)HttpStatusCode.MethodNotAllowed;
            return Task.CompletedTask;
        }

        return _inner.Dispatch(context);
    }
}
