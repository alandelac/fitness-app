using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Pages;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace FitnessApp.Tests;

public class MaterialsPageTests
{
    [Fact]
    public async Task Delete_marks_material_inactive_and_preserves_workout_history()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var type = new EquipmentType { Name = "Dumbbell" };
        var item = new EquipmentItem
        {
            EquipmentType = type,
            WeightValue = 10,
            WeightUnit = WeightUnit.Pounds
        };
        var log = new ExerciseLog
        {
            Exercise = new Exercise
            {
                Name = "Curl",
                FocusMuscleGroup = new FocusMuscleGroup
                {
                    Name = "Biceps",
                    MuscleGroup = new MuscleGroup { Name = "Arms" }
                },
                LikeRating = 4
            },
            WorkoutSession = new WorkoutSession { PerformedAtUtc = DateTime.UtcNow },
            OrderInSession = 1
        };
        log.EquipmentUsed.Add(new ExerciseLogEquipment { EquipmentItem = item });
        context.Add(log);
        await context.SaveChangesAsync();

        var result = await new MaterialsModel(context).OnPostDeleteAsync(item.Id, null, null);

        Assert.IsType<RedirectToPageResult>(result);
        context.ChangeTracker.Clear();
        var deletedItem = await context.EquipmentItems.SingleAsync(saved => saved.Id == item.Id);
        Assert.True(deletedItem.IsDeleted);
        Assert.Single(await context.Set<ExerciseLogEquipment>().ToListAsync());
        var inventoryPage = new MaterialsModel(context);
        await inventoryPage.OnGetAsync(null, null);
        Assert.Empty(inventoryPage.Items);
    }

    [Fact]
    public async Task Save_allows_duplicate_type_and_variation_details()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var type = new EquipmentType { Name = "Dumbbell" };
        context.EquipmentTypes.Add(type);
        await context.SaveChangesAsync();
        context.EquipmentItems.Add(new EquipmentItem
        {
            EquipmentTypeId = type.Id,
            WeightValue = 10,
            WeightUnit = WeightUnit.Pounds
        });
        await context.SaveChangesAsync();

        var page = new MaterialsModel(context)
        {
            Input = new MaterialsModel.MaterialInput
            {
                EquipmentTypeId = type.Id,
                WeightValue = 10,
                WeightUnit = WeightUnit.Pounds
            }
        };
        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal(2, await context.EquipmentItems.CountAsync(item => !item.IsDeleted));
    }

    [Fact]
    public async Task Save_ignores_validation_errors_from_unposted_type_form()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var type = new EquipmentType { Name = "Dumbbell" };
        context.EquipmentTypes.Add(type);
        await context.SaveChangesAsync();

        var page = new MaterialsModel(context)
        {
            Input = new MaterialsModel.MaterialInput
            {
                EquipmentTypeId = type.Id,
                WeightValue = 15,
                WeightUnit = WeightUnit.Pounds
            }
        };
        page.ModelState.AddModelError("Name", "The Name field is required.");
        page.ModelState.AddModelError("TypeInput", "The TypeInput field is required.");
        page.ModelState.AddModelError("TypeInput.Name", "The Name field is required.");

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        var item = await context.EquipmentItems.SingleAsync();
        Assert.Equal(type.Id, item.EquipmentTypeId);
        Assert.Equal(15, item.WeightValue);
        Assert.Equal(WeightUnit.Pounds, item.WeightUnit);
    }

    [Fact]
    public async Task Get_searches_and_sorts_by_material_type_name()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var bandType = new EquipmentType { Name = "Resistance band" };
        var loopType = new EquipmentType { Name = "Resistance loop" };
        context.EquipmentItems.AddRange(
            new EquipmentItem { EquipmentType = bandType, BandColor = "Blue" },
            new EquipmentItem { EquipmentType = loopType, BandColor = "Red" },
            new EquipmentItem { EquipmentType = loopType, BandColor = "Green", IsDeleted = true });
        await context.SaveChangesAsync();

        var page = new MaterialsModel(context);
        await page.OnGetAsync("resistance", "name_desc");

        Assert.Equal(
            ["Resistance loop", "Resistance band"],
            page.Items.Select(item => item.EquipmentType.Name));
    }

    [Fact]
    public async Task Create_type_saves_only_the_type_name_without_creating_an_item()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var page = new MaterialsModel(context)
        {
            TypeInput = new MaterialsModel.MaterialTypeInput { Name = "Dumbbell" }
        };

        var result = await page.OnPostCreateTypeAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        Assert.Equal("Dumbbell", (await context.EquipmentTypes.SingleAsync()).Name);
        Assert.Empty(await context.EquipmentItems.ToListAsync());
    }

    [Fact]
    public async Task Save_adds_an_unnamed_item_with_variation_details()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var type = new EquipmentType { Name = "Resistance band" };
        context.EquipmentTypes.Add(type);
        await context.SaveChangesAsync();

        var page = new MaterialsModel(context)
        {
            Input = new MaterialsModel.MaterialInput
            {
                EquipmentTypeId = type.Id,
                BandColor = "Purple"
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        var item = await context.EquipmentItems.Include(saved => saved.EquipmentType).SingleAsync();
        Assert.Equal("Resistance band", item.EquipmentType.Name);
        Assert.Equal("Purple", item.BandColor);
        Assert.Null(item.WeightValue);
    }

    [Fact]
    public async Task Migration_preserves_data_while_replacing_exercise_group_relationship()
    {
        using var connection = CreateConnection();
        await using var context = CreateContextWithoutSchema(connection);
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20261201212937_InitialCreate");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO EquipmentTypes (Name, Category, Description) " +
            "VALUES ('Dumbbell', 'Weight', 'Old description')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO EquipmentItems (Name, EquipmentTypeId) " +
            "SELECT '10 lb', Id FROM EquipmentTypes WHERE Name = 'Dumbbell'");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO MuscleGroups (Id, Name) VALUES (10, 'Arms'), (20, 'Legs')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO Exercises (Name, MuscleGroupId, LikeRating) " +
            "SELECT 'Curl', Id, 4 FROM MuscleGroups WHERE Name = 'Arms'");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO Exercises (Name, MuscleGroupId, LikeRating) " +
            "SELECT 'Squat', Id, 5 FROM MuscleGroups WHERE Name = 'Legs'");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO WorkoutSessions (PerformedAtUtc) VALUES ('2026-01-01T00:00:00.0000000Z')");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO ExerciseLogs (WorkoutSessionId, ExerciseId, OrderInSession) " +
            "SELECT (SELECT Id FROM WorkoutSessions), (SELECT Id FROM Exercises), 1");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO ExerciseLogEquipment (ExerciseLogId, EquipmentItemId) " +
            "SELECT (SELECT Id FROM ExerciseLogs), (SELECT Id FROM EquipmentItems)");

        await migrator.MigrateAsync();
        context.ChangeTracker.Clear();

        var migratedItem = await context.EquipmentItems.Include(item => item.EquipmentType).SingleAsync();
        Assert.False(migratedItem.IsDeleted);
        Assert.Equal("Dumbbell", migratedItem.EquipmentType.Name);
        Assert.DoesNotContain("Name", GetColumnNames(connection, "EquipmentItems"));
        Assert.DoesNotContain("Category", GetColumnNames(connection, "EquipmentTypes"));
        Assert.DoesNotContain("Description", GetColumnNames(connection, "EquipmentTypes"));
        var savedUsage = await context.Set<ExerciseLogEquipment>()
            .Include(usage => usage.EquipmentItem)
            .ThenInclude(item => item.EquipmentType)
            .SingleAsync();
        Assert.Equal("Dumbbell", savedUsage.EquipmentItem.EquipmentType.Name);
        var savedExercise = await context.Exercises
            .Where(exercise => exercise.Name == "Curl")
            .Include(exercise => exercise.FocusMuscleGroup)
            .ThenInclude(group => group.MuscleGroup)
            .SingleAsync();
        Assert.Equal("Arms", savedExercise.FocusMuscleGroup.MuscleGroup.Name);
        Assert.Equal("Arms", savedExercise.FocusMuscleGroup.Name);
        Assert.Null(savedExercise.TargetSetCount);
        Assert.Equal(0, savedExercise.TotalTimesDone);
        Assert.Null(savedExercise.LastPerformedAtUtc);
        Assert.False(savedExercise.IsDeleted);
        var migratedExercises = await context.Exercises
            .Include(exercise => exercise.FocusMuscleGroup)
            .ThenInclude(group => group.MuscleGroup)
            .OrderBy(exercise => exercise.Name)
            .ToListAsync();
        Assert.Equal("Legs", migratedExercises[1].FocusMuscleGroup.MuscleGroup.Name);
        Assert.Equal("Legs", migratedExercises[1].FocusMuscleGroup.Name);
        Assert.NotEqual(20, migratedExercises[1].FocusMuscleGroupId);
        Assert.DoesNotContain("MuscleGroupId", GetColumnNames(connection, "Exercises"));
        Assert.Contains("FocusMuscleGroupId", GetColumnNames(connection, "Exercises"));

        await migrator.MigrateAsync("20261201222017_NamelessMaterialItems");
        Assert.Contains("MuscleGroupId", GetColumnNames(connection, "Exercises"));
        Assert.DoesNotContain("FocusMuscleGroupId", GetColumnNames(connection, "Exercises"));
        var downgradedGroups = await context.Database
            .SqlQueryRaw<string>(
                "SELECT MuscleGroups.Name AS Value FROM Exercises " +
                "INNER JOIN MuscleGroups ON MuscleGroups.Id = Exercises.MuscleGroupId " +
                "ORDER BY Exercises.Name")
            .ToListAsync();
        Assert.Equal(["Arms", "Legs"], downgradedGroups);
    }

    private static HashSet<string> GetColumnNames(SqliteConnection connection, string tableName)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info('{tableName}')";
        using var reader = command.ExecuteReader();
        var columnNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            columnNames.Add(reader.GetString(1));
        }

        return columnNames;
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
