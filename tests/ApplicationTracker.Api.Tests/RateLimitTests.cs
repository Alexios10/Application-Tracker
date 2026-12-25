using System.Net;
using System.Net.Http.Json;
using ApplicationTracker.Api.Tests.Helpers;

namespace ApplicationTracker.Api.Tests;

// The login limit is 10 attempts per 5 minutes per visitor
public class RateLimitTests
{
  private static async Task<HttpStatusCode> TryLogin(HttpClient client, string visitor, string secret)
  {
    var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
    {
      Content = JsonContent.Create(new { username = "ola", password = "feil", rememberMe = false })
    };
    request.Headers.Add("X-Vercel-Forwarded-For", visitor);
    request.Headers.Add("X-Origin-Secret", secret);

    var response = await client.SendAsync(request);
    return response.StatusCode;
  }

  [Fact]
  public async Task DifferentVisitors_DoNotShareTheLimit()
  {
    using var api = new TestApi();
    var client = api.NewClient();

    for (var i = 1; i <= 11; i++)
      Assert.Equal(HttpStatusCode.BadRequest, await TryLogin(client, $"203.0.113.{i}", TestApi.OriginSecret));
  }

  [Fact]
  public async Task SameVisitor_IsStoppedAfterTenAttempts()
  {
    using var api = new TestApi();
    var client = api.NewClient();

    for (var i = 1; i <= 10; i++)
      Assert.Equal(HttpStatusCode.BadRequest, await TryLogin(client, "203.0.113.1", TestApi.OriginSecret));

    Assert.Equal(HttpStatusCode.TooManyRequests, await TryLogin(client, "203.0.113.1", TestApi.OriginSecret));
  }

  [Fact]
  public async Task FakeVisitorAddresses_WithoutTheSecret_ShareTheLimit()
  {
    using var api = new TestApi();
    var client = api.NewClient();

    for (var i = 1; i <= 10; i++)
      Assert.Equal(HttpStatusCode.BadRequest, await TryLogin(client, $"203.0.113.{i}", "wrong"));

    Assert.Equal(HttpStatusCode.TooManyRequests, await TryLogin(client, "203.0.113.11", "wrong"));
  }
}
