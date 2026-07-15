using System;
using System.IO;
using Microsoft.Data.Sqlite;
using DTG360.Models;

namespace DTG360.Services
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
                        IsLoggedIn INTEGER
                    );
                    CREATE TABLE IF NOT EXISTS ScreenshotLog (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        UserId TEXT,
                        FilePath TEXT,
                        UploadTime TEXT,
                        Status TEXT
                    );";
                command.ExecuteNonQuery();
            }
        }

        public void SaveSession(UserProfile profile)
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = @"
                    INSERT OR REPLACE INTO UserSession (UserId, Email, Token, IsLoggedIn)
                    VALUES ($userId, $email, $token, $isLoggedIn)";
                command.Parameters.AddWithValue("$userId", profile.UserId);
                command.Parameters.AddWithValue("$email", profile.Email);
                command.Parameters.AddWithValue("$token", profile.Token);
                command.Parameters.AddWithValue("$isLoggedIn", profile.IsLoggedIn ? 1 : 0);
                command.ExecuteNonQuery();
            }
        }

        public UserProfile GetSession()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "SELECT UserId, Email, Token, IsLoggedIn FROM UserSession WHERE IsLoggedIn = 1 LIMIT 1";
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new UserProfile
                        {
                            UserId = reader.GetString(0),
                            Email = reader.GetString(1),
                            Token = reader.GetString(2),
                            IsLoggedIn = reader.GetInt32(3) == 1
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

