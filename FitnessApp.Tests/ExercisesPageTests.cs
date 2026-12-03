using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Pages;
using FitnessApp.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FitnessApp.Tests;

public class ExercisesPageTests
{
    [Fact]
    public async Task Save_creates_repetition_exercise_with_materials_and_default_rating()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var dumbbellType = new EquipmentType { Name = "Dumbbell" };
        var bandType = new EquipmentType { Name = "Resistance band" };
        context.EquipmentTypes.AddRange(dumbbellType, bandType);
        await context.SaveChangesAsync();
        var dumbbellItem = new EquipmentItem { EquipmentType = dumbbellType, WeightValue = 10, WeightUnit = WeightUnit.Pounds };
        var bandItem = new EquipmentItem { EquipmentType = bandType, BandColor = "Purple" };
        context.EquipmentItems.AddRange(dumbbellItem, bandItem);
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
                EquipmentItemIds = [dumbbellItem.Id, bandItem.Id]
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        context.ChangeTracker.Clear();
        var saved = await context.Exercises
            .Include(exercise => exercise.RequiredEquipment)
            .ThenInclude(link => link.EquipmentItem)
            .ThenInclude(item => item.EquipmentType)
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
            .Select(link => link.EquipmentItem.EquipmentType.Name)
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
                TargetValue = 1200,
                EquipmentItemIds = null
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
    public async Task Get_lists_only_active_individual_material_items()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var dumbbellType = new EquipmentType { Name = "Dumbbell" };
        var bandType = new EquipmentType { Name = "Resistance band" };
        var dumbbell = new EquipmentItem
        {
            EquipmentType = dumbbellType,
            WeightValue = 10,
            WeightUnit = WeightUnit.Pounds
        };
        var deletedBand = new EquipmentItem
        {
            EquipmentType = bandType,
            BandColor = "Red",
            IsDeleted = true
        };
        context.EquipmentItems.AddRange(dumbbell, deletedBand);
        await context.SaveChangesAsync();

        var page = new ExercisesModel(context);
        await page.OnGetAsync(null, null);

