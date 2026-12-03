using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Pages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace FitnessApp.Tests;

public class HistoryPageTests
{
    [Fact]
    public async Task Get_orders_history_and_loads_logged_snapshots_and_set_values()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focus = new FocusMuscleGroup
        {
            Name = "Current focus",
            MuscleGroup = new MuscleGroup { Name = "Arms" }
        };
        var equipmentType = new EquipmentType { Name = "Current dumbbell" };
        var equipmentItem = new EquipmentItem
        {
            EquipmentType = equipmentType,
            WeightValue = 15,
            WeightUnit = WeightUnit.Kilograms
        };
        var bandItem = new EquipmentItem
        {
            EquipmentType = new EquipmentType { Name = "Elastic band" },
            BandColor = "Purple"
        };
        var firstExercise = new Exercise { Name = "Current curl", FocusMuscleGroup = focus };
        var secondExercise = new Exercise { Name = "Current press", FocusMuscleGroup = focus };
        var newestSession = new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc)
        };
        var oldestSession = new WorkoutSession
        {
            PerformedAtUtc = new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc)
        };
        var secondLog = CreateLog(newestSession, secondExercise, 2, "Old press", "Old focus", 4);
        secondLog.Sets.Add(new ExerciseSet { SetNumber = 2, Reps = 8, WeightValue = 20, WeightUnit = WeightUnit.Pounds });
        secondLog.Sets.Add(new ExerciseSet { SetNumber = 1, DurationSeconds = 30 });
        var firstLog = CreateLog(newestSession, firstExercise, 1, "Old curl", "Old focus", 5);
        firstLog.EquipmentUsed.Add(new ExerciseLogEquipment
        {
            EquipmentItem = equipmentItem,
            DisplayNameAtLog = "Dumbbell (10 Pounds)",
            LoadDescriptionAtLog = "10 Pounds"
        });
        firstLog.EquipmentUsed.Add(new ExerciseLogEquipment
        {
            EquipmentItem = bandItem,
            DisplayNameAtLog = "Elastic band (Purple)",
            LoadDescriptionAtLog = "Purple"
        });
        firstLog.Sets.Add(new ExerciseSet { SetNumber = 1, Reps = 12 });
        firstLog.Sets.Add(new ExerciseSet { SetNumber = 2, Reps = 12 });
        firstLog.Sets.Add(new ExerciseSet { SetNumber = 3, Reps = 12 });
        var olderLog = CreateLog(oldestSession, firstExercise, 1, "Older curl", "Older focus", 3);
        olderLog.Sets.Add(new ExerciseSet { SetNumber = 1, Reps = 10 });
        context.WorkoutSessions.AddRange(newestSession, oldestSession);
        await context.SaveChangesAsync();

        firstExercise.Name = "Renamed curl";
        secondExercise.Name = "Renamed press";
        focus.Name = "Renamed focus";
        equipmentType.Name = "Renamed dumbbell";
        equipmentItem.WeightValue = 25;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var page = new HistoryModel(context);
        await page.OnGetAsync();

        Assert.Equal(2, page.Sessions.Count);
        Assert.Equal(newestSession.PerformedAtUtc, page.Sessions[0].PerformedAtUtc);
        Assert.Equal(oldestSession.PerformedAtUtc, page.Sessions[1].PerformedAtUtc);
        var logs = page.Sessions[0].ExerciseLogs.ToArray();
        Assert.Equal(["Old curl", "Old press"], logs.Select(log => log.ExerciseNameAtLog));
        Assert.All(logs, log => Assert.Equal("Old focus", log.FocusGroupNameAtLog));
        Assert.Equal(5, logs[0].LikeRatingAtLog);
        Assert.Contains(logs[0].EquipmentUsed, link =>
            link.DisplayNameAtLog == "Dumbbell (10 Pounds)" &&
            link.LoadDescriptionAtLog == "10 Pounds");
        Assert.Contains(logs[0].EquipmentUsed, link =>
            link.DisplayNameAtLog == "Elastic band (Purple)" &&
            link.LoadDescriptionAtLog == "Purple");
        var repeatedSetSummary = Assert.Single(HistoryModel.SummarizeSets(logs[0].Sets));
        Assert.Equal(3, repeatedSetSummary.SetCount);
        Assert.Equal(12, repeatedSetSummary.Reps);
        var sets = logs[1].Sets.ToArray();
        Assert.Equal([1, 2], sets.Select(set => set.SetNumber));
        Assert.Equal(30, sets[0].DurationSeconds);
        Assert.Equal(8, sets[1].Reps);
        Assert.Equal(20, sets[1].WeightValue);
        Assert.Equal(WeightUnit.Pounds, sets[1].WeightUnit);
        var differingSetSummaries = HistoryModel.SummarizeSets(logs[1].Sets);
        Assert.Equal(2, differingSetSummaries.Count);
        Assert.Equal(30, differingSetSummaries[0].DurationSeconds);
        Assert.Equal(8, differingSetSummaries[1].Reps);
    }

    [Fact]
    public async Task Get_returns_no_sessions_for_empty_history()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);

        var page = new HistoryModel(context);
        await page.OnGetAsync();

        Assert.Empty(page.Sessions);
    }

    [Fact]
    public async Task Migration_backfills_history_display_snapshots_for_existing_logs()
    {
        using var connection = CreateConnection();
        await using var context = CreateContextWithoutSchema(connection);
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261203175340_WorkoutExerciseLogRatingSnapshot");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO MuscleGroups (Name) VALUES ('Arms')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO FocusMuscleGroups (Name, MuscleGroupId, IsDeleted) VALUES ('Biceps', 1, 0)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO EquipmentTypes (Name) VALUES ('Dumbbell')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO EquipmentTypes (Name) VALUES ('Elastic Band')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO EquipmentItems (EquipmentTypeId, WeightValue, WeightUnit, IsDeleted) " +
            "VALUES (1, 10, 'Pounds', 0)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO EquipmentItems (EquipmentTypeId, BandColor, IsDeleted) VALUES (2, 'Purple', 0)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO Exercises (Name, FocusMuscleGroupId, LikeRating, TotalTimesDone, IsDeleted) " +
            "VALUES ('Curl', 1, 4, 0, 0)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO WorkoutSessions (PerformedAtUtc) VALUES ('2026-01-01T00:00:00.0000000Z')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO ExerciseLogs (WorkoutSessionId, ExerciseId, OrderInSession) VALUES (1, 1, 1)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO ExerciseLogEquipment (ExerciseLogId, EquipmentItemId) VALUES (1, 1)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO ExerciseLogEquipment (ExerciseLogId, EquipmentItemId) VALUES (1, 2)");

        await migrator.MigrateAsync();
        context.ChangeTracker.Clear();

        var log = await context.ExerciseLogs
            .Include(item => item.EquipmentUsed)
            .SingleAsync();
        Assert.Equal("Curl", log.ExerciseNameAtLog);
        Assert.Equal("Biceps", log.FocusGroupNameAtLog);
        Assert.Contains(log.EquipmentUsed, link =>
            link.DisplayNameAtLog == "Dumbbell (10 Pounds)" &&
            link.LoadDescriptionAtLog == "10 Pounds");
        Assert.Contains(log.EquipmentUsed, link =>
            link.DisplayNameAtLog == "Elastic Band (Purple)" &&
            link.LoadDescriptionAtLog == "Purple");
    }

    private static ExerciseLog CreateLog(
        WorkoutSession session,
        Exercise exercise,
        int order,
        string exerciseName,
        string focusName,
        int rating)
    {
        var log = new ExerciseLog
        {
            WorkoutSession = session,
            Exercise = exercise,
            ExerciseNameAtLog = exerciseName,
            FocusGroupNameAtLog = focusName,
            OrderInSession = order,
            LikeRatingAtLog = rating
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
        var context = CreateContextWithoutSchema(connection);
        context.Database.EnsureCreated();
        return context;
    }

    private static FitnessDbContext CreateContextWithoutSchema(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<FitnessDbContext>()
            .UseSqlite(connection)
            .Options;
        return new FitnessDbContext(options);
    }
}
