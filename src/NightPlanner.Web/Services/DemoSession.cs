using System.Net.Http.Headers;
using System.Net.Http.Json;
using NightPlanner.Web.Models;

namespace NightPlanner.Web.Services;

/// <summary>Session of the chosen demo user, whose token is sent with every request.</summary>
/// <param name="thisHttp">Client of the API.</param>
public sealed class DemoSession(HttpClient thisHttp)
{
    /// <summary>Demo users offered by the API.</summary>
    public IReadOnlyList<DemoUser> Users { get; private set; } = [];

    /// <summary>Signed-in user; null before the first sign-in.</summary>
    public string? UserId { get; private set; }

    /// <summary>Loads the demo users and signs in as the first one.</summary>
    /// <returns>Task that completes when the work is done.</returns>
    public async Task StartAsync()
    {
        Users = await thisHttp.GetFromJsonAsync<List<DemoUser>>(new Uri("api/auth/demo-users", UriKind.Relative)) ?? [];
        if(Users.Count > 0)
        {
            await SignInAsync(Users[0].UserId);
        }
    }

    /// <summary>Gets a token for the user and uses it for all further requests.</summary>
    /// <param name="userId">Identifier of the user who gets the token.</param>
    /// <returns>Task that completes when the work is done.</returns>
    /// <exception cref="HttpRequestException">The token cannot be received.</exception>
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