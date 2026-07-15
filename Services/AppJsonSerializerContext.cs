using System.Collections.Generic;
using System.Text.Json.Serialization;
using DTG360.Models;

namespace DTG360.Services
{
    [JsonSerializable(typeof(LoginRequest))]
    [JsonSerializable(typeof(LoginResponse))]
    [JsonSerializable(typeof(ApiResponse<LoginResponse>))]
    [JsonSerializable(typeof(SessionStatusUpdateDto))]
    [JsonSerializable(typeof(ProjectDto))]
    [JsonSerializable(typeof(List<ProjectDto>))]
    [JsonSerializable(typeof(ApiResponse<List<ProjectDto>>))]
    [JsonSerializable(typeof(BoardItemDto))]
    [JsonSerializable(typeof(List<BoardItemDto>))]
    [JsonSerializable(typeof(ApiResponse<List<BoardItemDto>>))]
    [JsonSerializable(typeof(UpdateBoardItemStatusDto))]
    [JsonSerializable(typeof(BoardItemStatusDto))]
    [JsonSerializable(typeof(List<BoardItemStatusDto>))]
    [JsonSerializable(typeof(ApiResponse<List<BoardItemStatusDto>>))]
    public partial class AppJsonSerializerContext : JsonSerializerContext
    {
    }
}
