using FitnessApp.Data;
using FitnessApp.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Tests;

public class FitnessDbContextTests
{
    [Fact]
    public void Schema_persists_exercise_history_and_reusable_equipment()
    {
        using var connection = CreateConnection();
        using var context = CreateContext(connection);

        var muscleGroup = new MuscleGroup { Name = "Legs" };
        var equipmentType = new EquipmentType { Name = "Dumbbell" };
        var bandType = new EquipmentType { Name = "Resistance band" };
        var exercise = new Exercise
        {
            Name = "Goblet squat",
            MuscleGroup = muscleGroup,
            LikeRating = 4
        };
        exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentType = equipmentType });
        exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentType = bandType });

        var equipmentItem = new EquipmentItem
        {
            EquipmentType = equipmentType,
            WeightValue = 10,
            WeightUnit = WeightUnit.Pounds
        };
        var resistanceBand = new EquipmentItem
        {
            EquipmentType = bandType,
            BandColor = "Purple"
        };
        var workout = new WorkoutSession { PerformedAtUtc = DateTime.UtcNow };
        var exerciseLog = new ExerciseLog
        {
            Exercise = exercise,
            WorkoutSession = workout,
            OrderInSession = 1
        };
        exerciseLog.Sets.Add(new ExerciseSet
        {
            SetNumber = 1,
            Reps = 12,
            WeightValue = 10,
            WeightUnit = WeightUnit.Pounds
        });
        exerciseLog.EquipmentUsed.Add(new ExerciseLogEquipment { EquipmentItem = equipmentItem });
        exerciseLog.EquipmentUsed.Add(new ExerciseLogEquipment { EquipmentItem = resistanceBand });

        context.Add(exerciseLog);
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var savedLog = context.ExerciseLogs
            .Include(log => log.Exercise)
            .ThenInclude(savedExercise => savedExercise.MuscleGroup)
            .Include(log => log.Sets)
            .Include(log => log.EquipmentUsed)
            .ThenInclude(usage => usage.EquipmentItem)
            .ThenInclude(item => item.EquipmentType)
            .Single();

        Assert.Equal("Legs", savedLog.Exercise.MuscleGroup.Name);
        Assert.Equal(12, savedLog.Sets.Single().Reps);
        Assert.Equal(WeightUnit.Pounds, savedLog.Sets.Single().WeightUnit);
        Assert.Contains(savedLog.EquipmentUsed, usage =>
            usage.EquipmentItem.EquipmentType.Name == "Dumbbell" &&
            usage.EquipmentItem.WeightValue == 10);
        Assert.Contains(savedLog.EquipmentUsed, usage =>
            usage.EquipmentItem.EquipmentType.Name == "Resistance band" &&
            usage.EquipmentItem.BandColor == "Purple");
    }

    [Fact]
    public void Schema_rejects_ratings_outside_one_to_five()
    {
        using var connection = CreateConnection();
        using var context = CreateContext(connection);
        var muscleGroup = new MuscleGroup { Name = "Arms" };
        context.Add(muscleGroup);
        context.SaveChanges();

        context.Add(new Exercise
        {
            Name = "Invalid rating",
            MuscleGroupId = muscleGroup.Id,
            LikeRating = 6
        });

        Assert.Throws<DbUpdateException>(() => context.SaveChanges());
    }

    [Fact]
    public void Schema_requires_a_unit_for_equipment_weight()
    {
        using var connection = CreateConnection();
        using var context = CreateContext(connection);
        var equipmentType = new EquipmentType { Name = "Barbell" };
        context.Add(equipmentType);
        context.SaveChanges();

        context.Add(new EquipmentItem
        {
            EquipmentTypeId = equipmentType.Id,
            WeightValue = 20
        });

        Assert.Throws<DbUpdateException>(() => context.SaveChanges());
    }

    [Fact]
    public void Schema_requires_a_metric_for_each_set()
    {
        using var connection = CreateConnection();
        using var context = CreateContext(connection);
        var muscleGroup = new MuscleGroup { Name = "Core" };
        var exercise = new Exercise
        {
            Name = "Plank",
            MuscleGroup = muscleGroup,
            LikeRating = 5
        };
        var log = new ExerciseLog
        {
            Exercise = exercise,
            WorkoutSession = new WorkoutSession { PerformedAtUtc = DateTime.UtcNow },
            OrderInSession = 1
        };
        log.Sets.Add(new ExerciseSet { SetNumber = 1 });
        context.Add(log);

        Assert.Throws<DbUpdateException>(() => context.SaveChanges());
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
