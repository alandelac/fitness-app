using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Pages;
using FitnessApp.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Tests;

public class IndexPageTests
{
    [Fact]
    public async Task OnGetAsync_defaults_to_7_days_and_handles_empty_database()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var model = CreateModel(context);

        await model.OnGetAsync();

        Assert.Equal(7, model.SelectedRange);
        Assert.Equal(7, model.DailyCounts.Count);
        Assert.All(model.DailyCounts, item => Assert.Equal(0, item.Count));
        Assert.Equal(0, model.TotalExercises);
        Assert.Equal(0, model.ActiveDaysCount);
        Assert.Equal(0, model.MaxDailyCount);
        Assert.Equal(4, model.YAxisMax);
        Assert.Equal([0, 1, 2, 3, 4], model.YAxisTicks);
        Assert.Null(model.LastWorkout);
        Assert.Null(model.UserName);
    }

    [Fact]
    public async Task OnGetAsync_loads_user_name_when_configured()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        context.UserProfiles.Add(new UserProfile { Name = "Jordan" });
        await context.SaveChangesAsync();

        var model = CreateModel(context);
        await model.OnGetAsync();

        Assert.Equal("Jordan", model.UserName);
    }

    [Fact]
    public async Task LoadChartAsync_aggregates_multiple_sessions_per_day_and_zero_fills_rest_days()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var exercise = CreateExercise(context);

        AddSessionWithExercises(context, new DateTime(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc), exercise, 2);
        AddSessionWithExercises(context, new DateTime(2026, 12, 3, 18, 0, 0, DateTimeKind.Utc), exercise, 3);
        AddSessionWithExercises(context, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc), exercise, 1);
        AddSessionWithExercises(context, new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc), exercise, 4);
        await context.SaveChangesAsync();

        var model = CreateModel(context);
        var today = new DateOnly(2026, 12, 3);

        await model.LoadChartAsync(7, today, TimeZoneInfo.Utc);

        Assert.Equal(7, model.SelectedRange);
        Assert.Equal(7, model.DailyCounts.Count);
        Assert.Equal(new DateOnly(2026, 11, 27), model.DailyCounts[0].Date);
        Assert.Equal(today, model.DailyCounts[^1].Date);
        Assert.Equal(5, model.DailyCounts.Single(d => d.Date == new DateOnly(2026, 12, 3)).Count);
        Assert.Equal(1, model.DailyCounts.Single(d => d.Date == new DateOnly(2026, 12, 1)).Count);
        Assert.Equal(0, model.DailyCounts.Single(d => d.Date == new DateOnly(2026, 12, 2)).Count);
        Assert.Equal(6, model.TotalExercises);
        Assert.Equal(2, model.ActiveDaysCount);
        Assert.Equal(5, model.MaxDailyCount);
        Assert.Equal(8, model.YAxisMax);
        Assert.Equal([0, 2, 4, 6, 8], model.YAxisTicks);
    }

    [Theory]
    [InlineData(30, 30, 4)]
    [InlineData(365, 365, 4)]
    [InlineData(14, 7, 0)]
    [InlineData(-5, 7, 0)]
    public async Task LoadChartAsync_supports_30_and_365_day_ranges_and_falls_back_on_invalid_range(
        int requestedRange,
        int expectedRange,
        int expectedTotal)
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var exercise = CreateExercise(context);

        AddSessionWithExercises(context, new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc), exercise, 4);
        await context.SaveChangesAsync();

        var model = CreateModel(context);
        var today = new DateOnly(2026, 12, 3);

        await model.LoadChartAsync(requestedRange, today, TimeZoneInfo.Utc);

        Assert.Equal(expectedRange, model.SelectedRange);
        Assert.Equal(expectedRange, model.DailyCounts.Count);
        Assert.Equal(expectedTotal, model.TotalExercises);
    }

    [Fact]
    public async Task LoadChartAsync_groups_sessions_using_target_timezone()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var exercise = CreateExercise(context);

        // 2026-12-03 02:00 UTC is 2026-12-02 20:00 in UTC-6
        AddSessionWithExercises(context, new DateTime(2026, 12, 3, 2, 0, 0, DateTimeKind.Utc), exercise, 2);
        await context.SaveChangesAsync();

        var utcMinusSix = TimeZoneInfo.CreateCustomTimeZone("UTC-6", TimeSpan.FromHours(-6), "UTC-6", "UTC-6");
        var model = CreateModel(context);
        var today = new DateOnly(2026, 12, 3);

        await model.LoadChartAsync(7, today, utcMinusSix);

        Assert.Equal(2, model.DailyCounts.Single(d => d.Date == new DateOnly(2026, 12, 2)).Count);
        Assert.Equal(0, model.DailyCounts.Single(d => d.Date == new DateOnly(2026, 12, 3)).Count);
    }

    [Fact]
    public async Task LoadLastWorkoutAsync_selects_most_recent_session_and_converts_timezone()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var legs = new MuscleGroup { Name = "Legs" };
        var quads = new FocusMuscleGroup { Name = "Quads", MuscleGroup = legs };
        var hamstrings = new FocusMuscleGroup { Name = "Hamstrings", MuscleGroup = legs };
        var squat = new Exercise { Name = "Squat", FocusMuscleGroup = quads };
        var lunge = new Exercise { Name = "Lunge", FocusMuscleGroup = quads };
        var rdl = new Exercise { Name = "RDL", FocusMuscleGroup = hamstrings };
        context.Exercises.AddRange(squat, lunge, rdl);

        var olderSession = new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc)
        };
        olderSession.ExerciseLogs.Add(new ExerciseLog
        {
            Exercise = squat,
            ExerciseNameAtLog = squat.Name,
            FocusGroupNameAtLog = "Quads",
            OrderInSession = 1,
            LikeRatingAtLog = 3
        });

        var latestSession = new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 12, 3, 18, 30, 0, DateTimeKind.Utc)
        };
        latestSession.ExerciseLogs.Add(new ExerciseLog
        {
            Exercise = squat,
            ExerciseNameAtLog = squat.Name,
            FocusGroupNameAtLog = "Quads",
            OrderInSession = 1,
            LikeRatingAtLog = 5
        });
        latestSession.ExerciseLogs.Add(new ExerciseLog
        {
            Exercise = lunge,
            ExerciseNameAtLog = lunge.Name,
            FocusGroupNameAtLog = "Quads",
            OrderInSession = 2,
            LikeRatingAtLog = 4
        });
        latestSession.ExerciseLogs.Add(new ExerciseLog
        {
            Exercise = rdl,
            ExerciseNameAtLog = rdl.Name,
            FocusGroupNameAtLog = "Hamstrings",
            OrderInSession = 3,
            LikeRatingAtLog = 4
        });

        context.WorkoutSessions.AddRange(olderSession, latestSession);
        await context.SaveChangesAsync();

        var utcMinusSix = TimeZoneInfo.CreateCustomTimeZone("UTC-6", TimeSpan.FromHours(-6), "UTC-6", "UTC-6");
        var model = CreateModel(context);

        await model.LoadLastWorkoutAsync(utcMinusSix);

        Assert.NotNull(model.LastWorkout);
        Assert.Equal(new DateTime(2026, 12, 3, 18, 30, 0, DateTimeKind.Utc), model.LastWorkout.PerformedAtUtc);
        Assert.Equal(new DateTime(2026, 12, 3, 12, 30, 0), model.LastWorkout.PerformedAtLocal);
        Assert.Equal(3, model.LastWorkout.ExerciseCount);
        Assert.Equal(["Quads", "Hamstrings"], model.LastWorkout.FocusGroups);
    }

    [Fact]
    public async Task LoadLastWorkoutAsync_handles_session_with_no_exercise_logs()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        context.WorkoutSessions.Add(new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc)
        });
        await context.SaveChangesAsync();

        var model = CreateModel(context);

        await model.LoadLastWorkoutAsync(TimeZoneInfo.Utc);

        Assert.NotNull(model.LastWorkout);
        Assert.Equal(0, model.LastWorkout.ExerciseCount);
        Assert.Empty(model.LastWorkout.FocusGroups);
    }

    private static Exercise CreateExercise(FitnessDbContext context)
    {
        var muscleGroup = new MuscleGroup { Name = "Legs" };
        var focusGroup = new FocusMuscleGroup { Name = "Quads", MuscleGroup = muscleGroup };
        var exercise = new Exercise { Name = "Squat", FocusMuscleGroup = focusGroup };
        context.Exercises.Add(exercise);
        return exercise;
    }

    private static void AddSessionWithExercises(
        FitnessDbContext context,
        DateTime performedAtUtc,
        Exercise exercise,
        int exerciseCount)
    {
        var session = new WorkoutSession { PerformedAtUtc = performedAtUtc };
        for (var i = 1; i <= exerciseCount; i++)
        {
            session.ExerciseLogs.Add(new ExerciseLog
            {
                Exercise = exercise,
                ExerciseNameAtLog = exercise.Name,
                FocusGroupNameAtLog = "Quads",
                OrderInSession = i,
                LikeRatingAtLog = 4
            });
        }

        context.WorkoutSessions.Add(session);
    }

    private static IndexModel CreateModel(FitnessDbContext context) =>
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
