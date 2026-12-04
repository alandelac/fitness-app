using FitnessApp.Helpers;

namespace FitnessApp.Tests;

public class NavbarHelperTests
{
    [Theory]
    [InlineData("/Index", "/Index", true)]
    [InlineData("/index", "/Index", true)]
    [InlineData("/Workout", "/Workout", true)]
    [InlineData("/History", "/History", true)]
    [InlineData("/Statistics", "/Statistics", true)]
    [InlineData("/Exercises", "/Exercises", true)]
    [InlineData("/Materials", "/Materials", true)]
    [InlineData("/Settings", "/Settings", true)]
    [InlineData("/Workout", "/Index", false)]
    [InlineData("/Index", "/Workout", false)]
    [InlineData(null, "/Index", true)]
    [InlineData("", "/Index", true)]
    [InlineData(null, "/Workout", false)]
    [InlineData("/Index", "", false)]
    public void IsActivePage_ReturnsExpectedMatch(string? currentPage, string targetPage, bool expected)
    {
        var result = NavbarHelper.IsActivePage(currentPage, targetPage);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void GetNavLinkClass_ReturnsActiveClassWhenCurrentPageMatches()
    {
        Assert.Equal("nav-link active", NavbarHelper.GetNavLinkClass("/Workout", "/Workout"));
    }

    [Fact]
    public void GetNavLinkClass_ReturnsDefaultClassWhenCurrentPageDoesNotMatch()
    {
        Assert.Equal("nav-link text-dark", NavbarHelper.GetNavLinkClass("/Workout", "/Settings"));
    }
}
