using System.Net.Http.Headers;
using System.Net.Http.Json;
using NightPlanner.Web.Models;

namespace NightPlanner.Web.Services;

public sealed class DemoSession(HttpClient thisHttp)
{
    public IReadOnlyList<DemoUser> Users { get; private set; } = [];
    public string? UserId { get; private set; }

    public async Task StartAsync()
    {
        Users = await thisHttp.GetFromJsonAsync<List<DemoUser>>(new Uri("api/auth/demo-users", UriKind.Relative)) ?? [];
        if(Users.Count > 0)
        {
            await SignInAsync(Users[0].UserId);
        }
    }
    public async Task SignInAsync(string userId)
    {
        HttpResponseMessage response = await thisHttp.PostAsJsonAsync(new Uri("api/auth/token", UriKind.Relative), new { userId });
        response.EnsureSuccessStatusCode();
        TokenResponse token = await response.Content.ReadFromJsonAsync<TokenResponse>() ?? throw new HttpRequestException(
            message: "The token response is empty."
        );
        thisHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(token.TokenType, token.AccessToken);
        UserId = userId;
    }
}