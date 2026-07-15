using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DTG360.Models
{
    public class LoginRequest
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;
        
        [JsonPropertyName("password")]
        public string Password { get; set; } = string.Empty;
    }

    public class ApiResponse<T>
    {
        [JsonPropertyName("status")]
        public int Status { get; set; }
        
        [JsonPropertyName("message")]
        public string? Message { get; set; }
        
        [JsonPropertyName("data")]
        public T? Data { get; set; }
    }

    public class LoginResponse
    {
        [JsonPropertyName("token")]
        public string Token { get; set; } = string.Empty;
        
        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;
        
        [JsonPropertyName("userId")]
        public string UserId { get; set; } = string.Empty;
        
        [JsonPropertyName("isAdmin")]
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
    }

    public class ProjectDto
    {
        [JsonPropertyName("projectId")]
        public string ProjectId { get; set; } = string.Empty;

        [JsonPropertyName("projectName")]
        public string ProjectName { get; set; } = string.Empty;

        [JsonPropertyName("viewTypeId")]
        public string ViewTypeId { get; set; } = string.Empty;
    }

    public class BoardItemDto
    {
        [JsonPropertyName("projectId")]
        public string ProjectId { get; set; } = string.Empty;

        [JsonPropertyName("projectName")]
        public string ProjectName { get; set; } = string.Empty;

        [JsonPropertyName("itemId")]
        public string ItemId { get; set; } = string.Empty;

        [JsonPropertyName("taskTypeId")]
        public string? TaskTypeId { get; set; }

        [JsonPropertyName("itemName")]
        public string ItemName { get; set; } = string.Empty;

        [JsonPropertyName("taskDescription")]
        public string TaskDescription { get; set; } = string.Empty;

        [JsonPropertyName("assigneeAvatar")]
        public string AssigneeAvatar { get; set; } = string.Empty;

        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty;

        [JsonPropertyName("assigneeId")]
        public string AssigneeId { get; set; } = string.Empty;

        [JsonPropertyName("startDate")]
        public string StartDate { get; set; } = string.Empty;

        [JsonPropertyName("endDate")]
        public string EndDate { get; set; } = string.Empty;

        [JsonPropertyName("duration")]
        public string Duration { get; set; } = string.Empty;

        [JsonPropertyName("effortHours")]
        public string EffortHours { get; set; } = string.Empty;

        [JsonPropertyName("isWorkingDay")]
        public bool IsWorkingDay { get; set; }

        [JsonPropertyName("isEffort")]
        public bool IsEffort { get; set; }

        [JsonPropertyName("predictedHours")]
        public double? PredictedHours { get; set; }

        [JsonPropertyName("yourHours")]
        public double? YourHours { get; set; }

        [JsonPropertyName("totalHours")]
        public double TotalHours { get; set; }

        [JsonPropertyName("createdBy")]
        public string CreatedBy { get; set; } = string.Empty;

        [JsonPropertyName("orderIndex")]
        public int OrderIndex { get; set; }
    }

    public class UpdateBoardItemStatusDto
    {
        [JsonPropertyName("itemId")]
        public string ItemId { get; set; } = string.Empty;

        [JsonPropertyName("projectId")]
        public string ProjectId { get; set; } = string.Empty;

        [JsonPropertyName("statusId")]
        public string StatusId { get; set; } = string.Empty;
    }

    public class BoardItemStatusDto
    {
        [JsonPropertyName("statusId")]
        public string StatusId { get; set; } = string.Empty;

        [JsonPropertyName("statusName")]
        public string StatusName { get; set; } = string.Empty;

        [JsonPropertyName("displayOrder")]
        public int DisplayOrder { get; set; }
    }

    public class BreakRecord
    {
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public TimeSpan Duration { get; set; }
        public string Reason { get; set; } = string.Empty;
    }
}

