using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using ApplicationTracker.Api.Data;
using ApplicationTracker.Api.Models;
using ApplicationTracker.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ApplicationTracker.Api.Controllers
{
  [ApiController]
  [Route("api/[controller]")]
  public class AccountController : ControllerBase
  {
    private readonly ApplicationDbContext _context;
    private readonly UserManager<User> _userManager;
    private readonly TokenService _tokenService;
    private readonly IEmailService _emailService;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
      ApplicationDbContext context,
      UserManager<User> userManager,
      TokenService tokenService,
      IEmailService emailService,
      ILogger<AccountController> logger)
    {
      _context = context;
      _userManager = userManager;
      _tokenService = tokenService;
      _emailService = emailService;
      _logger = logger;
    }

    // Rate limited so nobody can flood a user's inbox with reset emails
    [HttpPost("forgot-password")]
    [EnableRateLimiting("auth")]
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
          await _emailService.SendPasswordResetEmail(user.Email!, resetLink);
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
    [EnableRateLimiting("auth")]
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
