using Cronos;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Resources;

namespace Hangfire.JobManagement.Core;

internal static class Utility
{
    const string regexCron = @"^\s*($|#|\w+\s*=|(\?|\*|(?:[0-5]?\d)(?:(?:-|\/|\,)(?:[0-5]?\d))?(?:,(?:[0-5]?\d)(?:(?:-|\/|\,)(?:[0-5]?\d))?)*)\s+(\?|\*|(?:[0-5]?\d)(?:(?:-|\/|\,)(?:[0-5]?\d))?(?:,(?:[0-5]?\d)(?:(?:-|\/|\,)(?:[0-5]?\d))?)*)\s+(\?|\*|(?:[01]?\d|2[0-3])(?:(?:-|\/|\,)(?:[01]?\d|2[0-3]))?(?:,(?:[01]?\d|2[0-3])(?:(?:-|\/|\,)(?:[01]?\d|2[0-3]))?)*)\s+(\?|\*|(?:0?[1-9]|[12]\d|3[01])(?:(?:-|\/|\,)(?:0?[1-9]|[12]\d|3[01]))?(?:,(?:0?[1-9]|[12]\d|3[01])(?:(?:-|\/|\,)(?:0?[1-9]|[12]\d|3[01]))?)*)\s+(\?|\*|(?:[1-9]|1[012])(?:(?:-|\/|\,)(?:[1-9]|1[012]))?(?:L|W)?(?:,(?:[1-9]|1[012])(?:(?:-|\/|\,)(?:[1-9]|1[012]))?(?:L|W)?)*|\?|\*|(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)(?:(?:-)(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC))?(?:,(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC)(?:(?:-)(?:JAN|FEB|MAR|APR|MAY|JUN|JUL|AUG|SEP|OCT|NOV|DEC))?)*)\s+(\?|\*|(?:[0-6])(?:(?:-|\/|\,|#)(?:[0-6]))?(?:L)?(?:,(?:[0-6])(?:(?:-|\/|\,|#)(?:[0-6]))?(?:L)?)*|\?|\*|(?:MON|TUE|WED|THU|FRI|SAT|SUN)(?:(?:-)(?:MON|TUE|WED|THU|FRI|SAT|SUN))?(?:,(?:MON|TUE|WED|THU|FRI|SAT|SUN)(?:(?:-)(?:MON|TUE|WED|THU|FRI|SAT|SUN))?)*)(|\s)+(\?|\*|(?:|\d{4})(?:(?:-|\/|\,)(?:|\d{4}))?(?:,(?:|\d{4})(?:(?:-|\/|\,)(?:|\d{4}))?)*))$";

    /// <summary>
    /// Changes with every build of this assembly. Appended to the embedded script and style links.
    /// </summary>
    public static readonly string ResourceVersion = typeof(Utility).Assembly.ManifestModule.ModuleVersionId.ToString("N");

    public static string ReadStringResource(string resourceName) {
        var assembly = typeof(Utility).Assembly;
        using (var stream = assembly.GetManifestResourceStream(resourceName)) {
            if (stream == null) throw new MissingManifestResourceException($"Cannot find resource {resourceName}");

            using (var reader = new StreamReader(stream)) {
                return reader.ReadToEnd();
            }
        }
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="schedule"></param>
    /// <returns></returns>
    public static bool IsValidSchedule(string schedule) {
        try {
            var scheduleLocal = CronExpression.Parse(schedule);

            return true; //Regex.IsMatch(schedule, regexCron);
        } catch (Exception) {

            return false;
        }
    }

    public static string FormatKey(string serverId) => "utilization:" + serverId;

    /// <summary>
    /// Converts to the given time zone. A missing or unknown time zone id leaves the value unchanged,
    /// so one badly configured job cannot break a whole listing.
    /// </summary>
    public static DateTime ChangeTimeZone(this DateTime dateTime, string timeZoneId) {
        if (string.IsNullOrWhiteSpace(timeZoneId)) return dateTime;

        try {
            return TimeZoneInfo.ConvertTimeBySystemTimeZoneId(dateTime, timeZoneId);
        } catch (TimeZoneNotFoundException) {
            return dateTime;
        } catch (InvalidTimeZoneException) {
            return dateTime;
        }
    }

    public static IEnumerable<Tuple<string, string>> GetTimeZones() {
#if _WINDOWS 
        return TimeZoneInfo.GetSystemTimeZones().OrderBy(x => x.DisplayName).Select(o => new Tuple<string, string>(o.Id, o.DisplayName));
#else        
        return TimeZoneInfo.GetSystemTimeZones().OrderBy(x=>x.Id).Select(o => new Tuple<string, string>(o.Id, o.Id));

#endif

    }
}
