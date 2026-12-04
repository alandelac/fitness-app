namespace FitnessApp.Helpers;

/// <summary>
/// Resolves active navigation state for Razor Pages navbar links.
/// </summary>
public static class NavbarHelper
{
    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="currentPage"/> matches <paramref name="targetPage"/>.
    /// Treats null or whitespace <paramref name="currentPage"/> as <c>/Index</c> so Home is highlighted by default.
    /// </summary>
    public static bool IsActivePage(string? currentPage, string targetPage)
    {
        if (string.IsNullOrWhiteSpace(targetPage))
        {
            return false;
        }

        var normalizedCurrent = string.IsNullOrWhiteSpace(currentPage) ? "/Index" : currentPage.Trim();
        var normalizedTarget = targetPage.Trim();

        return string.Equals(normalizedCurrent, normalizedTarget, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns the CSS class list for a navbar link, adding <c>active</c> when it matches the current page.
    /// </summary>
    public static string GetNavLinkClass(string? currentPage, string targetPage) =>
        IsActivePage(currentPage, targetPage)
            ? "nav-link active"
            : "nav-link text-dark";
}
