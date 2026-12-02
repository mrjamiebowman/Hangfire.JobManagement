using Hangfire.Dashboard;
using Hangfire.JobManagement.Core;

namespace Hangfire.JobManagement.Dashboard.Pages;

internal abstract class PageBase : RazorPage
{
    public string ResourcesHtml { get; set; }
    public string SidebarHeader { get; set; }

    // read once, not on every page request. The resource links carry this build's version, so browsers
    // can cache the scripts and styles for a long time and still pick up new ones after an upgrade.
    private static readonly string ResourcesHtmlCached = Utility.ReadStringResource("Hangfire.JobManagement.Dashboard.Resources.html")
                                                                .Replace("__VERSION__", Utility.ResourceVersion);
    private static readonly string SidebarHeaderCached = Utility.ReadStringResource("Hangfire.JobManagement.Dashboard.SidebarHeader.html");

    public override void Execute() { }

    public PageBase()
    {
        ResourcesHtml = ResourcesHtmlCached;
        SidebarHeader = SidebarHeaderCached;
    }

    protected void WriteResources()
    {
        WriteLiteral(ResourcesHtml);
        WriteLiteral("\r\n");
        WriteReadOnlyFlag();
    }

    // the page HTML is static and cached, so the per-request read-only state (DashboardOptions.IsReadOnlyFunc)
    // is handed to the page scripts here. It only hides controls; the write routes refuse the request themselves.
    private void WriteReadOnlyFlag()
    {
        WriteLiteral($"<script>window.jobManagementReadOnly = {(IsReadOnly ? "true" : "false")};</script>");
        WriteLiteral("\r\n");
    }

    protected void WriteSidebarHeader()
    {
        WriteLiteral(SidebarHeader);
        WriteLiteral("\r\n");
    }

    protected void WriteLiteralLine(string textToAppend) {
        WriteLiteral(textToAppend);
        WriteLiteral("\r\n");
    }

    protected void WriteEmptyLine() {
        WriteLiteral("\r\n");
    }
}
