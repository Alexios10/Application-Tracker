using Microsoft.AspNetCore.Mvc;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ApplicationTracker.Api.Data;
using ApplicationTracker.Api.Models;
using ApplicationTracker.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Security.Cryptography;
using System.ComponentModel.DataAnnotations;

namespace ApplicationTracker.Api.Controllers
{
  [ApiController]
  [Route("api/[controller]")]
  public class AccountController : ControllerBase
  {
    private readonly ApplicationDbContext _context;
    private readonly UserManager<User> _userManager;
    private readonly TokenService _tokenService;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
      ApplicationDbContext context,
      UserManager<User> userManager,
      TokenService tokenService,
      ILogger<AccountController> logger)
    {
      _context = context;
      _userManager = userManager;
      _tokenService = tokenService;
      _logger = logger;
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
      // Validation
      if (string.IsNullOrWhiteSpace(request.Email))
        return BadRequest("E-post er påkrevd.");

      var normalizedEmail = request.Email.Trim().ToUpperInvariant();
      var user = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);

      if (user == null)
      {
        // Don't reveal whether the email exists - always return OK
        return Ok();
      }

      // Generate a cryptographically secure token and store only its hash in the database
      var tokenBytes = RandomNumberGenerator.GetBytes(32);
      var token = Convert.ToBase64String(tokenBytes).Replace("+", "-").Replace("/", "_");
      user.ResetPasswordToken = _tokenService.HashToken(token);
      user.ResetPasswordTokenExpires = DateTime.UtcNow.AddHours(1);
      await _context.SaveChangesAsync();

      // Build the reset link from a fixed frontend URL (never trust the Origin header)
      var frontendUrl = Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://minesoknader.no";
      var resetLink = $"{frontendUrl}/reset-password?token={Uri.EscapeDataString(token)}";

      // Send the email in the background - don't block the HTTP response.
      // Log the user id, never the email address (personal data must stay out of the logs).
      var userId = user.Id;
      _ = Task.Run(async () =>
      {
        try
        {
          await SendResetEmail(user.Email!, resetLink);
          _logger.LogInformation("Password reset email sent for user {UserId}", userId);
        }
        catch (Exception ex)
        {
          _logger.LogError(ex, "Failed to send password reset email for user {UserId}", userId);
        }
      });

      return Ok();
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
      // Validation
      if (string.IsNullOrWhiteSpace(request.Token) || string.IsNullOrWhiteSpace(request.Password))
        return BadRequest("Token og passord er påkrevd.");

      if (request.Password.Length < 8)
        return BadRequest("Passordet må være minst 8 tegn.");

      // Compare with the hashed version (we never store the token in plain text)
      var hashedToken = _tokenService.HashToken(request.Token);
      var user = await _context.Users.FirstOrDefaultAsync(
        u => u.ResetPasswordToken == hashedToken && u.ResetPasswordTokenExpires > DateTime.UtcNow);

      if (user == null)
        return BadRequest("Ugyldig eller utløpt token.");

      // Use UserManager to validate and set the password (respects the password rules)
      var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
      var result = await _userManager.ResetPasswordAsync(user, resetToken, request.Password);

      if (!result.Succeeded)
      {
        // Translate common Identity error messages to Norwegian
        var errorMessages = result.Errors.Select(e => e.Code switch
        {
          "PasswordTooShort" => "Passordet må være minst 8 tegn.",
          "PasswordRequiresUpper" => "Passordet må inneholde minst én stor bokstav (A-Z).",
          "PasswordRequiresLower" => "Passordet må inneholde minst én liten bokstav (a-z).",
          "PasswordRequiresDigit" => "Passordet må inneholde minst ett tall (0-9).",
          "PasswordRequiresNonAlphanumeric" => "Passordet må inneholde minst ett spesialtegn.",
          _ => "Passordet oppfyller ikke kravene."
        });
        return BadRequest(new { error = string.Join(" ", errorMessages) });
      }

      // Remove the used reset token
      user.ResetPasswordToken = null;
      user.ResetPasswordTokenExpires = null;
      await _context.SaveChangesAsync();

      return Ok();
    }

    private static readonly HttpClient _httpClient = new();

    private static async Task SendResetEmail(string toEmail, string resetLink)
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

      var json = JsonSerializer.Serialize(payload);
      using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
      request.Content = new StringContent(json, Encoding.UTF8, "application/json");

      var response = await _httpClient.SendAsync(request);

      if (!response.IsSuccessStatusCode)
      {
        var body = await response.Content.ReadAsStringAsync();
        throw new Exception($"Resend API failed ({response.StatusCode}): {body}");
      }
    }

  }

  public class ResetPasswordRequest
  {
    [Required]
    public string? Token { get; set; }

    [Required]
    [MinLength(8, ErrorMessage = "Passordet må være minst 8 tegn.")]
    public string? Password { get; set; }
  }

  public class ForgotPasswordRequest
  {
    [Required]
    [EmailAddress(ErrorMessage = "Ugyldig e-postadresse.")]
    public string? Email { get; set; }
  }
}
