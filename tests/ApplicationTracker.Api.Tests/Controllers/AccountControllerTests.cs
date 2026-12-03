using System.Net;
using System.Net.Http.Json;
using ApplicationTracker.Api.Data;
using ApplicationTracker.Api.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace ApplicationTracker.Api.Tests.Controllers;

public class AccountControllerTests
{
  private const string NewPassword = "NyttPassord456";

  // Asks for a reset email for "ola" and returns the token from the link in it
  private static async Task<string> RequestResetToken(TestApi api)
  {
    await api.LoggedInClient("ola");

    var response = await api.NewClient().PostAsJsonAsync("/api/account/forgot-password", new { email = "ola@example.com" });
    response.EnsureSuccessStatusCode();

    var email = await api.Email.WaitForResetEmail();
    var token = email.Link.Split("token=")[1];
    return Uri.UnescapeDataString(token);
  }

  private static Task<HttpResponseMessage> ResetPassword(TestApi api, string token, string password) =>
    api.NewClient().PostAsJsonAsync("/api/account/reset-password", new { token, password });

  private static Task<HttpResponseMessage> Login(TestApi api, string password) =>
    api.NewClient().PostAsJsonAsync("/api/auth/login", new { username = "ola", password });

  [Fact]
  public async Task ForgotPassword_UnknownEmail_ReturnsOkWithoutSendingEmail()
  {
    using var api = new TestApi();

    var response = await api.NewClient().PostAsJsonAsync("/api/account/forgot-password", new { email = "finnes.ikke@example.com" });

    // Same answer as for a known email, so nobody can find out who has an account
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.False(api.Email.WasCalled);
  }

  [Fact]
  public async Task ForgotPassword_KnownEmail_SendsResetLinkToThatEmail()
  {
    using var api = new TestApi();
    await api.LoggedInClient("ola");

    await api.NewClient().PostAsJsonAsync("/api/account/forgot-password", new { email = "OLA@example.com" });

    var email = await api.Email.WaitForResetEmail();
    Assert.Equal("ola@example.com", email.To);
    Assert.Contains("/reset-password?token=", email.Link);
  }

  [Fact]
  public async Task ResetPassword_WithValidToken_ChangesPassword()
  {
    using var api = new TestApi();
    var token = await RequestResetToken(api);

    var response = await ResetPassword(api, token, NewPassword);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal(HttpStatusCode.OK, (await Login(api, NewPassword)).StatusCode);
    Assert.NotEqual(HttpStatusCode.OK, (await Login(api, TestApi.Password)).StatusCode);
  }

  [Fact]
  public async Task ResetPassword_TokenCanOnlyBeUsedOnce()
  {
    using var api = new TestApi();
    var token = await RequestResetToken(api);
    await ResetPassword(api, token, NewPassword);

    var secondTry = await ResetPassword(api, token, "EnDelTil789");

    Assert.Equal(HttpStatusCode.BadRequest, secondTry.StatusCode);
  }

  [Fact]
  public async Task ResetPassword_WithWrongToken_ReturnsBadRequest()
  {
    using var api = new TestApi();
    await RequestResetToken(api);

    var response = await ResetPassword(api, "feil-token", NewPassword);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task ResetPassword_WithExpiredToken_ReturnsBadRequest()
  {
    using var api = new TestApi();
    var token = await RequestResetToken(api);

    // Pretend the hour has passed
    using (var scope = api.Services.CreateScope())
    {
      var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
      var user = db.Users.Single(u => u.UserName == "ola");
      user.ResetPasswordTokenExpires = DateTime.UtcNow.AddMinutes(-1);
      await db.SaveChangesAsync();
    }

    var response = await ResetPassword(api, token, NewPassword);

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task ResetPassword_WithWeakPassword_ReturnsBadRequestAndKeepsOldPassword()
  {
    using var api = new TestApi();
    var token = await RequestResetToken(api);

    // Long enough, but has no uppercase letter
    var response = await ResetPassword(api, token, "passord123");

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal(HttpStatusCode.OK, (await Login(api, TestApi.Password)).StatusCode);
  }
}
