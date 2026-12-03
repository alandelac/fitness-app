using System.ComponentModel.DataAnnotations;
using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class ExercisesModel(
    FitnessDbContext db,
    ExerciseMediaService? mediaService = null) : PageModel
{
    private readonly ExerciseMediaService _mediaService = mediaService ??
        new ExerciseMediaService(Microsoft.Extensions.Options.Options.Create(
            new ExerciseMediaStorageOptions()));

    public IReadOnlyList<Exercise> Items { get; private set; } = [];

    public IReadOnlyList<FocusMuscleGroup> FocusGroups { get; private set; } = [];

    public IReadOnlyList<EquipmentItem> EquipmentItems { get; private set; } = [];

    public string? Search { get; private set; }

    public string SortOrder { get; private set; } = "name";

    public bool ShowEditor { get; private set; }

    [BindProperty]
    public ExerciseInput Input { get; set; } = new();

    [BindProperty]
    public IFormFile? MediaFile { get; set; }

    [BindProperty]
    public string? YouTubeUrl { get; set; }

    [BindProperty]
    public bool RemoveMedia { get; set; }

    public async Task OnGetAsync(string? search, string? sort)
    {
        await LoadPageAsync(search, sort);
    }

    public async Task<IActionResult> OnPostSaveAsync(string? search, string? sort)
    {
        Search = search;
        SortOrder = NormalizeSort(sort);
        ShowEditor = true;

        if (string.IsNullOrWhiteSpace(Input.Name))
        {
            AddInputError("Input.Name", "Exercise name is required.");
        }
        else if (Input.Name.Trim().Length > 150)
        {
            AddInputError("Input.Name", "Exercise name cannot exceed 150 characters.");
        }

        if (Input.Description?.Length > 1000)
        {
            AddInputError("Input.Description", "Description cannot exceed 1000 characters.");
        }

        if (Input.LikeRating is < 1 or > 5)
        {
            AddInputError("Input.LikeRating", "Choose a rating from 1 to 5.");
        }

        if (Input.TargetSetCount is not int setCount || setCount < 1)
        {
            AddInputError("Input.TargetSetCount", "Enter a set count of at least 1.");
        }

        if (Input.TargetValue is not int targetValue || targetValue < 1)
        {
            AddInputError("Input.TargetValue", "Enter a target value of at least 1.");
        }

        var targetType = Input.TargetType?.Trim().ToLowerInvariant();
        if (targetType is not ("reps" or "duration"))
        {
            AddInputError("Input.TargetType", "Choose repetitions or duration.");
        }

        var focusGroup = Input.FocusMuscleGroupId is int focusGroupId
            ? await db.FocusMuscleGroups.FirstOrDefaultAsync(group =>
                group.Id == focusGroupId && !group.IsDeleted)
            : null;
        if (focusGroup is null)
        {
            AddInputError("Input.FocusMuscleGroupId", "Choose an active focus group.");
        }

        var equipmentItemIds = Input.EquipmentItemIds?.Distinct().ToArray() ?? [];
        if (equipmentItemIds.Length > 0 &&
            await db.EquipmentItems.CountAsync(item =>
                !item.IsDeleted && equipmentItemIds.Contains(item.Id)) != equipmentItemIds.Length)
        {
            AddInputError("Input.EquipmentItemIds", "Choose valid active materials.");
        }

        ExerciseMediaType? uploadedMediaType = null;
        var youTubeVideoId = string.Empty;
        if (RemoveMedia && (MediaFile is not null || !string.IsNullOrWhiteSpace(YouTubeUrl)))
        {
            AddInputError("RemoveMedia", "Choose to remove media or add replacement media, not both.");
        }
        else if (MediaFile is not null && !string.IsNullOrWhiteSpace(YouTubeUrl))
        {
            AddInputError("MediaFile", "Choose a local file or a YouTube URL, not both.");
        }
        else if (MediaFile is not null)
        {
            if (_mediaService.TryValidateUpload(
                    MediaFile,
                    out var mediaType,
                    out var mediaError))
            {
                uploadedMediaType = mediaType;
            }
            else
            {
                AddInputError("MediaFile", mediaError);
            }
        }
        else if (!string.IsNullOrWhiteSpace(YouTubeUrl) &&
                 !_mediaService.TryNormalizeYouTubeUrl(YouTubeUrl, out youTubeVideoId, out var youtubeError))
        {
            AddInputError("YouTubeUrl", youtubeError);
        }

        Exercise? exercise = null;
        if (Input.Id is int exerciseId)
        {
            exercise = await db.Exercises
                .Include(item => item.RequiredEquipment)
                .FirstOrDefaultAsync(item => item.Id == exerciseId && !item.IsDeleted);
            if (exercise is null)
            {
                return NotFound();
            }
        }

        var oldMediaRelativePath = exercise?.MediaRelativePath;

        if (!ModelState.IsValid)
        {
            await LoadPageAsync(Search, SortOrder);
            return Page();
        }

        exercise ??= new Exercise { Name = Input.Name.Trim() };
        exercise.Name = Input.Name.Trim();
        exercise.Description = string.IsNullOrWhiteSpace(Input.Description) ? null : Input.Description.Trim();
        exercise.FocusMuscleGroupId = focusGroup!.Id;
        exercise.LikeRating = Input.LikeRating;
        exercise.TargetSetCount = Input.TargetSetCount;
        exercise.TargetReps = targetType == "reps" ? Input.TargetValue : null;
        exercise.TargetDurationSeconds = targetType == "duration" ? Input.TargetValue : null;

        if (RemoveMedia)
        {
            exercise.MediaType = null;
            exercise.MediaFileName = null;
            exercise.MediaRelativePath = null;
            exercise.MediaYouTubeVideoId = null;
        }
        else if (!string.IsNullOrWhiteSpace(youTubeVideoId))
        {
            exercise.MediaType = ExerciseMediaType.Video;
            exercise.MediaFileName = null;
            exercise.MediaRelativePath = null;
            exercise.MediaYouTubeVideoId = youTubeVideoId;
        }

        var selectedEquipmentItemIds = equipmentItemIds.ToHashSet();
        foreach (var link in exercise.RequiredEquipment
                     .Where(link => !selectedEquipmentItemIds.Contains(link.EquipmentItemId))
                     .ToArray())
        {
            exercise.RequiredEquipment.Remove(link);
        }

        foreach (var equipmentItemId in equipmentItemIds)
        {
            if (!exercise.RequiredEquipment.Any(link => link.EquipmentItemId == equipmentItemId))
            {
                exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItemId = equipmentItemId });
            }
        }

        if (Input.Id is null)
        {
            db.Exercises.Add(exercise);
        }

        await db.SaveChangesAsync();

        if (uploadedMediaType is ExerciseMediaType uploadedType && MediaFile is not null)
        {
            var (relativePath, fileName) = await _mediaService.SaveUploadAsync(
                exercise.Id,
                MediaFile,
                uploadedType);
            exercise.MediaType = uploadedType;
            exercise.MediaFileName = fileName;
            exercise.MediaRelativePath = relativePath;
            exercise.MediaYouTubeVideoId = null;
            await db.SaveChangesAsync();

            if (oldMediaRelativePath is not null &&
                !oldMediaRelativePath.Equals(relativePath, StringComparison.OrdinalIgnoreCase))
            {
                var oldExercise = new Exercise
                {
                    Name = exercise.Name,
                    MediaRelativePath = oldMediaRelativePath
                };
                _mediaService.DeleteLocalMedia(oldExercise);
            }
        }
        else if ((RemoveMedia || (!string.IsNullOrWhiteSpace(youTubeVideoId) && oldMediaRelativePath is not null)) &&
                 oldMediaRelativePath is not null)
        {
            var oldExercise = new Exercise
            {
                Name = exercise.Name,
                MediaRelativePath = oldMediaRelativePath
            };
            _mediaService.DeleteLocalMedia(oldExercise);
        }

        return RedirectToPage("/Exercises", new { search = Search, sort = SortOrder });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, string? search, string? sort)
    {
        var exercise = await db.Exercises
            .FirstOrDefaultAsync(item => item.Id == id && !item.IsDeleted);
        if (exercise is null)
        {
            return NotFound();
        }

        exercise.IsDeleted = true;
        await db.SaveChangesAsync();
        return RedirectToPage("/Exercises", new { search, sort = NormalizeSort(sort) });
    }

    public static string FormatTarget(Exercise exercise)
    {
        if (exercise.TargetSetCount is not int setCount)
        {
            return "Not set";
        }

        if (exercise.TargetReps is int reps)
        {
            return $"{setCount} × {reps} reps";
        }

        if (exercise.TargetDurationSeconds is int seconds)
        {
            return $"{setCount} × {FormatDuration(seconds)}";
        }

        return "Not set";
    }

    public static string FormatMedia(Exercise exercise) =>
        exercise.MediaType switch
        {
            ExerciseMediaType.Photo => "Photo",
            ExerciseMediaType.Video => "Video",
            _ => "None"
        };

    public static string FormatEquipmentItem(EquipmentItem item)
    {
        var details = new List<string>();
        if (item.WeightValue.HasValue)
        {
            details.Add($"{item.WeightValue.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} {item.WeightUnit}");
        }
        if (!string.IsNullOrWhiteSpace(item.BandColor))
        {
            details.Add(item.BandColor);
        }

        return details.Count == 0
            ? item.EquipmentType.Name
            : $"{item.EquipmentType.Name} ({string.Join(", ", details)})";
    }

    private async Task LoadPageAsync(string? search, string? sort)
    {
        Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        SortOrder = NormalizeSort(sort);
        FocusGroups = await db.FocusMuscleGroups
            .Where(group => !group.IsDeleted)
            .OrderBy(group => group.Name)
            .ToListAsync();
        EquipmentItems = await db.EquipmentItems
            .Where(item => !item.IsDeleted)
            .Include(item => item.EquipmentType)
            .OrderBy(item => item.EquipmentType.Name)
            .ThenBy(item => item.WeightValue)
            .ThenBy(item => item.BandColor)
            .ToListAsync();

        IQueryable<Exercise> items = db.Exercises
            .Where(item => !item.IsDeleted)
            .Include(item => item.FocusMuscleGroup)
            .Include(item => item.RequiredEquipment)
            .ThenInclude(link => link.EquipmentItem)
            .ThenInclude(item => item.EquipmentType);
        if (Search is not null)
        {
            items = items.Where(item =>
                EF.Functions.Like(item.Name, $"%{Search}%") ||
                (item.Description != null && EF.Functions.Like(item.Description, $"%{Search}%")) ||
                EF.Functions.Like(item.FocusMuscleGroup.Name, $"%{Search}%") ||
                item.RequiredEquipment.Any(link =>
                    EF.Functions.Like(link.EquipmentItem.EquipmentType.Name, $"%{Search}%") ||
                    (link.EquipmentItem.BandColor != null &&
                     EF.Functions.Like(link.EquipmentItem.BandColor, $"%{Search}%"))));
        }

        items = SortOrder == "name_desc"
            ? items.OrderByDescending(item => item.Name).ThenBy(item => item.Id)
            : items.OrderBy(item => item.Name).ThenBy(item => item.Id);
        Items = await items.ToListAsync();
    }

    private static string FormatDuration(int seconds)
    {
        if (seconds >= 3600 && seconds % 3600 == 0)
        {
            return $"{seconds / 3600} hr";
        }

        if (seconds >= 60 && seconds % 60 == 0)
        {
            return $"{seconds / 60} min";
        }

        return $"{seconds} sec";
    }

    private static string NormalizeSort(string? sort) =>
        string.Equals(sort, "name_desc", StringComparison.OrdinalIgnoreCase) ? "name_desc" : "name";

    private void AddInputError(string key, string message)
    {
        if (!ModelState.TryGetValue(key, out var state) || state.Errors.Count == 0)
        {
            ModelState.AddModelError(key, message);
        }
    }

    public class ExerciseInput
    {
        public int? Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Description { get; set; }

        [Required]
        public int? FocusMuscleGroupId { get; set; }

        [Range(1, 5)]
        public int LikeRating { get; set; } = 3;

        [Required]
        [Range(1, int.MaxValue)]
        public int? TargetSetCount { get; set; }

        [Required]
        public string TargetType { get; set; } = "reps";

        [Required]
        [Range(1, int.MaxValue)]
        public int? TargetValue { get; set; }

        public List<int>? EquipmentItemIds { get; set; }
    }
}
