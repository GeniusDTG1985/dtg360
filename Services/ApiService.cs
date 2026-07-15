using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using DTG360.Models;

namespace DTG360.Services
{
    public class ApiService
    {
        private const string BaseUrl = "http://pms-v1.runasp.net";

        /// <summary>
        /// Logs in the user using the login API
        /// </summary>
        public async Task<ApiResponse<LoginResponse>> LoginAsync(string email, string password)
        {
            using var client = new HttpClient();
            var loginRequest = new LoginRequest { Email = email, Password = password };
            
            try
            {
                var response = await client.PostAsJsonAsync($"{BaseUrl}/api/Login/login", loginRequest, AppJsonSerializerContext.Default.LoginRequest);
                var responseContent = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"Login Response: {responseContent}");

                if (response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.OK)
                {
                    return JsonSerializer.Deserialize(responseContent, AppJsonSerializerContext.Default.ApiResponseLoginResponse);
                }
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Login API error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Registers/updates the session status
        /// </summary>
        public async Task<bool> UpdateSessionStatusAsync(string userId, string userName, string email, string token, bool isLogin)
        {
            var sessionRequest = new SessionStatusUpdateDto
            {
                UserId = userId,
                UserName = userName,
                Email = email,
                Token = token,
                IsLogin = isLogin,
                PasswordHash = ""
            };

            using var client = new HttpClient();
            if (!string.IsNullOrEmpty(token))
            {
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }

            try
            {
                var response = await client.PostAsJsonAsync($"{BaseUrl}/api/Session/register/session", sessionRequest, AppJsonSerializerContext.Default.SessionStatusUpdateDto);
                response.EnsureSuccessStatusCode();
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Session update error: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Fetches projects for the specified user
        /// </summary>
        public async Task<ApiResponse<List<ProjectDto>>?> GetUserProjectsAsync(string userId, string token)
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            client.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("*/*"));

            try
            {
                var response = await client.GetAsync($"{BaseUrl}/api/Project/user/{userId}");
                var responseContent = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"GetProjects Response: {responseContent}");

                if (response.IsSuccessStatusCode)
                {
                    return JsonSerializer.Deserialize(responseContent, AppJsonSerializerContext.Default.ApiResponseListProjectDto);
                }
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetProjects API error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Fetches the task list for a selected project
        /// </summary>
        public async Task<ApiResponse<List<BoardItemDto>>?> GetProjectTasksAsync(string projectId, string token)
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            client.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("*/*"));

            try
            {
                var response = await client.GetAsync($"{BaseUrl}/api/BoardItems/project/{projectId}/viewtype/f27eaf70-92d9-4400-ad6d-dbf39eb48950");
                var responseContent = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"GetTasks Response: {responseContent}");

                if (response.IsSuccessStatusCode)
                {
                    return JsonSerializer.Deserialize(responseContent, AppJsonSerializerContext.Default.ApiResponseListBoardItemDto);
                }
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetTasks API error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Fetches the status list for a selected project
        /// </summary>
        public async Task<ApiResponse<List<BoardItemStatusDto>>?> GetProjectStatusesAsync(string projectId, string token)
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            client.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("*/*"));

            try
            {
                // API path has no slash before {projectId} as per Swagger schema
                var response = await client.PostAsync($"{BaseUrl}/api/BoardItemStatus/GetByProjectId{projectId}", null);
                var responseContent = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine($"GetProjectStatuses Response: {responseContent}");

                if (response.IsSuccessStatusCode)
                {
                    return JsonSerializer.Deserialize(responseContent, AppJsonSerializerContext.Default.ApiResponseListBoardItemStatusDto);
                }
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetProjectStatuses API error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Updates the status of a board item
        /// </summary>
        public async Task<bool> UpdateTaskStatusAsync(UpdateBoardItemStatusDto updateDto, string token)
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            try
            {
                var response = await client.PutAsJsonAsync($"{BaseUrl}/api/BoardItems/update-status", updateDto, AppJsonSerializerContext.Default.UpdateBoardItemStatusDto);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"UpdateTaskStatus API error: {ex.Message}");
                return false;
            }
        }
    }
}

