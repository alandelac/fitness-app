using Microsoft.Extensions.Configuration;

namespace FitnessApp.Services;

public static class SessionConfiguration
{
    public const int DefaultIdleTimeoutMinutes = 12 * 60;
    public const int MinimumIdleTimeoutMinutes = 1;
    public const int MaximumIdleTimeoutMinutes = 7 * 24 * 60;

    public static TimeSpan GetIdleTimeout(IConfiguration configuration)
    {
        var value = configuration["Session:IdleTimeoutMinutes"];
        if (string.IsNullOrWhiteSpace(value))
        {
            return TimeSpan.FromMinutes(DefaultIdleTimeoutMinutes);
        }

        if (!int.TryParse(value, out var minutes) ||
            minutes < MinimumIdleTimeoutMinutes ||
            minutes > MaximumIdleTimeoutMinutes)
        {
            throw new InvalidOperationException(
                $"Session:IdleTimeoutMinutes must be an integer between " +
                $"{MinimumIdleTimeoutMinutes} and {MaximumIdleTimeoutMinutes}.");
        }

        return TimeSpan.FromMinutes(minutes);
    }
}
