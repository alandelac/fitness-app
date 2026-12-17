using FitnessApp.Models;
using FitnessApp.Services;

namespace FitnessApp.Tests;

public class WorkoutGeneratorTests
{
    [Fact]
    public void Generate_excludes_same_day_and_duplicate_exercises()
    {
        var muscle = new MuscleGroup { Id = 1, Name = "Upper" };
        var focus = new FocusMuscleGroup
        {
            Id = 10,
            Name = "Chest",
            MuscleGroupId = muscle.Id,
            MuscleGroup = muscle
        };
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        var exercises = new[]
        {
            CreateExercise(1, focus, "Push-up", 0, now),
            CreateExercise(2, focus, "Bench press", 4, now.AddDays(-10))
        };

        var generated = new WorkoutGenerator(new Random(42)).Generate(
            exercises,
            [focus],
            [focus.Id],
            6,
            now);

        Assert.Single(generated);
        Assert.Equal(2, generated[0].Id);
    }

    [Fact]
    public void Generate_reaches_small_pool_without_duplicates()
    {
        var muscle = new MuscleGroup { Id = 1, Name = "Full body" };
        var focus = new FocusMuscleGroup
        {
            Id = 10,
            Name = "Legs",
            MuscleGroupId = muscle.Id,
            MuscleGroup = muscle
        };
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        var exercises = new[]
        {
            CreateExercise(1, focus, "Squat", 2, now.AddDays(-20)),
            CreateExercise(2, focus, "Lunge", 1, now.AddDays(-30)),
            CreateExercise(3, focus, "Leg curl", 5, now.AddDays(-5))
        };

        var generated = new WorkoutGenerator(new Random(7)).Generate(
            exercises,
            [focus],
            [focus.Id],
            6,
            now);

        Assert.Equal(3, generated.Count);
        Assert.Equal(3, generated.Select(exercise => exercise.Id).Distinct().Count());
    }

    [Fact]
    public void Less_performed_exercise_has_more_weight()
    {
        var muscle = new MuscleGroup { Id = 1, Name = "Upper" };
        var focus = new FocusMuscleGroup
        {
            Id = 10,
            Name = "Back",
            MuscleGroupId = muscle.Id,
            MuscleGroup = muscle
        };
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        var rare = CreateExercise(1, focus, "Row", 0, null, 5);
        var frequent = CreateExercise(2, focus, "Pulldown", 100, null, 1);

        Assert.True(
            WorkoutGenerator.GetExerciseWeight(rare, now) >
            WorkoutGenerator.GetExerciseWeight(frequent, now));
    }

    [Fact]
    public void Probabilities_normalize_focus_and_exact_exercise_selection()
    {
        var muscle = new MuscleGroup { Id = 1, Name = "Full body" };
        var chest = new FocusMuscleGroup
        {
            Id = 10,
            Name = "Chest",
            MuscleGroupId = muscle.Id,
            MuscleGroup = muscle
        };
        var back = new FocusMuscleGroup
        {
            Id = 11,
            Name = "Back",
            MuscleGroupId = muscle.Id,
            MuscleGroup = muscle
        };
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        var exercises = new[]
        {
            CreateExercise(1, chest, "Push-up", 0, null),
            CreateExercise(2, chest, "Bench press", 4, now.AddDays(-10)),
            CreateExercise(3, back, "Row", 1, null)
        };

        var probabilities = new WorkoutGenerator(new Random(1))
            .CalculateFocusProbabilities(exercises, [chest, back], now);

        Assert.Equal(2, probabilities.Count);
        Assert.InRange(probabilities.Sum(row => row.Percentage), 0.9999d, 1.0001d);
        Assert.All(probabilities, row =>
            Assert.InRange(row.Exercises.Sum(exercise => exercise.Percentage), 0d, row.Percentage + 0.0001d));
        Assert.All(probabilities, row =>
            Assert.All(row.Exercises, exercise =>
                Assert.InRange(exercise.Percentage, 0d, 1d)));
    }

    [Fact]
    public void Rankings_exclude_same_day_and_deleted_exercises()
    {
        var muscle = new MuscleGroup { Id = 1, Name = "Upper" };
        var chest = new FocusMuscleGroup
        {
            Id = 10,
            Name = "Chest",
            MuscleGroupId = muscle.Id,
            MuscleGroup = muscle
        };
        var back = new FocusMuscleGroup
        {
            Id = 11,
            Name = "Back",
            MuscleGroupId = muscle.Id,
            MuscleGroup = muscle
        };
        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        var exercises = new[]
        {
            CreateExercise(1, chest, "Push-up", 0, null),
            CreateExercise(2, chest, "Bench press", 5, now),
            CreateExercise(3, back, "Row", 2, now.AddDays(-10)),
            new Exercise
            {
                Id = 4,
                Name = "Deleted pull",
                FocusMuscleGroupId = back.Id,
                FocusMuscleGroup = back,
                IsDeleted = true
            }
        };

        var generator = new WorkoutGenerator(new Random(1));
        var probabilities = generator.CalculateFocusProbabilities(exercises, [chest, back], now);
        var top = generator.CalculateTopExercises(exercises, [chest, back], now, 6);
        var recommended = generator.CalculateRecommendedFocusGroups(exercises, [chest, back], now, 3);

        Assert.DoesNotContain(probabilities.SelectMany(row => row.Exercises),
            exercise => exercise.Name == "Bench press");
        Assert.DoesNotContain(top, exercise => exercise.Name is "Bench press" or "Deleted pull");
        Assert.Equal(2, top.Count);
        Assert.Equal(2, recommended.Count);
        Assert.Equal("Chest", recommended[0].Name);
    }

