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
