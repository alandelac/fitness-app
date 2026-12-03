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
        DateTime nowUtc)
    {
        var today = nowUtc.Date;
        var eligible = exercises
            .Where(exercise => !exercise.IsDeleted)
            .Where(exercise => exercise.LastPerformedAtUtc is null ||
                exercise.LastPerformedAtUtc.Value.ToUniversalTime().Date != today)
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