        var item = Assert.Single(page.EquipmentItems);
        Assert.Equal(dumbbell.Id, item.Id);
        Assert.Equal("Dumbbell (10 Pounds)", ExercisesModel.FormatEquipmentItem(item));
    }

    [Fact]
    public async Task Save_rejects_deleted_material_items()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var materialType = new EquipmentType { Name = "Resistance band" };
        var deletedItem = new EquipmentItem
        {
            EquipmentType = materialType,
            BandColor = "Red",
            IsDeleted = true
        };
        context.EquipmentItems.Add(deletedItem);
        await context.SaveChangesAsync();

        var page = new ExercisesModel(context)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Name = "Band row",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 3,
                TargetType = "reps",
                TargetValue = 12,
                EquipmentItemIds = [deletedItem.Id]
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<PageResult>(result);
        Assert.Empty(await context.Exercises.ToListAsync());
        Assert.Contains(page.ModelState["Input.EquipmentItemIds"]!.Errors, error =>
            error.ErrorMessage == "Choose valid active materials.");
    }

    [Fact]
    public async Task Save_edits_exercise_without_changing_completion_summary_or_history()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var firstType = new EquipmentType { Name = "Dumbbell" };
        var secondType = new EquipmentType { Name = "Kettlebell" };
        context.EquipmentTypes.AddRange(firstType, secondType);
        await context.SaveChangesAsync();
        var firstMaterial = new EquipmentItem { EquipmentType = firstType, WeightValue = 10, WeightUnit = WeightUnit.Pounds };
        var secondMaterial = new EquipmentItem { EquipmentType = secondType, WeightValue = 16, WeightUnit = WeightUnit.Kilograms };
        context.EquipmentItems.AddRange(firstMaterial, secondMaterial);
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
        exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = firstMaterial });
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
                EquipmentItemIds = [secondMaterial.Id]
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        context.ChangeTracker.Clear();
        var saved = await context.Exercises
            .Include(item => item.RequiredEquipment)
            .ThenInclude(link => link.EquipmentItem)
            .ThenInclude(item => item.EquipmentType)
            .SingleAsync();
        Assert.Equal("Updated name", saved.Name);
        Assert.Equal(5, saved.LikeRating);
        Assert.Equal(1, saved.TargetSetCount);
        Assert.Equal(50, saved.TargetDurationSeconds);
        Assert.Equal(2, saved.TotalTimesDone);
        Assert.Equal(performedAt, saved.LastPerformedAtUtc);
        Assert.Equal("Kettlebell", saved.RequiredEquipment.Single().EquipmentItem.EquipmentType.Name);
        Assert.Single(await context.ExerciseLogs.ToListAsync());
    }

    [Fact]
    public async Task Save_keeps_existing_material_association_without_duplicating_it()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var materialType = new EquipmentType { Name = "Dumbbell" };
        var material = new EquipmentItem { EquipmentType = materialType, WeightValue = 10, WeightUnit = WeightUnit.Pounds };
        var exercise = new Exercise
        {
            Name = "Curl",
            FocusMuscleGroup = focusGroup,
            LikeRating = 3,
            TargetSetCount = 3,
            TargetReps = 12
        };
        exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = material });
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
                EquipmentItemIds = [material.Id]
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
        var bandType = new EquipmentType { Name = "Resistance band" };
        var band = new EquipmentItem { EquipmentType = bandType, BandColor = "Purple" };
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
        squat.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItem = band });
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

    [Fact]
    public async Task Save_stores_normalized_youtube_media()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var mediaService = CreateMediaService();
        var page = new ExercisesModel(context, mediaService)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Name = "Push-up",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 3,
                TargetType = "reps",
                TargetValue = 12
            },
            YouTubeUrl = "https://www.youtube.com/watch?v=dQw4w9WgXcQ"
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        var saved = await context.Exercises.SingleAsync();
        Assert.Equal(ExerciseMediaType.Video, saved.MediaType);
        Assert.Equal("dQw4w9WgXcQ", saved.MediaYouTubeVideoId);
        Assert.Null(saved.MediaRelativePath);
        Assert.Equal("Video", ExercisesModel.FormatMedia(saved));
        Assert.Equal(
            "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ",
            mediaService.GetYouTubeEmbedUrl(saved));
    }

    [Fact]
    public async Task Save_copies_local_photo_and_stores_relative_media_path()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"fitness-media-{Guid.NewGuid():N}");
        var mediaService = CreateMediaService(tempDirectory);
        await using var stream = new MemoryStream([1, 2, 3, 4]);
        var page = new ExercisesModel(context, mediaService)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Name = "Photo squat",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 3,
                TargetType = "reps",
                TargetValue = 10
            },
            MediaFile = new FormFile(stream, 0, stream.Length, "MediaFile", "form.jpg")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        var saved = await context.Exercises.SingleAsync();
        Assert.Equal(ExerciseMediaType.Photo, saved.MediaType);
        Assert.Equal("form.jpg", saved.MediaFileName);
        Assert.NotNull(saved.MediaRelativePath);
        Assert.Null(saved.MediaYouTubeVideoId);
        Assert.Equal("Photo", ExercisesModel.FormatMedia(saved));
        Assert.True(File.Exists(mediaService.GetFullPath(saved.MediaRelativePath!)));
        Directory.Delete(tempDirectory, true);
    }

    [Fact]
    public async Task Save_rejects_invalid_youtube_and_mutually_exclusive_media()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        await using var stream = new MemoryStream([1, 2, 3]);
        var page = new ExercisesModel(context, CreateMediaService())
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Name = "Invalid media",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 1,
                TargetType = "reps",
                TargetValue = 10
            },
            YouTubeUrl = "https://example.com/not-youtube",
            MediaFile = new FormFile(stream, 0, stream.Length, "MediaFile", "photo.jpg")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            }
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<PageResult>(result);
        Assert.Empty(await context.Exercises.ToListAsync());
        Assert.Contains(page.ModelState["MediaFile"]!.Errors, error =>
            error.ErrorMessage == "Choose a local file or a YouTube URL, not both.");
    }

    [Fact]
    public async Task Save_removes_existing_local_media()
    {
        using var connection = CreateConnection();
        await using var context = CreateContext(connection);
        var focusGroup = await CreateFocusGroupAsync(context);
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"fitness-media-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDirectory);
        var relativePath = "exercises/1/old.jpg";
        var fullPath = Path.Combine(tempDirectory, "exercises", "1", "old.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, [1, 2, 3]);

        var exercise = new Exercise
        {
            Name = "Squat",
            FocusMuscleGroup = focusGroup,
            LikeRating = 3,
            MediaType = ExerciseMediaType.Photo,
            MediaFileName = "old.jpg",
            MediaRelativePath = relativePath
        };
        context.Exercises.Add(exercise);
        await context.SaveChangesAsync();
        var mediaService = CreateMediaService(tempDirectory);
        var page = new ExercisesModel(context, mediaService)
        {
            Input = new ExercisesModel.ExerciseInput
            {
                Id = exercise.Id,
                Name = "Squat",
                FocusMuscleGroupId = focusGroup.Id,
                TargetSetCount = 3,
                TargetType = "reps",
                TargetValue = 12
            },
            RemoveMedia = true
        };

        var result = await page.OnPostSaveAsync(null, null);

        Assert.IsType<RedirectToPageResult>(result);
        context.ChangeTracker.Clear();
        var saved = await context.Exercises.SingleAsync();
        Assert.Null(saved.MediaType);
        Assert.Null(saved.MediaFileName);
        Assert.Null(saved.MediaRelativePath);
        Assert.Null(saved.MediaYouTubeVideoId);
        Assert.Equal("None", ExercisesModel.FormatMedia(saved));
        Assert.False(File.Exists(fullPath));
        Directory.Delete(tempDirectory, true);
    }

    [Fact]
    public async Task Media_service_validates_upload_and_normalizes_supported_youtube_urls()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"fitness-media-{Guid.NewGuid():N}");
        var service = CreateMediaService(tempDirectory);
        await using var photoStream = new MemoryStream([1, 2, 3]);
        var photo = new FormFile(photoStream, 0, photoStream.Length, "MediaFile", "photo.webp")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/webp"
        };

        Assert.True(service.TryValidateUpload(photo, out var photoType, out var photoError));
        Assert.Equal(ExerciseMediaType.Photo, photoType);
        Assert.Empty(photoError);
        Assert.True(service.TryNormalizeYouTubeUrl(
            "https://youtu.be/dQw4w9WgXcQ",
            out var videoId,
            out var youtubeError));
        Assert.Equal("dQw4w9WgXcQ", videoId);
        Assert.Empty(youtubeError);
        Assert.False(service.TryNormalizeYouTubeUrl(
            "https://example.com/watch?v=dQw4w9WgXcQ",
            out var invalidVideoId,
            out var invalidYoutubeError));
        Assert.Empty(invalidVideoId);
        Assert.NotEmpty(invalidYoutubeError);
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

    private static ExerciseMediaService CreateMediaService(string? rootPath = null)
    {
        return new ExerciseMediaService(Options.Create(new ExerciseMediaStorageOptions
        {
            RootPath = rootPath ?? Path.Combine(Path.GetTempPath(), $"fitness-media-{Guid.NewGuid():N}")
        }));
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
