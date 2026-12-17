using FitnessApp.Models;

namespace FitnessApp.Services;

public class WorkoutGenerator
{
    private readonly Random _random;

    public WorkoutGenerator(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    public IReadOnlyList<Exercise> Generate(
        IReadOnlyList<Exercise> exercises,
        IReadOnlyList<FocusMuscleGroup> focusGroups,
        IReadOnlyList<int> selectedFocusGroupIds,
        int exerciseCount,
        DateTime nowUtc,
        IReadOnlyList<int>? selectedEquipmentTypeIds = null,
        IReadOnlySet<int>? excludedExerciseIds = null)
    {
        var today = nowUtc.Date;
        var selectedEquipmentTypes = selectedEquipmentTypeIds?.ToHashSet();
        var eligible = exercises
            .Where(exercise => !exercise.IsDeleted)
            .Where(exercise => excludedExerciseIds is null || !excludedExerciseIds.Contains(exercise.Id))
            .Where(exercise => exercise.LastPerformedAtUtc is null ||
                exercise.LastPerformedAtUtc.Value.ToUniversalTime().Date != today)
            .Where(exercise => MatchesSelectedEquipmentTypes(exercise, selectedEquipmentTypes))
            .ToList();

        var selectedFocusIds = selectedFocusGroupIds
            .Where(id => focusGroups.Any(group => group.Id == id && !group.IsDeleted))
            .ToHashSet();
        if (eligible.Count == 0 || selectedFocusIds.Count == 0)
        {
            return [];
        }

        var availableFocusIds = selectedFocusIds
            .Where(id => eligible.Any(exercise => exercise.FocusMuscleGroupId == id))
            .ToHashSet();
        if (availableFocusIds.Count == 0)
        {
            return [];
        }

        var selected = new List<Exercise>();
        for (var index = 0; index < exerciseCount && eligible.Count > 0; index++)
        {
            if (!availableFocusIds.Any(id => eligible.Any(exercise => exercise.FocusMuscleGroupId == id)))
            {
                break;
            }

            var focusId = ChooseWeighted(
                availableFocusIds,
                id => CalculateFocusWeight(id, exercises, nowUtc));

            var focusExercises = eligible
                .Where(exercise => exercise.FocusMuscleGroupId == focusId)
                .ToList();
            if (focusExercises.Count == 0)
            {
                availableFocusIds.Remove(focusId);
                index--;
                continue;
            }

            var exercise = ChooseWeighted(
                focusExercises,
                item => GetExerciseWeight(item, nowUtc));
            selected.Add(exercise);
            eligible.Remove(exercise);

            if (!eligible.Any(item => item.FocusMuscleGroupId == focusId))
            {
                availableFocusIds.Remove(focusId);
            }
        }

        return selected;
    }

    private static bool MatchesSelectedEquipmentTypes(
        Exercise exercise,
        HashSet<int>? selectedEquipmentTypes)
    {
        if (selectedEquipmentTypes is null)
        {
            return true;
        }

        return exercise.RequiredEquipment
            .Where(link => link.EquipmentItem is not null && !link.EquipmentItem.IsDeleted)
            .All(link => selectedEquipmentTypes.Contains(link.EquipmentItem.EquipmentTypeId));
    }

    private static double CalculateFocusWeight(
        int focusGroupId,
        IReadOnlyList<Exercise> exercises,
        DateTime nowUtc)
    {
        var focusExercises = exercises
            .Where(exercise => exercise.FocusMuscleGroupId == focusGroupId)
            .ToList();
        var totalDone = focusExercises.Sum(exercise => exercise.TotalTimesDone);
        var lastPerformed = focusExercises
            .Select(exercise => exercise.LastPerformedAtUtc)
            .Where(value => value.HasValue)
            .Select(value => value!.Value.ToUniversalTime())
            .DefaultIfEmpty(nowUtc.AddYears(-10))
            .Max();
        var daysSince = Math.Max(0, (nowUtc.Date - lastPerformed.Date).TotalDays);
        return 1d + daysSince * 0.08d + 1d / (totalDone + 1d);
    }

    public static double GetExerciseWeight(Exercise exercise, DateTime nowUtc)
    {
        var completionWeight = 1d / (exercise.TotalTimesDone + 1d);
        var daysSince = exercise.LastPerformedAtUtc is null
            ? 365d
            : Math.Max(0, (nowUtc.Date - exercise.LastPerformedAtUtc.Value.ToUniversalTime().Date).TotalDays);
        var recencyWeight = 1d + daysSince * 0.08d;
        var ratingWeight = 0.5d + exercise.LikeRating * 0.25d;
        return completionWeight * recencyWeight * ratingWeight;
    }

    public IReadOnlyList<FocusProbabilityRow> CalculateFocusProbabilities(
        IReadOnlyList<Exercise> exercises,
        IReadOnlyList<FocusMuscleGroup> focusGroups,
        DateTime nowUtc)
    {
        var eligible = GetEligibleExercises(exercises, nowUtc);
        var candidates = focusGroups
            .Where(group => !group.IsDeleted)
            .Select(group => new
            {
                Group = group,
                Exercises = eligible.Where(exercise => exercise.FocusMuscleGroupId == group.Id).ToList()
            })
            .Where(candidate => candidate.Exercises.Count > 0)
            .Select(candidate => new
            {
                candidate.Group,
                candidate.Exercises,
                Weight = Math.Max(0.0001d, CalculateFocusWeight(candidate.Group.Id, exercises, nowUtc))
            })
            .ToList();

        var focusTotal = candidates.Sum(candidate => candidate.Weight);
        if (focusTotal <= 0d)
        {
            return [];
        }

        return candidates
            .Select(candidate =>
            {
                var focusProbability = candidate.Weight / focusTotal;
                var exerciseTotal = candidate.Exercises
                    .Sum(exercise => Math.Max(0.0001d, GetExerciseWeight(exercise, nowUtc)));
                var exerciseRows = candidate.Exercises
                    .Select(exercise =>
                    {
                        var exerciseWeight = Math.Max(0.0001d, GetExerciseWeight(exercise, nowUtc));
                        var exerciseProbability = exerciseTotal > 0d
                            ? focusProbability * exerciseWeight / exerciseTotal
                            : 0d;
                        return new ExerciseProbabilityRow(exercise.Id, exercise.Name, exerciseProbability);
                    })
                    .OrderByDescending(row => row.Percentage)
                    .ThenBy(row => row.Name)
                    .ToList();

                return new FocusProbabilityRow(
                    candidate.Group.Id,
                    candidate.Group.Name,
                    focusProbability,
                    exerciseRows);
            })
            .OrderByDescending(row => row.Percentage)
            .ThenBy(row => row.Name)
            .ToList();
    }

    public IReadOnlyList<ExerciseProbabilityRow> CalculateTopExercises(
        IReadOnlyList<Exercise> exercises,
        IReadOnlyList<FocusMuscleGroup> focusGroups,
        DateTime nowUtc,
        int count)
    {
        return CalculateFocusProbabilities(exercises, focusGroups, nowUtc)
            .SelectMany(focus => focus.Exercises)
            .OrderByDescending(row => row.Percentage)
            .ThenBy(row => row.Name)
            .Take(Math.Max(0, count))
            .ToList();
    }

    public IReadOnlyList<RecommendedFocusRow> CalculateRecommendedFocusGroups(
        IReadOnlyList<Exercise> exercises,
        IReadOnlyList<FocusMuscleGroup> focusGroups,
        DateTime nowUtc,
        int count)
    {
        var eligible = GetEligibleExercises(exercises, nowUtc);
        return focusGroups
            .Where(group => !group.IsDeleted)
            .Select(group =>
            {
                var groupExercises = eligible
                    .Where(exercise => exercise.FocusMuscleGroupId == group.Id)
                    .ToList();
                return new RecommendedFocusRow(
                    group.Id,
                    group.Name,
                    groupExercises.Sum(exercise => exercise.TotalTimesDone),
                    groupExercises.Count);
            })
            .Where(row => row.ExerciseCount > 0)
            .OrderBy(row => row.TotalTimesDone)
            .ThenBy(row => row.Name)
            .Take(Math.Max(0, count))
            .ToList();
    }

    private static IReadOnlyList<Exercise> GetEligibleExercises(
        IReadOnlyList<Exercise> exercises,
        DateTime nowUtc)
    {
        var today = nowUtc.Date;
        return exercises
            .Where(exercise => !exercise.IsDeleted)
            .Where(exercise => exercise.LastPerformedAtUtc is null ||
                exercise.LastPerformedAtUtc.Value.ToUniversalTime().Date != today)
            .ToList();
    }

    private T ChooseWeighted<T>(IEnumerable<T> items, Func<T, double> weightSelector)
    {
        var candidates = items
            .Select(item => new { Item = item, Weight = Math.Max(0.0001d, weightSelector(item)) })
            .ToList();
        var total = candidates.Sum(candidate => candidate.Weight);
        var sample = _random.NextDouble() * total;
        foreach (var candidate in candidates)
        {
            sample -= candidate.Weight;
            if (sample <= 0)
            {
                return candidate.Item;
            }
        }
        return candidates[^1].Item;
    }
}

public sealed record FocusProbabilityRow(
    int Id,
    string Name,
    double Percentage,
    IReadOnlyList<ExerciseProbabilityRow> Exercises);

public sealed record ExerciseProbabilityRow(
    int Id,
    string Name,
    double Percentage);

public sealed record RecommendedFocusRow(
    int Id,
    string Name,
    int TotalTimesDone,
    int ExerciseCount);
