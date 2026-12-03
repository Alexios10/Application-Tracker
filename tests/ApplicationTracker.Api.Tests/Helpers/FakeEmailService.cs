using ApplicationTracker.Api.Services;

namespace ApplicationTracker.Api.Tests.Helpers;

// Used instead of the real email service in tests: remembers the email instead of sending it.
public class FakeEmailService : IEmailService
{
  private readonly TaskCompletionSource<(string To, string Link)> _sent =
    new(TaskCreationOptions.RunContinuationsAsynchronously);

  public bool WasCalled => _sent.Task.IsCompleted;

  public Task SendPasswordResetEmail(string toEmail, string resetLink)
  {
    _sent.TrySetResult((toEmail, resetLink));
    return Task.CompletedTask;
  }

  // The controller sends the email in the background, so tests wait for it here
  public Task<(string To, string Link)> WaitForResetEmail() =>
    _sent.Task.WaitAsync(TimeSpan.FromSeconds(5));
}
