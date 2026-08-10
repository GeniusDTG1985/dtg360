using System;
using Newtonsoft.Json;

namespace DTG360.Lite.Models
{
    public class LoginRequest
    {
        [JsonProperty("email")]
        public string Email { get; set; } = string.Empty;

        [JsonProperty("password")]
        public string Password { get; set; } = string.Empty;
    }

    public class ApiResponse<T>
    {
        [JsonProperty("status")]
        public int Status { get; set; }

        [JsonProperty("message")]
        public string? Message { get; set; }

        [JsonProperty("data")]
        public T? Data { get; set; }
    }

    public class LoginResponse
    {
        [JsonProperty("token")]
        public string Token { get; set; } = string.Empty;

        [JsonProperty("email")]
        public string Email { get; set; } = string.Empty;

        [JsonProperty("userId")]
        public string UserId { get; set; } = string.Empty;

        [JsonProperty("isAdmin")]
        public bool IsAdmin { get; set; }
    }

    public class SessionStatusUpdateDto
    {
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public bool IsLogin { get; set; }
        public string PasswordHash { get; set; } = string.Empty;
    }

    public class UserProfile
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public bool IsLoggedIn { get; set; }
        public DateTime? InTime { get; set; }
        public int TrackedTimeSeconds { get; set; }
        public int IdleTimeSeconds { get; set; }
        public int UntrackedTimeSeconds { get; set; }
    }
}