    [Fact]
    public void Generate_filters_by_equipment_type_and_always_includes_no_material_exercises()
    {
        var muscle = new MuscleGroup { Id = 1, Name = "Upper" };
        var focus = new FocusMuscleGroup
        {
            Id = 10,
            Name = "Back",
            MuscleGroupId = muscle.Id,
            MuscleGroup = muscle
        };
        var bandType = new EquipmentType { Id = 100, Name = "Elastic Band" };
        var dumbbellType = new EquipmentType { Id = 101, Name = "Dumbbell" };
        var greenBand = new EquipmentItem
        {
            Id = 1000,
            EquipmentTypeId = bandType.Id,
            EquipmentType = bandType,
            BandColor = "Green"
        };
        var blueBand = new EquipmentItem
        {
            Id = 1001,
            EquipmentTypeId = bandType.Id,
            EquipmentType = bandType,
            BandColor = "Blue"
        };
        var dumbbell = new EquipmentItem
        {
            Id = 1002,
            EquipmentTypeId = dumbbellType.Id,
            EquipmentType = dumbbellType,
            WeightValue = 10,
            WeightUnit = WeightUnit.Kilograms
        };

        var now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
        var bodyweight = CreateExercise(1, focus, "Bodyweight Row", 0, null);
        var bandExercise = CreateExercise(2, focus, "Band Pull", 0, null);
        bandExercise.RequiredEquipment.Add(new ExerciseEquipment
        {
            ExerciseId = bandExercise.Id,
            EquipmentItemId = greenBand.Id,
            EquipmentItem = greenBand
        });
        var dumbbellExercise = CreateExercise(3, focus, "Dumbbell Row", 0, null);
        dumbbellExercise.RequiredEquipment.Add(new ExerciseEquipment
        {
            ExerciseId = dumbbellExercise.Id,
            EquipmentItemId = dumbbell.Id,
            EquipmentItem = dumbbell
        });
        var comboExercise = CreateExercise(4, focus, "Combo Row", 0, null);
        comboExercise.RequiredEquipment.Add(new ExerciseEquipment
        {
            ExerciseId = comboExercise.Id,
            EquipmentItemId = blueBand.Id,
            EquipmentItem = blueBand
        });
        comboExercise.RequiredEquipment.Add(new ExerciseEquipment
        {
            ExerciseId = comboExercise.Id,
            EquipmentItemId = dumbbell.Id,
            EquipmentItem = dumbbell
        });

        var exercises = new[] { bodyweight, bandExercise, dumbbellExercise, comboExercise };
        var generator = new WorkoutGenerator(new Random(5));

        var bandOnly = generator.Generate(
            exercises,
            [focus],
            [focus.Id],
            6,
            now,
            [bandType.Id]);

        Assert.Equal(2, bandOnly.Count);
        Assert.Contains(bandOnly, item => item.Id == bodyweight.Id);
        Assert.Contains(bandOnly, item => item.Id == bandExercise.Id);
        Assert.DoesNotContain(bandOnly, item => item.Id == dumbbellExercise.Id);
        Assert.DoesNotContain(bandOnly, item => item.Id == comboExercise.Id);

        var noMaterials = generator.Generate(
            exercises,
            [focus],
            [focus.Id],
            6,
            now,
            []);

        Assert.Single(noMaterials);
        Assert.Equal(bodyweight.Id, noMaterials[0].Id);
    }

    [Fact]
    public void Generate_excludes_already_selected_exercise_ids()
    {
        var group = new MuscleGroup { Id = 1, Name = "Arms" };
        var focus = new FocusMuscleGroup { Id = 10, Name = "Biceps", MuscleGroupId = 1, MuscleGroup = group };
        var first = CreateExercise(1, focus, "Curl 1", 0, null);
        var second = CreateExercise(2, focus, "Curl 2", 0, null);
        var third = CreateExercise(3, focus, "Curl 3", 0, null);
        var generator = new WorkoutGenerator(new Random(7));

        var result = generator.Generate(
            [first, second, third],
            [focus],
            [focus.Id],
            5,
            new DateTime(2026, 4, 15, 12, 0, 0, DateTimeKind.Utc),
            excludedExerciseIds: new HashSet<int> { first.Id, third.Id });

        Assert.Single(result);
        Assert.Equal(second.Id, result[0].Id);
    }

    private static Exercise CreateExercise(
        int id,
        FocusMuscleGroup focus,
        string name,
        int totalTimesDone,
        DateTime? lastPerformed,
        int likeRating = 3)
    {
        return new Exercise
        {
            Id = id,
            Name = name,
            FocusMuscleGroupId = focus.Id,
            FocusMuscleGroup = focus,
            TotalTimesDone = totalTimesDone,
            LastPerformedAtUtc = lastPerformed,
            LikeRating = likeRating
        };
    }
}
