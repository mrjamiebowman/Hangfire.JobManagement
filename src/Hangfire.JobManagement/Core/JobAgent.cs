using Hangfire.Common;
using Hangfire.JobManagement.Models;
using Hangfire.Storage;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Hangfire.JobManagement.Core
{
    public static class JobAgent
    {
        public const string tagRecurringJob = "recurring-job";
        public const string tagStopJob = "recurring-jobs-stop";

        // how many storage connections a job list may read from at once
        private const int MaxParallelReads = 8;

        // the dashboard pages parse dates in this format
        private static readonly CultureInfo DateFormat = new CultureInfo("en-US");

        public static void StartBackgroundJob(string JobId) {
            using (var connection = JobStorage.Current.GetConnection())
            using (var transaction = connection.CreateWriteTransaction()) {
                transaction.RemoveFromSet(tagStopJob, JobId);
                transaction.AddToSet($"{tagRecurringJob}s", JobId);
                transaction.Commit();
            }
        }

        public static void StopBackgroundJob(string JobId) {
            using (var connection = JobStorage.Current.GetConnection())
            using (var transaction = connection.CreateWriteTransaction()) {
                transaction.RemoveFromSet($"{tagRecurringJob}s", JobId);
                transaction.AddToSet($"{tagStopJob}", JobId);
                transaction.Commit();
            }
        }

        /// <summary>
        /// All stopped jobs. One storage read per job, spread over a few connections.
        /// </summary>
        public static List<PeriodicJob> GetAllJobStopped() {
            List<string> stoppedIds;

            using (var connection = JobStorage.Current.GetConnection()) {
                stoppedIds = connection.GetAllItemsFromSet(tagStopJob).ToList();
            }

            return LoadJobs(stoppedIds, "Stopped", includeMissing: false);
        }

        /// <summary>
        /// Loads the list row for each job id. Each job costs one storage read (its hash); the reads are
        /// spread over up to <see cref="MaxParallelReads"/> connections so a long list does not load one
        /// round trip at a time. The last job's state is not looked up - no list shows it.
        /// </summary>
        /// <param name="includeMissing">
        /// When true, an id with no stored data is still listed (flagged <see cref="PeriodicJob.Removed"/>);
        /// when false it is left out.
        /// </param>
        internal static List<PeriodicJob> LoadJobs(IEnumerable<string> jobIds, string jobState, bool includeMissing) {
            var ids = jobIds.ToArray();
            var rows = new PeriodicJob[ids.Length];

            if (ids.Length == 0) return new List<PeriodicJob>();

            Parallel.For(0, ids.Length, new ParallelOptions { MaxDegreeOfParallelism = MaxParallelReads },
                () => JobStorage.Current.GetConnection(),
                (index, _, connection) => {
                    rows[index] = ReadJob(connection, ids[index], jobState);
                    return connection;
                },
                connection => connection.Dispose());

            var outPut = new List<PeriodicJob>(ids.Length);

            for (var index = 0; index < ids.Length; index++) {
                if (rows[index] != null) {
                    outPut.Add(rows[index]);
                } else if (includeMissing) {
                    outPut.Add(new PeriodicJob {
                        Id = ids[index],
                        JobState = jobState,
                        CreatedAt = new DateTime(),
                        LastExecution = "N/A",
                        NextExecution = "N/A",
                        Removed = true
                    });
                }
            }

            return outPut;
        }

        /// <summary>
        /// Reads one job's stored data into a list row, or null when the job has no stored data.
        /// </summary>
        private static PeriodicJob ReadJob(IStorageConnection connection, string jobId, string jobState) {
            var dataJob = connection.GetAllEntriesFromHash($"{tagRecurringJob}:{jobId}");

            if (dataJob == null) return null;

            var dto = new PeriodicJob {
                Id = jobId,
                JobState = jobState,
                TimeZoneId = "UTC", // Default
                CreatedAt = new DateTime(),
                LastExecution = "N/A",
                NextExecution = "N/A",
                Removed = false
            };

            try {
                if (dataJob.TryGetValue("Job", out var payload) && !string.IsNullOrWhiteSpace(payload)) {
                    var job = InvocationData.DeserializePayload(payload).DeserializeJob();
                    dto.Method = job.Method.Name;
                    dto.Class = job.Type.Name;
                }
            } catch (JobLoadException ex) {
                dto.Error = ex.Message;
            }

            if (dataJob.TryGetValue("TimeZoneId", out var timeZoneId)) dto.TimeZoneId = timeZoneId;
            if (dataJob.TryGetValue("Queue", out var queue)) dto.Queue = queue;
            if (dataJob.TryGetValue("Cron", out var cron)) dto.Cron = cron;
            if (dataJob.TryGetValue("LastJobId", out var lastJobId) && !string.IsNullOrWhiteSpace(lastJobId)) dto.LastJobId = lastJobId;
            if (dataJob.TryGetValue("Error", out var error) && !string.IsNullOrEmpty(error)) dto.Error = error;

            if (dataJob.TryGetValue("NextExecution", out var nextExecution)) {
                var next = JobHelper.DeserializeNullableDateTime(nextExecution);
                if (next.HasValue) dto.NextExecution = next.Value.ChangeTimeZone(dto.TimeZoneId).ToString("G", DateFormat);
            }

            if (dataJob.TryGetValue("LastExecution", out var lastExecution)) {
                var last = JobHelper.DeserializeNullableDateTime(lastExecution);
                if (last.HasValue) dto.LastExecution = last.Value.ChangeTimeZone(dto.TimeZoneId).ToString("G", DateFormat);
            }

            if (dataJob.TryGetValue("CreatedAt", out var createdAt)) {
                var created = JobHelper.DeserializeNullableDateTime(createdAt);
                if (created.HasValue) dto.CreatedAt = created.Value.ChangeTimeZone(dto.TimeZoneId);
            }

            return dto;
        }

        /// <summary>
        /// True when the job is currently stopped (it is in the stopped set).
        /// </summary>
        public static bool IsStopped(string jobId) {
            if (string.IsNullOrEmpty(jobId)) return false;

            using (var connection = JobStorage.Current.GetConnection()) {
                return connection.GetAllItemsFromSet(tagStopJob).Contains(jobId);
            }
        }

        /// <summary>
        /// The job (type, method and arguments) currently registered under this id, running or stopped.
        /// Null when there is none or it can no longer be loaded.
        /// </summary>
        public static Job GetRegisteredJob(string jobId) {
            if (string.IsNullOrEmpty(jobId)) return null;

            using (var connection = JobStorage.Current.GetConnection()) {
                var dataJob = connection.GetAllEntriesFromHash($"{tagRecurringJob}:{jobId}");

                if (dataJob == null || !dataJob.TryGetValue("Job", out var payload) || string.IsNullOrWhiteSpace(payload)) return null;

                try {
                    return InvocationData.DeserializePayload(payload).DeserializeJob();
                } catch (JobLoadException) {
                    return null;
                }
            }
        }

        /// <summary>
        /// Number of stopped jobs, without loading each job.
        /// </summary>
        public static long GetStoppedJobCount() => GetSetCount(tagStopJob);

        /// <summary>
        /// Number of managed jobs, running and stopped.
        /// </summary>
        public static long GetTotalJobCount() => GetSetCount($"{tagRecurringJob}s") + GetSetCount(tagStopJob);

        private static long GetSetCount(string key) {
            using (var connection = JobStorage.Current.GetConnection()) {
                if (connection is JobStorageConnection storageConnection) {
                    return storageConnection.GetSetCount(key);
                }

                return connection.GetAllItemsFromSet(key).Count;
            }
        }

        /// <summary>
        /// Loads a single stopped job for editing (full class name), or null when the job is not stopped.
        /// </summary>
        public static PeriodicJob GetStoppedJobForEdit(string jobId) {
            if (string.IsNullOrEmpty(jobId)) return null;

            using (var connection = JobStorage.Current.GetConnection()) {
                if (!connection.GetAllItemsFromSet(tagStopJob).Contains(jobId)) return null;

                var dataJob = connection.GetAllEntriesFromHash($"{tagRecurringJob}:{jobId}");
                if (dataJob == null) return null;

                var dto = new PeriodicJob { Id = jobId, JobState = "Stopped", Removed = false };

                try {
                    if (dataJob.TryGetValue("Job", out var payload) && !string.IsNullOrWhiteSpace(payload)) {
                        var job = InvocationData.DeserializePayload(payload).DeserializeJob();
                        dto.Method = job.Method.Name;
                        dto.Class = job.Type.FullName;
                    }
                } catch (JobLoadException ex) {
                    dto.Error = ex.Message;
                }

                if (dataJob.TryGetValue("Cron", out var cron)) dto.Cron = cron;
                if (dataJob.TryGetValue("Queue", out var queue)) dto.Queue = queue;
                if (dataJob.TryGetValue("TimeZoneId", out var timeZoneId)) dto.TimeZoneId = timeZoneId;
                if (dataJob.TryGetValue("LastJobId", out var lastJobId)) dto.LastJobId = lastJobId;

                return dto;
            }
        }

        public static bool IsValidJobId(string jobId, string tag = tagRecurringJob) {
            var result = false;
            using (var connection = JobStorage.Current.GetConnection()) {
                var job = connection.GetAllEntriesFromHash($"{tag}:{jobId}");

                result = job != null;
            }
            return result;
        }
    }
}
