using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Pages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Tests;

public class StatisticsPageTests
{
    [Fact]
    public async Task Get_calculates_highlights_rankings_and_recent_sessions()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focus = new FocusMuscleGroup
        {
            Name = "Biceps",
            MuscleGroup = new MuscleGroup { Name = "Arms" }
        };
        var mostExercise = new Exercise { Name = "Renamed curl", FocusMuscleGroup = focus };
        var leastExercise = new Exercise { Name = "Zeroth press", FocusMuscleGroup = focus };
        var deletedExercise = new Exercise
        {
            Name = "Deleted squat",
            FocusMuscleGroup = focus,
            IsDeleted = true
        };
        var newest = new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc)
        };
        var oldest = new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 11, 3, 10, 0, 0, DateTimeKind.Utc)
        };

        var curlOne = CreateLog(newest, mostExercise, 1, "Curl snapshot", "Old biceps");
        curlOne.Sets.Add(new ExerciseSet { SetNumber = 1, Reps = 10 });
        curlOne.Sets.Add(new ExerciseSet { SetNumber = 2, Reps = 10 });
        var curlTwo = CreateLog(oldest, mostExercise, 1, "Curl snapshot", "Old biceps");
        curlTwo.Sets.Add(new ExerciseSet { SetNumber = 1, Reps = 8 });
        var deletedLog = CreateLog(oldest, deletedExercise, 2, "Old squat snapshot", "Legs");
        deletedLog.Sets.Add(new ExerciseSet { SetNumber = 1, Reps = 5 });
        context.AddRange(newest, oldest, mostExercise, leastExercise, deletedExercise);
        await context.SaveChangesAsync();

        var page = new StatisticsModel(context);
        await page.OnGetAsync();

        Assert.Equal(2, page.TotalWorkouts);
        Assert.Equal(3, page.TotalExerciseCompletions);
        Assert.Equal(2, page.UniqueExercises);
        Assert.Equal(2, page.ActiveTrainingDays);
        Assert.Equal("Curl snapshot", page.MostPerformedExercise?.Name);
        Assert.Equal(2, page.MostPerformedExercise?.Count);
        Assert.Equal("Zeroth press", page.LeastPerformedExercise?.Name);
        Assert.Equal(0, page.LeastPerformedExercise?.Count);
        Assert.Equal(
            ["Curl snapshot", "Old squat snapshot"],
            page.ExerciseLeaderboard.Select(item => item.Name));
        Assert.Equal(2, page.ExerciseLeaderboard[0].Count);
        Assert.Equal(
            ["Old biceps", "Legs"],
            page.FocusGroupDistribution.Select(item => item.Name));
        Assert.Equal(2, page.FocusGroupDistribution[0].Count);
        Assert.Equal(2, page.FocusGroupSlices.Count);
        Assert.Equal("Old biceps", page.FocusGroupSlices[0].Name);
        Assert.Equal(2, page.FocusGroupSlices[0].Count);
        Assert.Equal(200.0 / 3.0, page.FocusGroupSlices[0].Percentage, 6);
        Assert.False(page.FocusGroupSlices[0].IsFullCircle);
        Assert.StartsWith("M 100 100 L ", page.FocusGroupSlices[0].PathData);
        Assert.Equal("Legs", page.FocusGroupSlices[1].Name);
        Assert.Equal(1, page.FocusGroupSlices[1].Count);
        Assert.Equal(100.0 / 3.0, page.FocusGroupSlices[1].Percentage, 6);
        Assert.Equal(100.0, page.FocusGroupSlices.Sum(slice => slice.Percentage), 6);
        Assert.Equal(12, page.MonthlyActivity[0].Month.Month);
        Assert.Equal(1, page.MonthlyActivity[0].WorkoutCount);
        Assert.Equal(11, page.MonthlyActivity[1].Month.Month);
        Assert.Equal(1, page.MonthlyActivity[1].WorkoutCount);
        Assert.Equal(2, page.RecentSessions.Count);
        Assert.Equal(newest.Id, page.RecentSessions[0].Id);
        Assert.Equal(1, page.RecentSessions[0].ExerciseCount);
        Assert.Equal(2, page.RecentSessions[0].SetCount);
        Assert.Equal(2, page.RecentSessions[1].ExerciseCount);
        Assert.Equal(2, page.RecentSessions[1].SetCount);
    }

    [Fact]
    public async Task Get_returns_empty_states()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);

        var page = new StatisticsModel(context);
        await page.OnGetAsync();

        Assert.Equal(0, page.TotalWorkouts);
        Assert.Equal(0, page.TotalExerciseCompletions);
        Assert.Equal(0, page.UniqueExercises);
        Assert.Equal(0, page.ActiveTrainingDays);
        Assert.Null(page.MostPerformedExercise);
        Assert.Null(page.LeastPerformedExercise);
        Assert.Empty(page.ExerciseLeaderboard);
        Assert.Empty(page.FocusGroupDistribution);
        Assert.Empty(page.FocusGroupSlices);
        Assert.Empty(page.MonthlyActivity);
        Assert.Empty(page.RecentSessions);
    }

    [Fact]
    public async Task Get_orders_most_and_least_ties_by_name()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focus = new FocusMuscleGroup
        {
            Name = "General",
            MuscleGroup = new MuscleGroup { Name = "Upper" }
        };
        var beta = new Exercise { Name = "Beta", FocusMuscleGroup = focus };
        var alpha = new Exercise { Name = "Alpha", FocusMuscleGroup = focus };
        var session = new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc)
        };
        session.ExerciseLogs.Add(CreateLog(session, beta, 1, "Beta", "General"));
        session.ExerciseLogs.Add(CreateLog(session, alpha, 2, "Alpha", "General"));
        context.WorkoutSessions.Add(session);
        await context.SaveChangesAsync();

        var page = new StatisticsModel(context);
        await page.OnGetAsync();

        Assert.Equal("Alpha", page.MostPerformedExercise?.Name);
        Assert.Equal("Alpha", page.LeastPerformedExercise?.Name);
    }

    [Fact]
    public void BuildFocusGroupSlices_calculates_exact_percentages_including_issue_example()
    {
        var distribution = new List<StatisticsModel.RankedItem>
        {
            new("Legs", 250),
            new("Chest", 200),
            new("Biceps", 50)
        };

        var slices = StatisticsModel.BuildFocusGroupSlices(distribution, 500);

        Assert.Equal(3, slices.Count);
        Assert.Equal(50.0, slices[0].Percentage, 6);
        Assert.Equal(40.0, slices[1].Percentage, 6);
        Assert.Equal(10.0, slices[2].Percentage, 6);
        Assert.All(slices, slice =>
        {
            Assert.False(slice.IsFullCircle);
            Assert.NotEmpty(slice.PathData);
            Assert.StartsWith("#", slice.Color);
        });
    }

    [Fact]
    public void BuildFocusGroupSlices_marks_single_group_as_full_circle()
    {
        var distribution = new List<StatisticsModel.RankedItem>
        {
            new("Biceps", 12)
        };

        var slices = StatisticsModel.BuildFocusGroupSlices(distribution, 12);

        var slice = Assert.Single(slices);
        Assert.Equal(100.0, slice.Percentage, 6);
        Assert.True(slice.IsFullCircle);
        Assert.Empty(slice.PathData);
    }

    [Fact]
    public void BuildFocusGroupSlices_returns_empty_for_zero_total_or_empty_input()
    {
        Assert.Empty(StatisticsModel.BuildFocusGroupSlices([], 0));
        Assert.Empty(StatisticsModel.BuildFocusGroupSlices([new("Biceps", 1)], 0));
    }

    [Fact]
    public async Task Get_includes_all_focus_groups_without_truncating_and_maps_blank_to_unspecified()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focus = new FocusMuscleGroup
        {
            Name = "General",
            MuscleGroup = new MuscleGroup { Name = "Full Body" }
        };
        var exercise = new Exercise { Name = "Movement", FocusMuscleGroup = focus };
        var session = new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc)
        };

        for (var i = 1; i <= 12; i++)
        {
            session.ExerciseLogs.Add(CreateLog(session, exercise, i, $"Ex {i}", $"Group {i:00}"));
        }

        session.ExerciseLogs.Add(CreateLog(session, exercise, 13, "Ex 13", "   "));
        context.WorkoutSessions.Add(session);
        await context.SaveChangesAsync();

        var page = new StatisticsModel(context);
        await page.OnGetAsync();

        Assert.Equal(13, page.FocusGroupDistribution.Count);
        Assert.Equal(13, page.FocusGroupSlices.Count);
        Assert.Contains(page.FocusGroupSlices, slice => slice.Name == "Unspecified");
        Assert.Equal(100.0, page.FocusGroupSlices.Sum(slice => slice.Percentage), 6);
        Assert.Equal(page.FocusGroupSlices[0].Color, page.FocusGroupSlices[12].Color);
    }

    private static ExerciseLog CreateLog(
        WorkoutSession session,
        Exercise exercise,
        int order,
        string exerciseName,
        string focusName)
    {
        var log = new ExerciseLog
        {
            WorkoutSession = session,
            Exercise = exercise,
            ExerciseNameAtLog = exerciseName,
            FocusGroupNameAtLog = focusName,
            OrderInSession = order
        };
        session.ExerciseLogs.Add(log);
        return log;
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
