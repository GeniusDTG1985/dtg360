using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using System.Threading.Tasks;
using DTG360.Models;

namespace DTG360.Helpers
{
    public class TimeTrackingState
    {
        public TimeSpan TotalWorkedTime { get; set; } = TimeSpan.Zero;
        public TimeSpan TotalBreakTime { get; set; } = TimeSpan.Zero;
        public Dictionary<string, TimeSpan> TaskTimes { get; set; } = new Dictionary<string, TimeSpan>();
        public List<BreakRecord> BreakRecords { get; set; } = new List<BreakRecord>();
        public string? ActiveTaskId { get; set; }
        public bool IsOnBreak { get; set; }
        public DateTime? BreakStartTime { get; set; }
        public bool IsPaused { get; set; } = true;
        public bool IsOnMeeting { get; set; }
        public DateTime LastUpdated { get; set; } = DateTime.Now;
    }

    public static class TimeTrackingStorageHelper
    {
        private static string GetFilePath(string userId)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string folder = Path.Combine(appData, "DTG360", "TrackingData");
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            // Save state per user, per day. So if it's a new day, it resets. If you want it to persist across days, remove the date part.
            // The user said: "so even i login/logout 10 times a day , the times are preserved.."
            // Usually tracking is per day.
            string dateStr = DateTime.Now.ToString("yyyyMMdd");
            return Path.Combine(folder, $"TimeTracking_{userId}_{dateStr}.json");
        }

        private static void Log(string message)
        {
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string folder = Path.Combine(appData, "DTG360", "TrackingData");
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }
                string logFile = Path.Combine(folder, "tracking_debug.log");
                File.AppendAllText(logFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - {message}\n");
            }
            catch {}
        }

        public static TimeTrackingState LoadState(string userId)
        {
            Log($"LoadState called for userId: '{userId}'");
            string filePath = GetFilePath(userId);
            if (File.Exists(filePath))
            {
                try
                {
                    string json = File.ReadAllText(filePath);
                    Log($"File content to deserialize: {json}");
                    var state = JsonConvert.DeserializeObject<TimeTrackingState>(json);
                    if (state != null)
                    {
                        Log($"LoadState success. Worked: {state.TotalWorkedTime}, Break: {state.TotalBreakTime}, Tasks: {state.TaskTimes.Count}");
                        return state;
                    }
                    Log("Deserialized state is null.");
                }
                catch (Exception ex)
                {
                    Log($"Failed to load tracking state: {ex}");
                    System.Diagnostics.Debug.WriteLine($"Failed to load tracking state: {ex.Message}");
                }
            }
            else
            {
                Log($"No file found at: {filePath}");
            }
            return new TimeTrackingState();
        }

        public static void SaveState(string userId, TimeTrackingState state)
        {
            try
            {
                string filePath = GetFilePath(userId);
                state.LastUpdated = DateTime.Now;
                string json = JsonConvert.SerializeObject(state);
                Log($"Saving state for userId: '{userId}' to {filePath}. JSON: {json}");
                File.WriteAllText(filePath, json);
                Log("SaveState success.");
            }
            catch (Exception ex)
            {
                Log($"Failed to save tracking state: {ex}");
            }
        }

        private static string GetTasksFilePath(string userId)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string folder = Path.Combine(appData, "DTG360", "TrackingData");
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            return Path.Combine(folder, $"Tasks_{userId}.json");
        }

        public static List<BoardItemDto> LoadCachedTasks(string userId)
        {
            string filePath = GetTasksFilePath(userId);
            if (File.Exists(filePath))
            {
                try
                {
                    string json = File.ReadAllText(filePath);
                    return JsonConvert.DeserializeObject<List<BoardItemDto>>(json) ?? new List<BoardItemDto>();
                }
                catch {}
            }
            return new List<BoardItemDto>();
        }

        public static void SaveCachedTasks(string userId, List<BoardItemDto> tasks)
        {
            try
            {
                string filePath = GetTasksFilePath(userId);
                string json = JsonConvert.SerializeObject(tasks);
                File.WriteAllText(filePath, json);
            }
            catch {}
        }
    }
}
