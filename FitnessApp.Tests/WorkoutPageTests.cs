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

namespace FitnessApp.Tests;

public class WorkoutPageTests
{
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
