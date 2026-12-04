using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Pages;
using FitnessApp.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Tests;

public class SettingsPageTests
{
    [Fact]
    public async Task Get_loads_settings_sections_and_only_active_focus_groups()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var generalGroup = new MuscleGroup { Name = "Arms" };
        context.FocusMuscleGroups.AddRange(
            new FocusMuscleGroup { Name = "Shoulders", MuscleGroup = generalGroup },
            new FocusMuscleGroup { Name = "Retired focus", MuscleGroup = generalGroup, IsDeleted = true });
        await context.SaveChangesAsync();

        var page = new SettingsModel(context, new UserProfileService(context));
        await page.OnGetAsync(SettingsModel.FocusSection);

        Assert.Equal(SettingsModel.FocusSection, page.Section);
        Assert.Single(page.AvailableGeneralGroups);
        Assert.Equal("Shoulders", Assert.Single(page.FocusGroups).Name);
    }

    [Fact]
    public async Task Get_sorts_focus_groups_by_general_group_and_focus_name()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var arms = new MuscleGroup { Name = "Arms" };
        var legs = new MuscleGroup { Name = "Legs" };
        context.FocusMuscleGroups.AddRange(
            new FocusMuscleGroup { Name = "Triceps", MuscleGroup = arms },
            new FocusMuscleGroup { Name = "Calves", MuscleGroup = legs },
            new FocusMuscleGroup { Name = "Biceps", MuscleGroup = arms });
        await context.SaveChangesAsync();

        var page = new SettingsModel(context, new UserProfileService(context));
        await page.OnGetAsync(SettingsModel.FocusSection);

        Assert.Equal("general", page.SortOrder);
        Assert.Equal(new[] { "Biceps", "Triceps", "Calves" }, page.FocusGroups.Select(group => group.Name));

        await page.OnGetAsync(SettingsModel.FocusSection, "focus");
        Assert.Equal(new[] { "Biceps", "Calves", "Triceps" }, page.FocusGroups.Select(group => group.Name));

        await page.OnGetAsync(SettingsModel.FocusSection, "general_desc");
        Assert.Equal(new[] { "Calves", "Biceps", "Triceps" }, page.FocusGroups.Select(group => group.Name));

        await page.OnGetAsync(SettingsModel.FocusSection, "focus_desc");
        Assert.Equal(new[] { "Triceps", "Calves", "Biceps" }, page.FocusGroups.Select(group => group.Name));
    }

    [Fact]
    public async Task Save_trims_names_and_links_focus_group_to_general_group()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var page = new SettingsModel(context, new UserProfileService(context))
        {
            GeneralInput = new SettingsModel.GeneralGroupInput { Name = " Arms " }
        };

        var generalResult = await page.OnPostSaveGeneralAsync(page.GeneralInput);

        Assert.IsType<RedirectToPageResult>(generalResult);
        var generalGroup = await context.MuscleGroups.SingleAsync();
        Assert.Equal("Arms", generalGroup.Name);

        page = new SettingsModel(context, new UserProfileService(context))
        {
            FocusInput = new SettingsModel.FocusGroupInput
            {
                Name = " Shoulders ",
                MuscleGroupId = generalGroup.Id
            }
        };
        var focusResult = await page.OnPostSaveFocusAsync(page.FocusInput);

        Assert.IsType<RedirectToPageResult>(focusResult);
        var focusGroup = await context.FocusMuscleGroups.SingleAsync();
        Assert.Equal("Shoulders", focusGroup.Name);
        Assert.Equal(generalGroup.Id, focusGroup.MuscleGroupId);
        Assert.Single(generalGroup.FocusGroups);
        var exercise = new Exercise { Name = "Press", FocusMuscleGroupId = focusGroup.Id, LikeRating = 4 };
        context.Exercises.Add(exercise);
        await context.SaveChangesAsync();
        Assert.Equal(focusGroup.Id, (await context.Exercises.SingleAsync()).FocusMuscleGroupId);
    }

    [Fact]
    public async Task Save_ignores_validation_errors_from_the_other_settings_form()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var generalPage = new SettingsModel(context, new UserProfileService(context))
        {
            GeneralInput = new SettingsModel.GeneralGroupInput { Name = "Arms" }
        };
        generalPage.ModelState.AddModelError("FocusInput", "The focus form is incomplete.");

        var generalResult = await generalPage.OnPostSaveGeneralAsync(generalPage.GeneralInput);

        Assert.IsType<RedirectToPageResult>(generalResult);
        var generalGroup = await context.MuscleGroups.SingleAsync();

        var focusPage = new SettingsModel(context, new UserProfileService(context))
        {
            FocusInput = new SettingsModel.FocusGroupInput
            {
                Name = "Biceps",
                MuscleGroupId = generalGroup.Id
            }
        };
        focusPage.ModelState.AddModelError("GeneralInput", "The general form is incomplete.");

        var focusResult = await focusPage.OnPostSaveFocusAsync(focusPage.FocusInput);

        Assert.IsType<RedirectToPageResult>(focusResult);
        Assert.Single(await context.FocusMuscleGroups.ToListAsync());
    }

    [Fact]
    public async Task Save_rejects_case_insensitive_duplicates_for_both_group_types()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var generalGroup = new MuscleGroup { Name = "Arms" };
        context.FocusMuscleGroups.Add(new FocusMuscleGroup { Name = "Shoulders", MuscleGroup = generalGroup });
        await context.SaveChangesAsync();

        var generalPage = new SettingsModel(context, new UserProfileService(context))
        {
            GeneralInput = new SettingsModel.GeneralGroupInput { Name = " arms " }
        };
        var generalResult = await generalPage.OnPostSaveGeneralAsync(generalPage.GeneralInput);

        Assert.IsType<PageResult>(generalResult);
        Assert.False(generalPage.ModelState.IsValid);
        Assert.Single(await context.MuscleGroups.ToListAsync());

        var focusPage = new SettingsModel(context, new UserProfileService(context))
        {
            FocusInput = new SettingsModel.FocusGroupInput
            {
                Name = " shoulders ",
                MuscleGroupId = generalGroup.Id
            }
        };
        var focusResult = await focusPage.OnPostSaveFocusAsync(focusPage.FocusInput);

        Assert.IsType<PageResult>(focusResult);
        Assert.False(focusPage.ModelState.IsValid);
        Assert.Single(await context.FocusMuscleGroups.ToListAsync());
    }

    [Fact]
    public async Task Save_restores_deleted_focus_group_with_same_name_and_preserves_its_links()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var originalGeneralGroup = new MuscleGroup { Name = "Arms" };
        var selectedGeneralGroup = new MuscleGroup { Name = "Upper body" };
        var deletedFocusGroup = new FocusMuscleGroup
        {
            Name = "Shoulders",
            MuscleGroup = originalGeneralGroup,
            IsDeleted = true
        };
        var exercise = new Exercise
        {
            Name = "Overhead press",
            FocusMuscleGroup = deletedFocusGroup,
            LikeRating = 5
        };
        context.AddRange(selectedGeneralGroup, exercise);
        await context.SaveChangesAsync();
        var savedId = deletedFocusGroup.Id;

        var page = new SettingsModel(context, new UserProfileService(context))
        {
            FocusInput = new SettingsModel.FocusGroupInput
            {
                Name = " shoulders ",
                MuscleGroupId = selectedGeneralGroup.Id
            }
        };
        var result = await page.OnPostSaveFocusAsync(page.FocusInput);

        var redirect = Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal(true, redirect.RouteValues?["focusGroupRestored"]);
        context.ChangeTracker.Clear();
        var restoredGroup = await context.FocusMuscleGroups
            .Include(group => group.Exercises)
            .SingleAsync();
        Assert.Equal(savedId, restoredGroup.Id);
        Assert.False(restoredGroup.IsDeleted);
        Assert.Equal(originalGeneralGroup.Id, restoredGroup.MuscleGroupId);
        Assert.Single(restoredGroup.Exercises);
        Assert.Equal(savedId, restoredGroup.Exercises.Single().FocusMuscleGroupId);

        var redirectedPage = new SettingsModel(context, new UserProfileService(context));
        await redirectedPage.OnGetAsync(SettingsModel.FocusSection, focusGroupRestored: true);
        Assert.True(redirectedPage.FocusGroupRestored);
    }

    [Fact]
    public async Task Save_edits_general_and_focus_groups_without_changing_their_relationships()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var oldGeneral = new MuscleGroup { Name = "Arms" };
        var newGeneral = new MuscleGroup { Name = "Upper body" };
        var focusGroup = new FocusMuscleGroup { Name = "Biceps", MuscleGroup = oldGeneral };
        context.AddRange(oldGeneral, newGeneral, focusGroup);
        await context.SaveChangesAsync();

        var generalPage = new SettingsModel(context, new UserProfileService(context))
        {
            GeneralInput = new SettingsModel.GeneralGroupInput
            {
                Id = oldGeneral.Id,
                Name = "Arms and shoulders"
            }
        };
        var generalResult = await generalPage.OnPostSaveGeneralAsync(generalPage.GeneralInput);

        Assert.IsType<RedirectToPageResult>(generalResult);
        Assert.Equal("Arms and shoulders", (await context.MuscleGroups.FindAsync(oldGeneral.Id))!.Name);

        var focusPage = new SettingsModel(context, new UserProfileService(context))
        {
            FocusInput = new SettingsModel.FocusGroupInput
            {
                Id = focusGroup.Id,
                Name = "Triceps",
                MuscleGroupId = newGeneral.Id
            }
        };
        var focusResult = await focusPage.OnPostSaveFocusAsync(focusPage.FocusInput);

        Assert.IsType<RedirectToPageResult>(focusResult);
        var savedFocus = await context.FocusMuscleGroups.SingleAsync();
        Assert.Equal("Triceps", savedFocus.Name);
        Assert.Equal(newGeneral.Id, savedFocus.MuscleGroupId);
    }

    [Fact]
    public async Task Delete_focus_preserves_exercise_reference_and_prevents_deleting_its_parent()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = new FocusMuscleGroup
        {
            Name = "Biceps",
            MuscleGroup = new MuscleGroup { Name = "Arms" }
        };
        var exercise = new Exercise { Name = "Curl", FocusMuscleGroup = focusGroup, LikeRating = 5 };
        context.Exercises.Add(exercise);
        await context.SaveChangesAsync();

        var page = new SettingsModel(context, new UserProfileService(context));
        var parentDeleteResult = await page.OnPostDeleteGeneralAsync(focusGroup.MuscleGroupId);

        Assert.IsType<PageResult>(parentDeleteResult);
        Assert.False(page.ModelState.IsValid);
        var focusDeleteResult = await page.OnPostDeleteFocusAsync(focusGroup.Id);

        Assert.IsType<RedirectToPageResult>(focusDeleteResult);
        context.ChangeTracker.Clear();
        var savedExercise = await context.Exercises
            .Include(saved => saved.FocusMuscleGroup)
            .SingleAsync();
        Assert.True(savedExercise.FocusMuscleGroup.IsDeleted);
        Assert.Equal("Biceps", savedExercise.FocusMuscleGroup.Name);

        var refreshedPage = new SettingsModel(context, new UserProfileService(context));
        await refreshedPage.OnGetAsync(SettingsModel.FocusSection);
        Assert.Empty(refreshedPage.FocusGroups);
        Assert.Single(refreshedPage.AvailableGeneralGroups);
        var parentDeleteAfterFocusRemoval = await refreshedPage.OnPostDeleteGeneralAsync(focusGroup.MuscleGroupId);
        Assert.IsType<PageResult>(parentDeleteAfterFocusRemoval);
        Assert.False(refreshedPage.ModelState.IsValid);
    }

    [Fact]
    public async Task Delete_general_succeeds_when_it_has_no_focus_groups()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var generalGroup = new MuscleGroup { Name = "Legs" };
        context.MuscleGroups.Add(generalGroup);
        await context.SaveChangesAsync();

        var result = await new SettingsModel(context, new UserProfileService(context)).OnPostDeleteGeneralAsync(generalGroup.Id);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Empty(await context.MuscleGroups.ToListAsync());
    }

    [Fact]
    public async Task Get_defaults_to_personal_section_and_loads_saved_name()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        context.UserProfiles.Add(new UserProfile { Name = "Alex" });
        await context.SaveChangesAsync();

        var page = new SettingsModel(context, new UserProfileService(context));
        await page.OnGetAsync();

        Assert.Equal(SettingsModel.PersonalSection, page.Section);
        Assert.Equal("Alex", page.PersonalInput.Name);
        Assert.False(page.PersonalInfoSaved);
    }

    [Fact]
    public async Task SavePersonal_saves_trims_updates_and_clears_name()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);

        var page = new SettingsModel(context, new UserProfileService(context));
        var saveResult = await page.OnPostSavePersonalAsync(new SettingsModel.PersonalInfoInput { Name = "  Jordan  " });
        var redirect = Assert.IsType<RedirectToPageResult>(saveResult);
        Assert.Equal(SettingsModel.PersonalSection, redirect.RouteValues?["section"]);
        Assert.Equal(true, redirect.RouteValues?["personalInfoSaved"]);

        var profile = await context.UserProfiles.SingleAsync();
        Assert.Equal("Jordan", profile.Name);

        await new SettingsModel(context, new UserProfileService(context)).OnPostSavePersonalAsync(new SettingsModel.PersonalInfoInput { Name = "Taylor" });
        Assert.Equal("Taylor", (await context.UserProfiles.SingleAsync()).Name);

        await new SettingsModel(context, new UserProfileService(context)).OnPostSavePersonalAsync(new SettingsModel.PersonalInfoInput { Name = "   " });
        Assert.Null((await context.UserProfiles.SingleAsync()).Name);
    }

    [Fact]
    public async Task SavePersonal_rejects_name_exceeding_max_length()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);

        var page = new SettingsModel(context, new UserProfileService(context));
        var tooLong = new string('a', 101);
        var result = await page.OnPostSavePersonalAsync(new SettingsModel.PersonalInfoInput { Name = tooLong });

        Assert.IsType<PageResult>(result);
        Assert.False(page.ModelState.IsValid);
        Assert.Empty(await context.UserProfiles.ToListAsync());
    }

    [Fact]
    public async Task SavePersonal_ignores_validation_errors_from_other_forms()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);

        var page = new SettingsModel(context, new UserProfileService(context));
        page.ModelState.AddModelError("GeneralInput.Name", "General name required");
        page.ModelState.AddModelError("FocusInput.MuscleGroupId", "Focus group required");

        var result = await page.OnPostSavePersonalAsync(new SettingsModel.PersonalInfoInput { Name = "Sam" });

        Assert.IsType<RedirectToPageResult>(result);
        Assert.True(page.ModelState.IsValid);
        Assert.Equal("Sam", (await context.UserProfiles.SingleAsync()).Name);
    }

    private static SettingsModel CreatePage(FitnessDbContext context) =>
        new(context, new UserProfileService(context));

    private static SqliteConnection CreateConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        return connection;
    }

    private static FitnessDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        var context = new FitnessDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }
}
