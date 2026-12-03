using System.Net;
using System.Net.Http.Json;
using ApplicationTracker.Api.Data;
using ApplicationTracker.Api.Models;
using ApplicationTracker.Api.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace ApplicationTracker.Api.Tests.Controllers;

public class ReportsControllerTests
{
  private static Task<HttpResponseMessage> SendReport(HttpClient client, string subject, string description = "Noe fungerer ikke") =>
    client.PostAsJsonAsync("/api/reports", new { subject, description });

  private static async Task MakeAdmin(TestApi api, string username)
  {
    using var scope = api.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Users.Single(u => u.UserName == username).IsAdmin = true;
    await db.SaveChangesAsync();
  }

  [Fact]
  public async Task Create_WhenNotLoggedIn_ReturnsUnauthorized()
  {
    using var api = new TestApi();

    var response = await SendReport(api.NewClient(), "Feil");

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task Create_SavesTrimmedReport()
  {
    using var api = new TestApi();
    var client = await api.LoggedInClient("ola");

    var response = await SendReport(client, "  Knappen virker ikke  ");

    response.EnsureSuccessStatusCode();
    var report = await response.Content.ReadFromJsonAsync<Report>();
    Assert.Equal("Knappen virker ikke", report!.Subject);
  }

  [Fact]
  public async Task Create_WithEmptySubject_ReturnsBadRequest()
  {
    using var api = new TestApi();
    var client = await api.LoggedInClient("ola");

    var response = await SendReport(client, "   ");

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task GetReports_AsNormalUser_ReturnsForbidden()
  {
    using var api = new TestApi();
    var client = await api.LoggedInClient("ola");

    var response = await client.GetAsync("/api/reports");

    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task GetReports_AsAdmin_ReturnsNewestFirst()
  {
    using var api = new TestApi();
    var user = await api.LoggedInClient("ola");
    await SendReport(user, "Første");
    await SendReport(user, "Andre");

    var admin = await api.LoggedInClient("admin");
    await MakeAdmin(api, "admin");

    var reports = await admin.GetFromJsonAsync<List<Report>>("/api/reports");

    Assert.Equal(new[] { "Andre", "Første" }, reports!.Select(r => r.Subject));
  }
}
