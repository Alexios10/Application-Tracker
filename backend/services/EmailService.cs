using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ApplicationTracker.Api.Services;

// The interface lets the tests swap in a fake that records emails instead of sending them.
public interface IEmailService
{
  Task SendPasswordResetEmail(string toEmail, string resetLink);
}

// Sends emails through Resend (https://resend.com).
public class ResendEmailService : IEmailService
{
  private static readonly HttpClient _httpClient = new();

  public async Task SendPasswordResetEmail(string toEmail, string resetLink)
  {
    var apiKey = Environment.GetEnvironmentVariable("RESEND_API_KEY")
        ?? throw new InvalidOperationException("RESEND_API_KEY env variable is not set.");
    var fromEmail = Environment.GetEnvironmentVariable("RESEND_FROM") ?? "Mine Søknader <onboarding@resend.dev>";

    var payload = new
    {
      from = fromEmail,
      to = new[] { toEmail },
      subject = "Tilbakestill passord – Mine Søknader",
      html = $@"
        <div style='font-family: sans-serif; max-width: 480px; margin: 0 auto; padding: 24px;'>
          <h2 style='color: #0f172a;'>Tilbakestill passord</h2>
          <p>Du har bedt om å tilbakestille passordet ditt. Klikk på knappen under:</p>
          <a href='{resetLink}' style='display: inline-block; padding: 12px 24px; background: #0ea5e9; color: white; text-decoration: none; border-radius: 8px; font-weight: 600;'>
            Tilbakestill passord
          </a>
          <p style='margin-top: 16px; color: #64748b; font-size: 14px;'>
            Lenken utløper om 1 time. Hvis du ikke ba om dette, kan du ignorere denne e-posten.
          </p>
        </div>"
    };

    using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

    var response = await _httpClient.SendAsync(request);

    if (!response.IsSuccessStatusCode)
    {
      var body = await response.Content.ReadAsStringAsync();
      throw new Exception($"Resend API failed ({response.StatusCode}): {body}");
    }
  }
}
