using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using WSCBS_Assignment1.Models;

namespace WSCBS_Assignment1.Services;

public class RemoteTokenAuthService(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IHttpClientFactory httpClientFactory)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        // Called when authentication is required but missing/failed. This overrides default 401 response to return 403.
        Response.StatusCode = StatusCodes.Status403Forbidden;
        Response.ContentType = "application/json";

        var payload = JsonSerializer.Serialize(new
        {
            error = "forbidden",
            message = "Not authenticated."
        });

        return Response.WriteAsync(payload);
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Read Authorization header
        if (!Request.Headers.TryGetValue("Authorization", out var authHeaderValues))
            return AuthenticateResult.NoResult();

        var authHeader = authHeaderValues.ToString();
        if (string.IsNullOrWhiteSpace(authHeader))
            return AuthenticateResult.NoResult();
       
        var token = authHeader.Trim();

        if (string.IsNullOrWhiteSpace(token))
            return AuthenticateResult.NoResult();

        // Validate token with auth service -> returns user id and 
        var client = _httpClientFactory.CreateClient("AuthService");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/validate");

        // Configure request with token in header
        request.Headers.TryAddWithoutValidation("Authorization", token);


        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, Context.RequestAborted);
        }
        catch (Exception ex)
        {
            return AuthenticateResult.Fail($"Authentication service is unreachable: {ex.Message}");
        }

        if (!response.IsSuccessStatusCode)
            return AuthenticateResult.Fail("Invalid token");

        var json = await response.Content.ReadAsStringAsync(Context.RequestAborted);

        TokenValidationResult? result;
        try
        {
            result = JsonSerializer.Deserialize<TokenValidationResult>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            );
        }
        catch
        {
            return AuthenticateResult.Fail("Invalid response from Authentication service");
        }

        if (result is null || !result.IsValid || result.UserId <= 0)
            return AuthenticateResult.Fail("Invalid token");

        // Build user principal to access id in URLShortening api endpoints
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, result.UserId.ToString()),
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }
}
