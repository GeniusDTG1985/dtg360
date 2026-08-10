using System;
using System.IO;
using Microsoft.Data.Sqlite;
using DTG360.Lite.Models;

namespace DTG360.Lite.Services
{
    public class DatabaseService
    {
        private readonly string _dbPath;

        public DatabaseService()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var folder = Path.Combine(appData, "DTG360");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            _dbPath = Path.Combine(folder, "app_data.db");
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS UserSession (
                        UserId TEXT PRIMARY KEY,
                        Email TEXT,
                        Token TEXT,
                        IsLoggedIn INTEGER,
                        InTime TEXT,
                        TrackedTime INTEGER DEFAULT 0,
                        IdleTime INTEGER DEFAULT 0,
                        UntrackedTime INTEGER DEFAULT 0
                    );
                    CREATE TABLE IF NOT EXISTS ScreenshotLog (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        UserId TEXT,
                        FilePath TEXT,
                        UploadTime TEXT,
                        Status TEXT
                    );";
                command.ExecuteNonQuery();

                // Ensure InTime and new time columns exist if table was created in an earlier schema
                try { var cmd = connection.CreateCommand(); cmd.CommandText = "ALTER TABLE UserSession ADD COLUMN InTime TEXT;"; cmd.ExecuteNonQuery(); } catch { }
                try { var cmd = connection.CreateCommand(); cmd.CommandText = "ALTER TABLE UserSession ADD COLUMN TrackedTime INTEGER DEFAULT 0;"; cmd.ExecuteNonQuery(); } catch { }
                try { var cmd = connection.CreateCommand(); cmd.CommandText = "ALTER TABLE UserSession ADD COLUMN IdleTime INTEGER DEFAULT 0;"; cmd.ExecuteNonQuery(); } catch { }
                try { var cmd = connection.CreateCommand(); cmd.CommandText = "ALTER TABLE UserSession ADD COLUMN UntrackedTime INTEGER DEFAULT 0;"; cmd.ExecuteNonQuery(); } catch { }
            }
        }

        public void SaveSession(UserProfile profile)
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = @"
                    INSERT OR REPLACE INTO UserSession (UserId, Email, Token, IsLoggedIn, InTime, TrackedTime, IdleTime, UntrackedTime)
                    VALUES ($userId, $email, $token, $isLoggedIn, $inTime, $trackedTime, $idleTime, $untrackedTime)";
                command.Parameters.AddWithValue("$userId", profile.UserId);
                command.Parameters.AddWithValue("$email", profile.Email);
                command.Parameters.AddWithValue("$token", profile.Token ?? string.Empty);
                command.Parameters.AddWithValue("$isLoggedIn", profile.IsLoggedIn ? 1 : 0);
                command.Parameters.AddWithValue("$inTime", profile.InTime?.ToString("o") ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("$trackedTime", profile.TrackedTimeSeconds);
                command.Parameters.AddWithValue("$idleTime", profile.IdleTimeSeconds);
                command.Parameters.AddWithValue("$untrackedTime", profile.UntrackedTimeSeconds);
                command.ExecuteNonQuery();
            }
        }

        public UserProfile? GetSession()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "SELECT UserId, Email, Token, IsLoggedIn, InTime, TrackedTime, IdleTime, UntrackedTime FROM UserSession WHERE IsLoggedIn = 1 LIMIT 1";
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        DateTime? inTime = null;
                        if (!reader.IsDBNull(4) && DateTime.TryParse(reader.GetString(4), out var parsedDate))
                        {
                            inTime = parsedDate;
                        }

                        int tracked = reader.FieldCount > 5 && !reader.IsDBNull(5) ? reader.GetInt32(5) : 0;
                        int idle = reader.FieldCount > 6 && !reader.IsDBNull(6) ? reader.GetInt32(6) : 0;
                        int untracked = reader.FieldCount > 7 && !reader.IsDBNull(7) ? reader.GetInt32(7) : 0;

                        return new UserProfile
                        {
                            UserId = reader.GetString(0),
                            Email = reader.GetString(1),
                            Token = reader.IsDBNull(2) ? "" : reader.GetString(2),
                            IsLoggedIn = reader.GetInt32(3) == 1,
                            InTime = inTime,
                            TrackedTimeSeconds = tracked,
                            IdleTimeSeconds = idle,
                            UntrackedTimeSeconds = untracked
                        };
                    }
                }
            }
            return null;
        }

        public UserProfile? GetUserSessionHistory(string userId)
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "SELECT UserId, Email, Token, IsLoggedIn, InTime, TrackedTime, IdleTime, UntrackedTime FROM UserSession WHERE UserId = $userId LIMIT 1";
                command.Parameters.AddWithValue("$userId", userId);
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        DateTime? inTime = null;
                        if (!reader.IsDBNull(4) && DateTime.TryParse(reader.GetString(4), out var parsedDate))
                        {
                            inTime = parsedDate;
                        }

                        int tracked = reader.FieldCount > 5 && !reader.IsDBNull(5) ? reader.GetInt32(5) : 0;
                        int idle = reader.FieldCount > 6 && !reader.IsDBNull(6) ? reader.GetInt32(6) : 0;
                        int untracked = reader.FieldCount > 7 && !reader.IsDBNull(7) ? reader.GetInt32(7) : 0;

                        return new UserProfile
                        {
                            UserId = reader.GetString(0),
                            Email = reader.GetString(1),
                            Token = reader.IsDBNull(2) ? "" : reader.GetString(2),
                            IsLoggedIn = reader.GetInt32(3) == 1,
                            InTime = inTime,
                            TrackedTimeSeconds = tracked,
                            IdleTimeSeconds = idle,
                            UntrackedTimeSeconds = untracked
                        };
                    }
                }
            }
            return null;
        }

        public void ClearSession()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                // Only set IsLoggedIn to 0, keep times so they can be restored if user logs back in on the same day.
                command.CommandText = "UPDATE UserSession SET IsLoggedIn = 0";
                command.ExecuteNonQuery();
            }
        }

        public void LogScreenshot(string userId, string filePath, string status)
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = @"
                    INSERT INTO ScreenshotLog (UserId, FilePath, UploadTime, Status)
                    VALUES ($userId, $filePath, $uploadTime, $status)";
                command.Parameters.AddWithValue("$userId", userId);
                command.Parameters.AddWithValue("$filePath", filePath);
                command.Parameters.AddWithValue("$uploadTime", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                command.Parameters.AddWithValue("$status", status);
                command.ExecuteNonQuery();
            }
        }
    }
}
