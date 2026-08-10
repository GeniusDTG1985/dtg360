using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using DTG360.Lite.Models;

namespace DTG360.Lite.Services
{
    public class ApiService
    {
        private const string BaseUrl = "http://pms-v1.runasp.net";
        private static readonly HttpClient _client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        public async Task<ApiResponse<LoginResponse>?> LoginAsync(string email, string password)
        {
            var loginRequest = new LoginRequest { Email = email, Password = password };
            
            try
            {
                var jsonContent = new StringContent(JsonConvert.SerializeObject(loginRequest), Encoding.UTF8, "application/json");
                var response = await _client.PostAsync($"{BaseUrl}/api/Login/login", jsonContent);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    return JsonConvert.DeserializeObject<ApiResponse<LoginResponse>>(responseContent);
                }
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Login API error: {ex.Message}");
                return null;
            }
        }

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

            try
            {
                var jsonContent = new StringContent(JsonConvert.SerializeObject(sessionRequest), Encoding.UTF8, "application/json");
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/api/Session/register/session")
                {
                    Content = jsonContent
                };
                if (!string.IsNullOrEmpty(token))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                }
                var response = await _client.SendAsync(request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Session update error: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> UpdateUserStatusAsync(string userId, string status)
        {
            var apiUrl = $"{BaseUrl}/api/Assignee/updateStatus?userId={userId}&status={status}";

            try
            {
                var response = await _client.PostAsync(apiUrl, null);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Status update error: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> CheckServerOnlineAsync()
        {
            try
            {
                var response = await _client.GetAsync(BaseUrl);
                return response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NotFound || response.StatusCode == System.Net.HttpStatusCode.Unauthorized;
            }
            catch
            {
                return false;
            }
        }
    }
}
