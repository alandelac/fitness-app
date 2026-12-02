using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Pages;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Tests;

public class ExercisesPageTests
{
    [Fact]
    public async Task Save_creates_repetition_exercise_with_materials_and_default_rating()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var dumbbell = new EquipmentType { Name = "Dumbbell" };
        var band = new EquipmentType { Name = "Resistance band" };
        context.EquipmentTypes.AddRange(dumbbell, band);
        await context.SaveChangesAsync();

        var page = new ExercisesModel(context)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Name = "Goblet squat",
                Description = "Hold one dumbbell at the chest.",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 3,
                TargetType = "reps",
                TargetValue = 12,
                EquipmentTypeIds = [dumbbell.Id, band.Id]
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        context.ChangeTracker.Clear();
        var saved = await context.Exercises
            .Include(exercise => exercise.RequiredEquipment)
            .ThenInclude(link => link.EquipmentType)
            .SingleAsync();
        Assert.Equal("Goblet squat", saved.Name);
        Assert.Equal("Hold one dumbbell at the chest.", saved.Description);
        Assert.Equal(3, saved.LikeRating);
        Assert.Equal(3, saved.TargetSetCount);
        Assert.Equal(12, saved.TargetReps);
        Assert.Null(saved.TargetDurationSeconds);
        Assert.Equal(0, saved.TotalTimesDone);
        Assert.Null(saved.LastPerformedAtUtc);
        Assert.Equal(["Dumbbell", "Resistance band"], saved.RequiredEquipment
            .Select(link => link.EquipmentType.Name)
            .OrderBy(name => name));
        Assert.Equal("3 × 12 reps", ExercisesModel.FormatTarget(saved));
    }

    [Fact]
    public async Task Save_stores_duration_targets_as_seconds()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var page = new ExercisesModel(context)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Name = "Bike",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 1,
                TargetType = "duration",
                TargetValue = 1200
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        var saved = await context.Exercises.SingleAsync();
        Assert.Null(saved.TargetReps);
        Assert.Equal(1200, saved.TargetDurationSeconds);
        Assert.Equal("1 × 20 min", ExercisesModel.FormatTarget(saved));
    }

    [Fact]
    public async Task Save_rejects_invalid_targets_and_inactive_focus_groups()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        focusGroup.IsDeleted = true;
        await context.SaveChangesAsync();

        var page = new ExercisesModel(context)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Name = "Plank",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 0,
                TargetType = "both",
                TargetValue = 0
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<PageResult>(result);
        Assert.Empty(await context.Exercises.ToListAsync());
        Assert.Contains(page.ModelState["Input.TargetSetCount"]!.Errors, error =>
            error.ErrorMessage == "Enter a set count of at least 1.");
        Assert.Contains(page.ModelState["Input.TargetValue"]!.Errors, error =>
            error.ErrorMessage == "Enter a target value of at least 1.");
        Assert.Contains(page.ModelState["Input.TargetType"]!.Errors, error =>
            error.ErrorMessage == "Choose repetitions or duration.");
        Assert.Contains(page.ModelState["Input.FocusMuscleGroupId"]!.Errors, error =>
            error.ErrorMessage == "Choose an active focus group.");
    }

    [Fact]
    public async Task Save_edits_exercise_without_changing_completion_summary_or_history()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var firstMaterial = new EquipmentType { Name = "Dumbbell" };
        var secondMaterial = new EquipmentType { Name = "Kettlebell" };
        context.EquipmentTypes.AddRange(firstMaterial, secondMaterial);
        var performedAt = new DateTime(2026, 1, 15, 8, 30, 0, DateTimeKind.Utc);
        var exercise = new Exercise
        {
            Name = "Old name",
            FocusMuscleGroup = focusGroup,
            LikeRating = 4,
            TargetSetCount = 3,
            TargetReps = 10,
            TotalTimesDone = 2,
            LastPerformedAtUtc = performedAt
        };
        exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentType = firstMaterial });
        context.Exercises.Add(exercise);
        context.Add(new ExerciseLog
        {
            Exercise = exercise,
            WorkoutSession = new WorkoutSession { PerformedAtUtc = performedAt },
            OrderInSession = 1
        });
        await context.SaveChangesAsync();

        var page = new ExercisesModel(context)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Id = exercise.Id,
                Name = "Updated name",
                FocusMuscleGroupId = focusGroup.Id,
                LikeRating = 5,
                TargetSetCount = 1,
                TargetType = "duration",
                TargetValue = 50,
                EquipmentTypeIds = [secondMaterial.Id]
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        context.ChangeTracker.Clear();
        var saved = await context.Exercises
            .Include(item => item.RequiredEquipment)
            .ThenInclude(link => link.EquipmentType)
            .SingleAsync();
        Assert.Equal("Updated name", saved.Name);
        Assert.Equal(5, saved.LikeRating);
        Assert.Equal(1, saved.TargetSetCount);
        Assert.Equal(50, saved.TargetDurationSeconds);
        Assert.Equal(2, saved.TotalTimesDone);
        Assert.Equal(performedAt, saved.LastPerformedAtUtc);
        Assert.Equal("Kettlebell", saved.RequiredEquipment.Single().EquipmentType.Name);
        Assert.Single(await context.ExerciseLogs.ToListAsync());
    }

    [Fact]
    public async Task Save_keeps_existing_material_association_without_duplicating_it()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var material = new EquipmentType { Name = "Dumbbell" };
        var exercise = new Exercise
        {
            Name = "Curl",
            FocusMuscleGroup = focusGroup,
            LikeRating = 3,
            TargetSetCount = 3,
            TargetReps = 12
        };
        exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentType = material });
        context.Exercises.Add(exercise);
        await context.SaveChangesAsync();

        var page = new ExercisesModel(context)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Id = exercise.Id,
                Name = "Curl",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 3,
                TargetType = "reps",
                TargetValue = 12,
                EquipmentTypeIds = [material.Id]
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Single(await context.Set<ExerciseEquipment>().ToListAsync());
    }

    [Fact]
    public async Task Delete_hides_exercise_and_preserves_workout_history()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var exercise = new Exercise
        {
            Name = "Curl",
            FocusMuscleGroup = focusGroup,
            LikeRating = 3
        };
        context.Add(new ExerciseLog
        {
            Exercise = exercise,
            WorkoutSession = new WorkoutSession { PerformedAtUtc = DateTime.UtcNow },
            OrderInSession = 1
        });
        await context.SaveChangesAsync();

        var result = await new ExercisesModel(context).OnPostDeleteAsync(exercise.Id, null, null);

        Assert.IsType<RedirectToPageResult>(result);
        context.ChangeTracker.Clear();
        Assert.True((await context.Exercises.SingleAsync()).IsDeleted);
        Assert.Single(await context.ExerciseLogs.ToListAsync());
        var page = new ExercisesModel(context);
        await page.OnGetAsync(null, null);
        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task Get_searches_materials_and_sorts_exercises_by_name()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var band = new EquipmentType { Name = "Resistance band" };
        var squat = new Exercise
        {
            Name = "Squat",
            FocusMuscleGroup = focusGroup,
            LikeRating = 4,
            TargetSetCount = 3,
            TargetReps = 10,
            TotalTimesDone = 4,
            LastPerformedAtUtc = DateTime.UtcNow
        };
        squat.RequiredEquipment.Add(new ExerciseEquipment { EquipmentType = band });
        context.Exercises.AddRange(
            squat,
            new Exercise { Name = "Curl", FocusMuscleGroup = focusGroup, LikeRating = 3 },
            new Exercise { Name = "Removed", FocusMuscleGroup = focusGroup, LikeRating = 3, IsDeleted = true });
        await context.SaveChangesAsync();

        var page = new ExercisesModel(context);
        await page.OnGetAsync("resistance", "name_desc");

        var result = Assert.Single(page.Items);
        Assert.Equal("Squat", result.Name);
        Assert.Equal(4, result.TotalTimesDone);
        Assert.Equal("3 × 10 reps", ExercisesModel.FormatTarget(result));
    }

    private static async Task<FocusMuscleGroup> CreateFocusGroupAsync(FitnessDbContext context)
    {
        var focusGroup = new FocusMuscleGroup
        {
            Name = "Quadriceps",
            MuscleGroup = new MuscleGroup { Name = "Legs" }
        };
        context.FocusMuscleGroups.Add(focusGroup);
        await context.SaveChangesAsync();
        return focusGroup;
    }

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
