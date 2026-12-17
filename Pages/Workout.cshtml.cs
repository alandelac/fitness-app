using System.Text.Json;
using FitnessApp.Data;
using FitnessApp.Models;
using FitnessApp.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class WorkoutModel(FitnessDbContext db, WorkoutGenerator workoutGenerator) : PageModel
{
    private const string DraftSessionKey = "Workout.Draft";
    private const string ActiveSessionKey = "Workout.Active";

    public IReadOnlyList<MuscleGroup> GeneralGroups { get; private set; } = [];
    public IReadOnlyList<FocusMuscleGroup> FocusGroups { get; private set; } = [];
    public IReadOnlyList<EquipmentType> EquipmentTypes { get; private set; } = [];
    public IReadOnlyList<EquipmentItem> EquipmentItems { get; private set; } = [];
    public IReadOnlyList<FocusProbabilityRow> FocusProbabilities { get; private set; } = [];
    public IReadOnlyList<RecommendedFocusRow> RecommendedFocusGroups { get; private set; } = [];
    public IReadOnlyList<ExerciseProbabilityRow> TopExercises { get; private set; } = [];
    public WorkoutDraft? Draft { get; private set; }
    public ActiveWorkout? Active { get; private set; }
    public string? StatusMessage { get; private set; }

    [BindProperty]
    public WorkoutInput Input { get; set; } = new();

    [BindProperty]
    public List<ActiveExerciseInput> ActiveExercises { get; set; } = [];

    [BindProperty]
    public int AddExerciseCount { get; set; } = 1;

    public async Task OnGetAsync()
    {
        await LoadPageAsync();
        StatusMessage = TempData["WorkoutStatus"] as string;
    }

    public async Task<IActionResult> OnPostGenerateAsync()
    {
        var count = Input.ExerciseCount is >= 1 and <= 50 ? Input.ExerciseCount : 6;
        var selectedFocusIds = Input.SelectedFocusGroupIds?.Distinct().ToArray() ?? [];
        var validFocusIds = await db.FocusMuscleGroups
            .Where(group => !group.IsDeleted && selectedFocusIds.Contains(group.Id))
            .Select(group => group.Id)
            .ToListAsync();
        if (validFocusIds.Count == 0)
        {
            TempData["WorkoutStatus"] = "Select at least one active focus group.";
            return RedirectToPage();
        }

        var selectedEquipmentTypeIds = Input.SelectedEquipmentTypeIds?.Distinct().ToArray() ?? [];
        var validEquipmentTypeIds = selectedEquipmentTypeIds.Length == 0
            ? new List<int>()
            : await db.EquipmentTypes
                .Where(type => selectedEquipmentTypeIds.Contains(type.Id) &&
                    type.Items.Any(item => !item.IsDeleted))
                .Select(type => type.Id)
                .ToListAsync();

        var exercises = await db.Exercises
            .AsNoTracking()
            .Include(exercise => exercise.FocusMuscleGroup)
            .Include(exercise => exercise.RequiredEquipment)
            .ThenInclude(link => link.EquipmentItem)
            .ThenInclude(item => item.EquipmentType)
            .Where(exercise => !exercise.IsDeleted)
            .ToListAsync();
        var focusGroups = await db.FocusMuscleGroups
            .AsNoTracking()
            .Where(group => !group.IsDeleted)
            .ToListAsync();

        var generated = workoutGenerator.Generate(
            exercises,
            focusGroups,
            validFocusIds,
            count,
            DateTime.UtcNow,
            validEquipmentTypeIds);

        var draft = new WorkoutDraft
        {
            SelectedFocusGroupIds = validFocusIds,
            SelectedEquipmentTypeIds = validEquipmentTypeIds,
            ExerciseCount = count,
            Exercises = generated.Select(exercise => new WorkoutExerciseRow
            {
                ExerciseId = exercise.Id,
                Name = exercise.Name,
                Description = exercise.Description,
                FocusName = exercise.FocusMuscleGroup.Name,
                MediaType = exercise.MediaType?.ToString(),
                MediaRelativePath = exercise.MediaRelativePath,
                MediaYouTubeVideoId = exercise.MediaYouTubeVideoId,
                TargetSetCount = exercise.TargetSetCount,
                TargetReps = exercise.TargetReps,
                TargetDurationSeconds = exercise.TargetDurationSeconds,
                LikeRating = exercise.LikeRating,
                EquipmentItemIds = exercise.RequiredEquipment.Select(link => link.EquipmentItemId).ToList()
            }).ToList()
        };

        SetSession(DraftSessionKey, draft);
        HttpContext.Session.Remove(ActiveSessionKey);
        return RedirectToPage();
    }

    public IActionResult OnPostRestart()
    {
        HttpContext.Session.Remove(DraftSessionKey);
        HttpContext.Session.Remove(ActiveSessionKey);
        TempData["WorkoutStatus"] = "Workout restarted. No incomplete workout was saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRegenerateAsync()
    {
        var draft = GetSession<WorkoutDraft>(DraftSessionKey);
        if (draft is null)
        {
            return RedirectToPage();
        }

        var exercises = await db.Exercises
            .AsNoTracking()
            .Include(exercise => exercise.FocusMuscleGroup)
            .Include(exercise => exercise.RequiredEquipment)
            .ThenInclude(link => link.EquipmentItem)
            .ThenInclude(item => item.EquipmentType)
            .Where(exercise => !exercise.IsDeleted)
            .ToListAsync();
        var focusGroups = await db.FocusMuscleGroups
            .AsNoTracking()
            .Where(group => !group.IsDeleted)
            .ToListAsync();
        var generated = workoutGenerator.Generate(
            exercises,
            focusGroups,
            draft.SelectedFocusGroupIds,
            draft.ExerciseCount,
            DateTime.UtcNow,
            draft.SelectedEquipmentTypeIds);

        draft.Exercises = generated.Select(exercise => new WorkoutExerciseRow
        {
            ExerciseId = exercise.Id,
            Name = exercise.Name,
            Description = exercise.Description,
            FocusName = exercise.FocusMuscleGroup.Name,
            MediaType = exercise.MediaType?.ToString(),
            MediaRelativePath = exercise.MediaRelativePath,
            MediaYouTubeVideoId = exercise.MediaYouTubeVideoId,
            TargetSetCount = exercise.TargetSetCount,
            TargetReps = exercise.TargetReps,
            TargetDurationSeconds = exercise.TargetDurationSeconds,
            LikeRating = exercise.LikeRating,
            EquipmentItemIds = exercise.RequiredEquipment.Select(link => link.EquipmentItemId).ToList()
        }).ToList();
        SetSession(DraftSessionKey, draft);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAcceptAsync()
    {
        var draft = GetSession<WorkoutDraft>(DraftSessionKey);
        if (draft is null)
        {
            return RedirectToPage();
        }

        var equipmentItems = await db.EquipmentItems
            .Include(item => item.EquipmentType)
            .Where(item => !item.IsDeleted)
            .ToListAsync();

        var active = new ActiveWorkout
        {
            SelectedFocusGroupIds = draft.SelectedFocusGroupIds.ToList(),
            SelectedEquipmentTypeIds = draft.SelectedEquipmentTypeIds?.ToList(),
            Rows = draft.Exercises.Select(row => new ActiveExerciseRow
            {
                ExerciseId = row.ExerciseId,
                Name = row.Name,
                Description = row.Description,
                FocusName = row.FocusName,
                MediaType = row.MediaType,
                MediaRelativePath = row.MediaRelativePath,
                MediaYouTubeVideoId = row.MediaYouTubeVideoId,
                TargetSetCount = row.TargetSetCount,
                TargetReps = row.TargetReps,
                TargetDurationSeconds = row.TargetDurationSeconds,
                LikeRating = row.LikeRating,
                OriginalLikeRating = row.LikeRating,
                EquipmentItemIds = row.EquipmentItemIds.ToList(),
                OriginalEquipmentItemIds = row.EquipmentItemIds.ToList()
            }).ToList()
        };

        SetSession(ActiveSessionKey, active);
        HttpContext.Session.Remove(DraftSessionKey);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddExercisesAsync()
    {
        var active = GetSession<ActiveWorkout>(ActiveSessionKey);
        if (active is null)
        {
            TempData["WorkoutStatus"] =
                "The active workout is no longer available. It may have expired or been restarted.";
            return RedirectToPage();
        }

        SyncActiveExerciseInputs(active);

        if (AddExerciseCount < 1)
        {
            SetSession(ActiveSessionKey, active);
            TempData["WorkoutStatus"] = "Enter at least 1 exercise to add.";
            return RedirectToPage();
        }

        var countToAdd = Math.Min(AddExerciseCount, 50);
        if (active.SelectedFocusGroupIds.Count == 0)
        {
            SetSession(ActiveSessionKey, active);
            TempData["WorkoutStatus"] = "No more exercises are available for the current session.";
            return RedirectToPage();
        }

        var exercises = await db.Exercises
            .AsNoTracking()
            .Include(exercise => exercise.FocusMuscleGroup)
            .Include(exercise => exercise.RequiredEquipment)
            .ThenInclude(link => link.EquipmentItem)
            .ThenInclude(item => item.EquipmentType)
            .Where(exercise => !exercise.IsDeleted)
            .ToListAsync();
        var focusGroups = await db.FocusMuscleGroups
            .AsNoTracking()
            .Where(group => !group.IsDeleted)
            .ToListAsync();

        var existingIds = active.Rows.Select(row => row.ExerciseId).ToHashSet();
        var generated = workoutGenerator.Generate(
            exercises,
            focusGroups,
            active.SelectedFocusGroupIds,
            countToAdd,
            DateTime.UtcNow,
            active.SelectedEquipmentTypeIds,
            existingIds);

        foreach (var exercise in generated)
        {
            var equipmentIds = exercise.RequiredEquipment.Select(link => link.EquipmentItemId).ToList();
            active.Rows.Add(new ActiveExerciseRow
            {
                ExerciseId = exercise.Id,
                Name = exercise.Name,
                Description = exercise.Description,
                FocusName = exercise.FocusMuscleGroup.Name,
                MediaType = exercise.MediaType?.ToString(),
                MediaRelativePath = exercise.MediaRelativePath,
                MediaYouTubeVideoId = exercise.MediaYouTubeVideoId,
                TargetSetCount = exercise.TargetSetCount,
                TargetReps = exercise.TargetReps,
                TargetDurationSeconds = exercise.TargetDurationSeconds,
                LikeRating = exercise.LikeRating,
                OriginalLikeRating = exercise.LikeRating,
                EquipmentItemIds = equipmentIds,
                OriginalEquipmentItemIds = equipmentIds.ToList()
            });
        }

        SetSession(ActiveSessionKey, active);

        if (generated.Count == 0)
        {
            TempData["WorkoutStatus"] = "No more exercises are available for the current session.";
        }
        else if (generated.Count < countToAdd)
        {
            TempData["WorkoutStatus"] =
                $"Added {generated.Count} exercise(s). No more exercises are available for the current session.";
        }
        else
        {
            TempData["WorkoutStatus"] = $"Added {generated.Count} exercise(s) to the workout.";
        }

        return RedirectToPage();
    }

    private void SyncActiveExerciseInputs(ActiveWorkout active)
    {
        if (ActiveExercises.Count == 0)
        {
            return;
        }

        var submitted = ActiveExercises
            .GroupBy(row => row.ExerciseId)
            .ToDictionary(group => group.Key, group => group.First());

        foreach (var row in active.Rows)
        {
            if (!submitted.TryGetValue(row.ExerciseId, out var input))
            {
                continue;
            }

            row.Done = input.Done;
            if (input.TargetSetCount is >= 1)
            {
                row.TargetSetCount = input.TargetSetCount;
            }
            if (input.TargetReps is >= 1)
            {
                row.TargetReps = input.TargetReps;
            }
            if (input.TargetDurationSeconds is >= 1)
            {
                row.TargetDurationSeconds = input.TargetDurationSeconds;
            }
            if (input.LikeRating is >= 1 and <= 5)
            {
                row.LikeRating = input.LikeRating.Value;
            }
            if (input.EquipmentItemIds is not null)
            {
                row.EquipmentItemIds = input.EquipmentItemIds.Distinct().ToList();
            }
        }
    }

    public async Task<IActionResult> OnPostEndAsync()
    {
        var active = GetSession<ActiveWorkout>(ActiveSessionKey);
        if (active is null)
        {
            TempData["WorkoutStatus"] =
                "The active workout is no longer available. It may have expired or been restarted.";
            return RedirectToPage();
        }

        var submitted = ActiveExercises
            .GroupBy(row => row.ExerciseId)
            .ToDictionary(group => group.Key, group => group.First());
        var doneRows = active.Rows
            .Where(row => submitted.TryGetValue(row.ExerciseId, out var input) && input.Done)
            .ToList();

        if (doneRows.Count == 0)
        {
            TempData["WorkoutStatus"] = "No exercises were marked done, so no workout session was saved.";
            return RedirectToPage();
        }

        var performedAtUtc = DateTime.UtcNow;
        var session = new WorkoutSession { PerformedAtUtc = performedAtUtc };
        db.WorkoutSessions.Add(session);

        var exerciseIds = doneRows.Select(row => row.ExerciseId).Distinct().ToList();
        var exercises = await db.Exercises
            .Include(exercise => exercise.RequiredEquipment)
            .Where(exercise => exerciseIds.Contains(exercise.Id) && !exercise.IsDeleted)
            .ToListAsync();

        var order = 1;
        foreach (var row in doneRows)
        {
            var exercise = exercises.Single(item => item.Id == row.ExerciseId);
            var input = submitted[row.ExerciseId];
            var setCount = input.TargetSetCount is >= 1 ? input.TargetSetCount.Value : row.TargetSetCount ?? 1;
            var reps = input.TargetReps is >= 1 ? input.TargetReps : row.TargetReps;
            var duration = input.TargetDurationSeconds is >= 1 ? input.TargetDurationSeconds : row.TargetDurationSeconds;
            var selectedEquipmentIds = input.EquipmentItemIds?.Distinct().ToList() ?? row.OriginalEquipmentItemIds;
            var validEquipmentIds = await db.EquipmentItems
                .Where(item => !item.IsDeleted && selectedEquipmentIds.Contains(item.Id))
                .Select(item => item.Id)
                .ToListAsync();
            var originalEquipmentItems = await db.EquipmentItems
                .AsNoTracking()
                .Include(item => item.EquipmentType)
                .Where(item => !item.IsDeleted && row.OriginalEquipmentItemIds.Contains(item.Id))
                .ToListAsync();
            var rating = input.LikeRating is >= 1 and <= 5 ? input.LikeRating.Value : row.OriginalLikeRating;

            var log = new ExerciseLog
            {
                Exercise = exercise,
                ExerciseNameAtLog = row.Name,
                FocusGroupNameAtLog = row.FocusName,
                OrderInSession = order++,
                LikeRatingAtLog = row.OriginalLikeRating,
                EquipmentUsed = originalEquipmentItems
                    .Select(item => new ExerciseLogEquipment
                    {
                        EquipmentItemId = item.Id,
                        DisplayNameAtLog = FormatEquipment(item),
                        LoadDescriptionAtLog = FormatEquipmentLoad(item)
                    })
                    .ToList(),
                Sets = Enumerable.Range(1, setCount)
                    .Select(setNumber => new ExerciseSet
                    {
                        SetNumber = setNumber,
                        Reps = reps,
                        DurationSeconds = duration
                    })
                    .ToList()
            };
            session.ExerciseLogs.Add(log);

            exercise.TotalTimesDone++;
            exercise.LastPerformedAtUtc = performedAtUtc;
            exercise.LikeRating = rating;
            exercise.TargetSetCount = setCount;
            if (reps.HasValue)
            {
                exercise.TargetReps = reps;
                exercise.TargetDurationSeconds = null;
            }
            else if (duration.HasValue)
            {
                exercise.TargetDurationSeconds = duration;
                exercise.TargetReps = null;
            }

            var selectedSet = validEquipmentIds.ToHashSet();
            foreach (var link in exercise.RequiredEquipment
                         .Where(link => !selectedSet.Contains(link.EquipmentItemId))
                         .ToArray())
            {
                exercise.RequiredEquipment.Remove(link);
            }
            foreach (var equipmentId in validEquipmentIds)
            {
                if (!exercise.RequiredEquipment.Any(link => link.EquipmentItemId == equipmentId))
                {
                    exercise.RequiredEquipment.Add(new ExerciseEquipment { EquipmentItemId = equipmentId });
                }
            }
        }

        await db.SaveChangesAsync();
        HttpContext.Session.Remove(ActiveSessionKey);
        TempData["WorkoutStatus"] = $"Workout saved with {doneRows.Count} completed exercise(s).";
        return RedirectToPage();
    }

    private async Task LoadPageAsync()
    {
        GeneralGroups = await db.MuscleGroups
            .AsNoTracking()
            .Include(group => group.FocusGroups)
            .Where(group => group.FocusGroups.Any(focus => !focus.IsDeleted))
            .OrderBy(group => group.Name)
            .ThenBy(group => group.Id)
            .ToListAsync();
        FocusGroups = await db.FocusMuscleGroups
            .AsNoTracking()
            .Include(group => group.MuscleGroup)
            .Where(group => !group.IsDeleted)
            .OrderBy(group => group.MuscleGroup.Name)
            .ThenBy(group => group.Name)
            .ThenBy(group => group.Id)
            .ToListAsync();
        foreach (var generalGroup in GeneralGroups)
        {
            generalGroup.FocusGroups = generalGroup.FocusGroups
                .Where(focus => !focus.IsDeleted)
                .OrderBy(focus => focus.Name)
                .ThenBy(focus => focus.Id)
                .ToList();
        }
        EquipmentTypes = await db.EquipmentTypes
            .AsNoTracking()
            .Where(type => type.Items.Any(item => !item.IsDeleted))
            .OrderBy(type => type.Name)
            .ThenBy(type => type.Id)
            .ToListAsync();
        EquipmentItems = await db.EquipmentItems
            .AsNoTracking()
            .Include(item => item.EquipmentType)
            .Where(item => !item.IsDeleted)
            .ToListAsync();
        var exercises = await db.Exercises
            .AsNoTracking()
            .Where(exercise => !exercise.IsDeleted)
            .ToListAsync();
        var nowUtc = DateTime.UtcNow;
        FocusProbabilities = workoutGenerator.CalculateFocusProbabilities(exercises, FocusGroups, nowUtc);
        RecommendedFocusGroups = workoutGenerator.CalculateRecommendedFocusGroups(exercises, FocusGroups, nowUtc, 3);
        TopExercises = workoutGenerator.CalculateTopExercises(exercises, FocusGroups, nowUtc, 6);
        Draft = GetSession<WorkoutDraft>(DraftSessionKey);
        Active = GetSession<ActiveWorkout>(ActiveSessionKey);
    }

    private T? GetSession<T>(string key) where T : class
    {
        var json = HttpContext.Session.GetString(key);
        return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<T>(json);
    }

    private void SetSession<T>(string key, T value)
    {
        HttpContext.Session.SetString(key, JsonSerializer.Serialize(value));
    }

    public static string FormatTarget(WorkoutExerciseRow row)
    {
        if (row.TargetSetCount is null)
        {
            return "Target not set";
        }
        if (row.TargetReps is int reps)
        {
            return $"{row.TargetSetCount} × {reps} reps";
        }
        if (row.TargetDurationSeconds is int seconds)
        {
            if (seconds >= 60 && seconds % 60 == 0)
            {
                return $"{row.TargetSetCount} × {seconds / 60} min";
            }
            return $"{row.TargetSetCount} × {seconds} sec";
        }
        return $"{row.TargetSetCount} sets";
    }

    public static string FormatEquipment(ActiveExerciseRow row, IReadOnlyList<EquipmentItem> items)
    {
        var selected = items
            .Where(item => row.EquipmentItemIds.Contains(item.Id))
            .Select(FormatEquipment)
            .ToList();
        return selected.Count == 0 ? "—" : string.Join(", ", selected);
    }

    public static string FormatEquipment(EquipmentItem item)
    {
        var typeName = item.EquipmentType?.Name ?? "Material";
        var load = FormatEquipmentLoad(item);
        return load is null ? typeName : $"{typeName} ({load})";
    }

    public static string GetGroupColor(int groupIndex)
    {
        string[] palette =
        [
            "#2563eb",
            "#dc2626",
            "#d97706",
            "#16a34a",
            "#7c3aed",
            "#0891b2",
            "#db2777",
            "#65a30d"
        ];
        return palette[groupIndex % palette.Length];
    }

    public static string? FormatEquipmentLoad(EquipmentItem item)
    {
        if (item.WeightValue.HasValue && item.WeightUnit.HasValue)
        {
            return $"{item.WeightValue:g} {item.WeightUnit}";
        }

        return string.IsNullOrWhiteSpace(item.BandColor) ? null : item.BandColor;
    }

    public sealed class WorkoutInput
    {
        public int ExerciseCount { get; set; } = 6;
        public List<int>? SelectedFocusGroupIds { get; set; }
        public List<int>? SelectedGeneralGroupIds { get; set; }
        public List<int>? SelectedEquipmentTypeIds { get; set; }
    }

    public sealed class ActiveExerciseInput
    {
        public int ExerciseId { get; set; }
        public bool Done { get; set; }
        public int? TargetSetCount { get; set; }
        public int? TargetReps { get; set; }
        public int? TargetDurationSeconds { get; set; }
        public int? LikeRating { get; set; }
        public List<int>? EquipmentItemIds { get; set; }
    }

    public sealed class WorkoutDraft
    {
        public List<int> SelectedFocusGroupIds { get; set; } = [];
        public List<int>? SelectedEquipmentTypeIds { get; set; }
        public int ExerciseCount { get; set; } = 6;
        public List<WorkoutExerciseRow> Exercises { get; set; } = [];
    }

    public sealed class WorkoutExerciseRow
    {
        public int ExerciseId { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string FocusName { get; set; } = "";
        public string? MediaType { get; set; }
        public string? MediaRelativePath { get; set; }
        public string? MediaYouTubeVideoId { get; set; }
        public int? TargetSetCount { get; set; }
        public int? TargetReps { get; set; }
        public int? TargetDurationSeconds { get; set; }
        public int LikeRating { get; set; } = 3;
        public List<int> EquipmentItemIds { get; set; } = [];
    }

    public sealed class ActiveWorkout
    {
        public List<int> SelectedFocusGroupIds { get; set; } = [];
        public List<int>? SelectedEquipmentTypeIds { get; set; }
        public List<ActiveExerciseRow> Rows { get; set; } = [];
    }

    public sealed class ActiveExerciseRow
    {
        public int ExerciseId { get; set; }
        public bool Done { get; set; }
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string FocusName { get; set; } = "";
        public string? MediaType { get; set; }
        public string? MediaRelativePath { get; set; }
        public string? MediaYouTubeVideoId { get; set; }
        public int? TargetSetCount { get; set; }
        public int? TargetReps { get; set; }
        public int? TargetDurationSeconds { get; set; }
        public int LikeRating { get; set; } = 3;
        public int OriginalLikeRating { get; set; } = 3;
        public List<int> EquipmentItemIds { get; set; } = [];
        public List<int> OriginalEquipmentItemIds { get; set; } = [];
    }
}
