using System.Text.Json;
using System.Diagnostics.CodeAnalysis;
using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Pages;
using FitnessApp.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FitnessApp.Tests;

public class WorkoutPageTests
{
    [Fact]
    public void Session_configuration_uses_workout_safe_defaults_and_rejects_invalid_values()
    {
        var configuration = new ConfigurationBuilder().Build();
        Assert.Equal(
            TimeSpan.FromMinutes(SessionConfiguration.DefaultIdleTimeoutMinutes),
            SessionConfiguration.GetIdleTimeout(configuration));

        configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Session:IdleTimeoutMinutes"] = "90"
            })
            .Build();
        Assert.Equal(TimeSpan.FromMinutes(90), SessionConfiguration.GetIdleTimeout(configuration));

        configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Session:IdleTimeoutMinutes"] = "0"
            })
            .Build();
        Assert.Throws<InvalidOperationException>(() =>
            SessionConfiguration.GetIdleTimeout(configuration));
    }

    [Fact]
    public void Workout_setup_renders_all_muscle_group_master_checkbox()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FitnessApp.csproj")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var markup = File.ReadAllText(Path.Combine(directory.FullName, "Pages", "Workout.cshtml"));

        Assert.Contains("general-group-all-checkbox", markup);
        Assert.Contains("id=\"general-all\"", markup);
        Assert.Contains(">All</label>", markup);
        Assert.Contains("allCheckbox?.addEventListener('change'", markup);
        Assert.Contains("generalCheckboxes.forEach(general =>", markup);
        Assert.Contains("focusCheckboxes.forEach(focus =>", markup);
        Assert.Contains("muscle-focus-section", markup);
        Assert.Contains("muscle-group-dot", markup);
        Assert.Contains("--muscle-group-color", markup);
    }

    [Fact]
    public void Active_workout_renders_mark_all_done_button_and_script()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FitnessApp.csproj")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var markup = File.ReadAllText(Path.Combine(directory.FullName, "Pages", "Workout.cshtml"));

        Assert.Contains("active-exercise-done-checkbox", markup);
        Assert.Contains("id=\"markAllExercisesDone\"", markup);
        Assert.Contains("type=\"button\"", markup);
        Assert.Contains("Mark all done", markup);
        Assert.Contains("markAllDoneButton?.addEventListener('click'", markup);
        Assert.Contains("checkbox.checked = true;", markup);
    }

    [Fact]
    public async Task OnGet_orders_general_groups_and_focus_groups_alphabetically()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new FitnessDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var legs = new MuscleGroup { Name = "Legs" };
        var arms = new MuscleGroup { Name = "Arms" };
        context.MuscleGroups.AddRange(legs, arms);
        context.FocusMuscleGroups.AddRange(
            new FocusMuscleGroup { Name = "Triceps", MuscleGroup = arms },
            new FocusMuscleGroup { Name = "Calves", MuscleGroup = legs },
            new FocusMuscleGroup { Name = "Biceps", MuscleGroup = arms });
        await context.SaveChangesAsync();

        var httpContext = new DefaultHttpContext { Session = new MemorySession() };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(1)))
        {
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext { HttpContext = httpContext }
        };

        await page.OnGetAsync();

        Assert.Equal(["Arms", "Legs"], page.GeneralGroups.Select(group => group.Name).ToArray());
        Assert.Equal(["Biceps", "Triceps"], page.GeneralGroups[0].FocusGroups.Select(group => group.Name).ToArray());
        Assert.Equal(["Calves"], page.GeneralGroups[1].FocusGroups.Select(group => group.Name).ToArray());
        Assert.Equal(
            ["Biceps", "Triceps", "Calves"],
            page.FocusGroups.Select(group => group.Name).ToArray());
    }

    [Fact]
    public void Group_colors_are_deterministic_and_cycle_through_the_palette()
    {
        var first = WorkoutModel.GetGroupColor(0);
        var ninth = WorkoutModel.GetGroupColor(8);

        Assert.Equal(first, ninth);
        Assert.NotEqual(first, WorkoutModel.GetGroupColor(1));
    }

    [Fact]
    public void Restart_clears_draft_and_active_workout_without_saving()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        using var context = new FitnessDbContext(options);
        context.Database.EnsureCreated();

        var draft = new WorkoutModel.WorkoutDraft { ExerciseCount = 7 };
        var active = new WorkoutModel.ActiveWorkout
        {
            Rows =
            [
                new WorkoutModel.ActiveExerciseRow
                {
                    ExerciseId = 42,
                    Name = "Unfinished exercise",
                    FocusName = "Chest"
                }
            ]
        };
        var session = new MemorySession();
        session.Set("Workout.Draft", JsonSerializer.SerializeToUtf8Bytes(draft));
        session.Set("Workout.Active", JsonSerializer.SerializeToUtf8Bytes(active));
        var httpContext = new DefaultHttpContext { Session = session };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(1)))
        {
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext { HttpContext = httpContext }
        };

        var result = page.OnPostRestart();

        Assert.IsType<RedirectToPageResult>(result);
        Assert.False(session.TryGetValue("Workout.Draft", out _));
        Assert.False(session.TryGetValue("Workout.Active", out _));
        Assert.Empty(context.WorkoutSessions);
        Assert.Empty(context.ExerciseLogs);
    }

    [Fact]
    public async Task OnGet_preserves_draft_and_active_workout_session_state()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new FitnessDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var draft = new WorkoutModel.WorkoutDraft
        {
            ExerciseCount = 7,
            SelectedFocusGroupIds = [10],
            Exercises =
            [
                new WorkoutModel.WorkoutExerciseRow
                {
                    ExerciseId = 42,
                    Name = "Persisted exercise",
                    FocusName = "Chest"
                }
            ]
        };
        var active = new WorkoutModel.ActiveWorkout
        {
            Rows =
            [
                new WorkoutModel.ActiveExerciseRow
                {
                    ExerciseId = 42,
                    Name = "Persisted active exercise",
                    FocusName = "Chest"
                }
            ]
        };
        var session = new MemorySession();
        session.Set("Workout.Draft", JsonSerializer.SerializeToUtf8Bytes(draft));
        session.Set("Workout.Active", JsonSerializer.SerializeToUtf8Bytes(active));
        var httpContext = new DefaultHttpContext { Session = session };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(1)))
        {
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext { HttpContext = httpContext }
        };

        await page.OnGetAsync();

        Assert.NotNull(page.Draft);
        Assert.Equal(7, page.Draft.ExerciseCount);
        Assert.Equal("Persisted exercise", page.Draft.Exercises[0].Name);
        Assert.NotNull(page.Active);
        Assert.Equal("Persisted active exercise", page.Active.Rows[0].Name);
    }

    [Fact]
    public async Task OnGet_loads_probability_and_recommendation_tables()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new FitnessDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var muscle = new MuscleGroup { Name = "Upper" };
        var chest = new FocusMuscleGroup
        {
            Name = "Chest",
            MuscleGroup = muscle
        };
        var back = new FocusMuscleGroup
        {
            Name = "Back",
            MuscleGroup = muscle
        };
        context.Exercises.AddRange(
            new Exercise
            {
                Name = "Push-up",
                FocusMuscleGroup = chest,
                TotalTimesDone = 1,
                LikeRating = 3
            },
            new Exercise
            {
                Name = "Row",
                FocusMuscleGroup = back,
                TotalTimesDone = 0,
                LikeRating = 4
            });
        await context.SaveChangesAsync();

        var httpContext = new DefaultHttpContext { Session = new MemorySession() };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(1)))
        {
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext { HttpContext = httpContext }
        };

        await page.OnGetAsync();

        Assert.Equal(2, page.FocusProbabilities.Count);
        Assert.InRange(page.FocusProbabilities.Sum(row => row.Percentage), 0.9999d, 1.0001d);
        Assert.Equal("Back", page.RecommendedFocusGroups[0].Name);
        Assert.Equal(2, page.TopExercises.Count);
    }

    [Fact]
    public async Task End_with_missing_active_workout_shows_expired_status()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new FitnessDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var httpContext = new DefaultHttpContext { Session = new MemorySession() };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(1)))
        {
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext { HttpContext = httpContext }
        };

        var result = await page.OnPostEndAsync();

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal(
            "The active workout is no longer available. It may have expired or been restarted.",
            page.TempData["WorkoutStatus"]);
        Assert.Empty(context.WorkoutSessions);
        Assert.Empty(context.ExerciseLogs);
    }

    [Fact]
    public async Task End_saves_the_exercise_and_material_display_snapshots()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new FitnessDbContext(options);
        context.Database.EnsureCreated();

        var item = new EquipmentItem
        {
            EquipmentType = new EquipmentType { Name = "Dumbbell" },
            WeightValue = 10,
            WeightUnit = WeightUnit.Pounds
        };
        var band = new EquipmentItem
        {
            EquipmentType = new EquipmentType { Name = "Elastic Band" },
            BandColor = "Purple"
        };
        var exercise = new Exercise
        {
            Name = "Current curl",
            FocusMuscleGroup = new FocusMuscleGroup
            {
                Name = "Current biceps",
                MuscleGroup = new MuscleGroup { Name = "Arms" }
            },
            LikeRating = 4
        };
        exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = item });
        exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = band });
        context.Exercises.Add(exercise);
        await context.SaveChangesAsync();

        var activeWorkout = new WorkoutModel.ActiveWorkout
        {
            Rows =
            [
                new WorkoutModel.ActiveExerciseRow
                {
                    ExerciseId = exercise.Id,
                    Name = "Logged curl",
                    FocusName = "Logged biceps",
                    TargetSetCount = 1,
                    TargetReps = 12,
                    LikeRating = 5,
                    OriginalLikeRating = 4,
                    EquipmentItemIds = [item.Id],
                    OriginalEquipmentItemIds = [item.Id, band.Id]
                }
            ]
        };
        var session = new MemorySession();
        session.Set("Workout.Active", JsonSerializer.SerializeToUtf8Bytes(activeWorkout));
        var httpContext = new DefaultHttpContext { Session = session };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(1)))
        {
            ActiveExercises =
            [
                new WorkoutModel.ActiveExerciseInput { ExerciseId = exercise.Id, Done = true }
            ],
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext
            {
                HttpContext = httpContext
            }
        };

        var result = await page.OnPostEndAsync();

        Assert.IsType<RedirectToPageResult>(result);
        var log = await context.ExerciseLogs
            .Include(saved => saved.EquipmentUsed)
            .SingleAsync();
        Assert.Equal("Logged curl", log.ExerciseNameAtLog);
        Assert.Equal("Logged biceps", log.FocusGroupNameAtLog);
        Assert.Equal(4, log.LikeRatingAtLog);
        Assert.Contains(log.EquipmentUsed, link =>
            link.DisplayNameAtLog == "Dumbbell (10 Pounds)" &&
            link.LoadDescriptionAtLog == "10 Pounds");
        Assert.Contains(log.EquipmentUsed, link =>
            link.DisplayNameAtLog == "Elastic Band (Purple)" &&
            link.LoadDescriptionAtLog == "Purple");
    }

    [Fact]
    public void Workout_setup_renders_materials_filter_between_focus_groups_and_exercise_count()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FitnessApp.csproj")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var markup = File.ReadAllText(Path.Combine(directory.FullName, "Pages", "Workout.cshtml"));

        var focusIndex = markup.IndexOf("<legend class=\"fs-6\">Focus groups</legend>", StringComparison.Ordinal);
        var materialsIndex = markup.IndexOf("<legend class=\"fs-6\">Materials</legend>", StringComparison.Ordinal);
        var countIndex = markup.IndexOf("asp-for=\"Input.ExerciseCount\"", StringComparison.Ordinal);

        Assert.True(focusIndex >= 0);
        Assert.True(materialsIndex > focusIndex);
        Assert.True(countIndex > materialsIndex);
        Assert.Contains("material-type-checkbox", markup);
        Assert.Contains("material-type-all-checkbox", markup);
        Assert.Contains("id=\"material-all\"", markup);
        Assert.Contains("name=\"Input.SelectedEquipmentTypeIds\"", markup);
        Assert.Contains("syncMaterialAllCheckbox", markup);
    }

    [Fact]
    public async Task OnGet_loads_active_equipment_types_alphabetically()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new FitnessDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var kettlebell = new EquipmentType { Name = "Kettlebell" };
        var band = new EquipmentType { Name = "Elastic Band" };
        var deletedOnly = new EquipmentType { Name = "Barbell" };
        context.EquipmentTypes.AddRange(kettlebell, band, deletedOnly);
        context.EquipmentItems.AddRange(
            new EquipmentItem
            {
                EquipmentType = kettlebell,
                WeightValue = 16,
                WeightUnit = WeightUnit.Kilograms
            },
            new EquipmentItem
            {
                EquipmentType = band,
                BandColor = "Green"
            },
            new EquipmentItem
            {
                EquipmentType = deletedOnly,
                WeightValue = 20,
                WeightUnit = WeightUnit.Kilograms,
                IsDeleted = true
            });
        await context.SaveChangesAsync();

        var httpContext = new DefaultHttpContext { Session = new MemorySession() };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(1)))
        {
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext { HttpContext = httpContext }
        };

        await page.OnGetAsync();

        Assert.Equal(["Elastic Band", "Kettlebell"], page.EquipmentTypes.Select(type => type.Name).ToArray());
    }

    [Fact]
    public async Task OnPostGenerate_and_OnPostRegenerate_filter_by_selected_equipment_types()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new FitnessDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var muscle = new MuscleGroup { Name = "Upper" };
        var focus = new FocusMuscleGroup { Name = "Back", MuscleGroup = muscle };
        var bandType = new EquipmentType { Name = "Elastic Band" };
        var dumbbellType = new EquipmentType { Name = "Dumbbell" };
        var greenBand = new EquipmentItem { EquipmentType = bandType, BandColor = "Green" };
        var dumbbell = new EquipmentItem
        {
            EquipmentType = dumbbellType,
            WeightValue = 10,
            WeightUnit = WeightUnit.Pounds
        };

        var bodyweight = new Exercise { Name = "Inverted Row", FocusMuscleGroup = focus };
        var bandRow = new Exercise { Name = "Band Row", FocusMuscleGroup = focus };
        bandRow.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = greenBand });
        var dumbbellRow = new Exercise { Name = "Dumbbell Row", FocusMuscleGroup = focus };
        dumbbellRow.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = dumbbell });

        context.AddRange(muscle, focus, bandType, dumbbellType, greenBand, dumbbell, bodyweight, bandRow, dumbbellRow);
        await context.SaveChangesAsync();

        var session = new MemorySession();
        var httpContext = new DefaultHttpContext { Session = session };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(1)))
        {
            Input = new WorkoutModel.WorkoutInput
            {
                ExerciseCount = 6,
                SelectedFocusGroupIds = [focus.Id],
                SelectedEquipmentTypeIds = [bandType.Id]
            },
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext { HttpContext = httpContext }
        };

        var generateResult = await page.OnPostGenerateAsync();
        Assert.IsType<RedirectToPageResult>(generateResult);

        var draftJson = session.TryGetValue("Workout.Draft", out var draftBytes)
            ? System.Text.Encoding.UTF8.GetString(draftBytes)
            : null;
        Assert.NotNull(draftJson);
        var draft = JsonSerializer.Deserialize<WorkoutModel.WorkoutDraft>(draftJson);
        Assert.NotNull(draft);
        Assert.Equal([bandType.Id], draft.SelectedEquipmentTypeIds);
        Assert.Equal(2, draft.Exercises.Count);
        Assert.DoesNotContain(draft.Exercises, row => row.Name == "Dumbbell Row");

        var regenerateResult = await page.OnPostRegenerateAsync();
        Assert.IsType<RedirectToPageResult>(regenerateResult);
        Assert.True(session.TryGetValue("Workout.Draft", out var regeneratedBytes));
        var regeneratedDraft = JsonSerializer.Deserialize<WorkoutModel.WorkoutDraft>(
            System.Text.Encoding.UTF8.GetString(regeneratedBytes));
        Assert.NotNull(regeneratedDraft);
        Assert.Equal(2, regeneratedDraft.Exercises.Count);
        Assert.DoesNotContain(regeneratedDraft.Exercises, row => row.Name == "Dumbbell Row");

        page.Input = new WorkoutModel.WorkoutInput
        {
            ExerciseCount = 6,
            SelectedFocusGroupIds = [focus.Id],
            SelectedEquipmentTypeIds = null
        };
        await page.OnPostGenerateAsync();
        Assert.True(session.TryGetValue("Workout.Draft", out var noMaterialBytes));
        var noMaterialDraft = JsonSerializer.Deserialize<WorkoutModel.WorkoutDraft>(
            System.Text.Encoding.UTF8.GetString(noMaterialBytes));
        Assert.NotNull(noMaterialDraft);
        Assert.Single(noMaterialDraft.Exercises);
        Assert.Equal("Inverted Row", noMaterialDraft.Exercises[0].Name);
    }

    [Fact]
    public void Workout_view_renders_add_to_workout_controls_after_exercises_table()
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Pages", "Workout.cshtml"));
        var markup = File.ReadAllText(path);

        var tableBodyEndIndex = markup.IndexOf("</tbody>", StringComparison.Ordinal);
        var countInputIndex = markup.IndexOf("id=\"addExerciseCountInput\"", StringComparison.Ordinal);
        var addButtonIndex = markup.IndexOf("id=\"addExercisesToWorkout\"", StringComparison.Ordinal);

        Assert.True(tableBodyEndIndex >= 0);
        Assert.True(countInputIndex > tableBodyEndIndex);
        Assert.True(addButtonIndex > countInputIndex);
        Assert.Contains("name=\"AddExerciseCount\"", markup);
        Assert.Contains("asp-page-handler=\"AddExercises\"", markup);
        Assert.Contains("Add to workout", markup);
        Assert.Contains("checked=\"@row.Done\"", markup);
        Assert.Contains("addExercisesButton?.click()", markup);
    }

    [Fact]
    public async Task OnPostAddExercises_appends_matching_exercises_without_duplicates_and_preserves_edits()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new FitnessDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var arms = new MuscleGroup { Name = "Arms" };
        var biceps = new FocusMuscleGroup { Name = "Biceps", MuscleGroup = arms };
        var triceps = new FocusMuscleGroup { Name = "Triceps", MuscleGroup = arms };

        var dumbbellType = new EquipmentType { Name = "Dumbbell" };
        var bandType = new EquipmentType { Name = "Elastic Band" };
        var dumbbell = new EquipmentItem
        {
            EquipmentType = dumbbellType,
            WeightValue = 15,
            WeightUnit = WeightUnit.Pounds
        };
        var band = new EquipmentItem { EquipmentType = bandType, BandColor = "Red" };

        var dbCurl = new Exercise { Name = "Dumbbell Curl", FocusMuscleGroup = biceps, TargetSetCount = 3, TargetReps = 12 };
        dbCurl.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = dumbbell });
        var hammerCurl = new Exercise { Name = "Hammer Curl", FocusMuscleGroup = biceps, TargetSetCount = 3, TargetReps = 10 };
        hammerCurl.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = dumbbell });
        var bodyweightCurl = new Exercise { Name = "Isometric Hold", FocusMuscleGroup = biceps, TargetSetCount = 2, TargetDurationSeconds = 30 };
        var bandCurl = new Exercise { Name = "Band Curl", FocusMuscleGroup = biceps };
        bandCurl.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = band });
        var tricepExt = new Exercise { Name = "Tricep Extension", FocusMuscleGroup = triceps };
        tricepExt.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = dumbbell });

        context.AddRange(arms, biceps, triceps, dumbbellType, bandType, dumbbell, band,
            dbCurl, hammerCurl, bodyweightCurl, bandCurl, tricepExt);
        await context.SaveChangesAsync();

        var session = new MemorySession();
        var httpContext = new DefaultHttpContext { Session = session };
        var page = new WorkoutModel(context, new WorkoutGenerator(new Random(2)))
        {
            Input = new WorkoutModel.WorkoutInput
            {
                ExerciseCount = 1,
                SelectedFocusGroupIds = [biceps.Id],
                SelectedEquipmentTypeIds = [dumbbellType.Id]
            },
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider()),
            PageContext = new PageContext { HttpContext = httpContext }
        };

        await page.OnPostGenerateAsync();
        await page.OnPostAcceptAsync();

        var initialJson = System.Text.Encoding.UTF8.GetString(session.TryGetValue("Workout.Active", out var initialBytes) ? initialBytes : []);
        var initialActive = JsonSerializer.Deserialize<WorkoutModel.ActiveWorkout>(initialJson)!;
        Assert.Single(initialActive.Rows);
        var firstId = initialActive.Rows[0].ExerciseId;

        page.ActiveExercises =
        [
            new WorkoutModel.ActiveExerciseInput
            {
                ExerciseId = firstId,
                Done = true,
                TargetSetCount = 4,
                TargetReps = 15,
                LikeRating = 5
            }
        ];
        page.AddExerciseCount = 2;

        var result = await page.OnPostAddExercisesAsync();
        Assert.IsType<RedirectToPageResult>(result);

        Assert.True(session.TryGetValue("Workout.Active", out var updatedBytes));
        var updatedActive = JsonSerializer.Deserialize<WorkoutModel.ActiveWorkout>(
            System.Text.Encoding.UTF8.GetString(updatedBytes));
        Assert.NotNull(updatedActive);
        Assert.Equal(3, updatedActive.Rows.Count);
        Assert.Equal(3, updatedActive.Rows.Select(row => row.ExerciseId).Distinct().Count());
        Assert.All(updatedActive.Rows, row => Assert.Equal("Biceps", row.FocusName));
        Assert.DoesNotContain(updatedActive.Rows, row => row.Name == "Band Curl" || row.Name == "Tricep Extension");

        var preservedFirst = updatedActive.Rows.Single(row => row.ExerciseId == firstId);
        Assert.True(preservedFirst.Done);
        Assert.Equal(4, preservedFirst.TargetSetCount);
        Assert.Equal(15, preservedFirst.TargetReps);
        Assert.Equal(5, preservedFirst.LikeRating);

        // Requesting another exercise when the filtered pool is exhausted
        page.ActiveExercises = [];
        page.AddExerciseCount = 1;
        await page.OnPostAddExercisesAsync();

        Assert.Equal("No more exercises are available for the current session.", page.TempData["WorkoutStatus"]);
        Assert.True(session.TryGetValue("Workout.Active", out var finalBytes));
        var finalActive = JsonSerializer.Deserialize<WorkoutModel.ActiveWorkout>(
            System.Text.Encoding.UTF8.GetString(finalBytes));
        Assert.NotNull(finalActive);
        Assert.Equal(3, finalActive.Rows.Count);
    }

    private sealed class MemorySession : ISession
    {
        private readonly Dictionary<string, byte[]> values = [];

        public string Id { get; } = Guid.NewGuid().ToString();

        public bool IsAvailable => true;

        public IEnumerable<string> Keys => values.Keys;

        public void Clear() => values.Clear();

        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Remove(string key) => values.Remove(key);

        public void Set(string key, byte[] value) => values[key] = value;

        public bool TryGetValue(string key, [NotNullWhen(true)] out byte[]? value) =>
            values.TryGetValue(key, out value);
    }

    private sealed class MemoryTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }
}
