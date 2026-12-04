using FitnessApp.Data;
using FitnessApp.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class StatisticsModel(FitnessDbContext db) : PageModel
{
    public int TotalWorkouts { get; private set; }
    public int TotalExerciseCompletions { get; private set; }
    public int UniqueExercises { get; private set; }
    public int ActiveTrainingDays { get; private set; }
    public RankedExercise? MostPerformedExercise { get; private set; }
    public RankedExercise? LeastPerformedExercise { get; private set; }
    public IReadOnlyList<RankedExercise> ExerciseLeaderboard { get; private set; } = [];
    public IReadOnlyList<RankedItem> FocusGroupDistribution { get; private set; } = [];
    public IReadOnlyList<MonthlyActivityItem> MonthlyActivity { get; private set; } = [];
    public IReadOnlyList<RecentSession> RecentSessions { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var sessions = await db.WorkoutSessions
            .AsNoTracking()
            .Include(session => session.ExerciseLogs)
                .ThenInclude(log => log.Sets)
            .OrderByDescending(session => session.PerformedAtUtc)
            .ToListAsync();

        TotalWorkouts = sessions.Count;
        var allLogs = sessions.SelectMany(session => session.ExerciseLogs).ToList();
        TotalExerciseCompletions = allLogs.Count;
        UniqueExercises = allLogs.Select(log => log.ExerciseId).Distinct().Count();
        ActiveTrainingDays = sessions
            .Select(session => session.PerformedAtUtc.ToLocalTime().Date)
            .Distinct()
            .Count();

        var exerciseCounts = allLogs
            .GroupBy(log => log.ExerciseNameAtLog)
            .Select(group => new RankedExercise(group.Key, group.Count()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Name)
            .ToList();

        ExerciseLeaderboard = exerciseCounts.Take(10).ToList();
        MostPerformedExercise = exerciseCounts.FirstOrDefault();

        var logCountsByExerciseId = allLogs
            .GroupBy(log => log.ExerciseId)
            .ToDictionary(group => group.Key, group => group.Count());
        var activeExercises = await db.Exercises
            .AsNoTracking()
            .Where(exercise => !exercise.IsDeleted)
            .Select(exercise => new { exercise.Id, exercise.Name })
            .ToListAsync();
        var leastPerformed = activeExercises
            .Select(exercise => new RankedExercise(
                exercise.Name,
                logCountsByExerciseId.TryGetValue(exercise.Id, out var count) ? count : 0))
            .OrderBy(item => item.Count)
            .ThenBy(item => item.Name)
            .FirstOrDefault();
        LeastPerformedExercise = leastPerformed;

        FocusGroupDistribution = allLogs
            .GroupBy(log => string.IsNullOrWhiteSpace(log.FocusGroupNameAtLog)
                ? "Unspecified"
                : log.FocusGroupNameAtLog)
            .Select(group => new RankedItem(group.Key, group.Count()))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Name)
            .Take(10)
            .ToList();

        MonthlyActivity = sessions
            .GroupBy(session =>
            {
                var localDate = session.PerformedAtUtc.ToLocalTime();
                return new { localDate.Year, localDate.Month };
            })
            .Select(group => new MonthlyActivityItem(
                new DateTime(group.Key.Year, group.Key.Month, 1),
                group.Count()))
            .OrderByDescending(item => item.Month)
            .Take(12)
            .ToList();

        RecentSessions = sessions
            .Take(5)
            .Select(session => new RecentSession(
                session.Id,
                session.PerformedAtUtc,
                session.PerformedAtUtc.ToLocalTime(),
                session.ExerciseLogs.Count,
                session.ExerciseLogs.Sum(log => log.Sets.Count)))
            .ToList();
    }

    public sealed record RankedExercise(string Name, int Count);

    public sealed record RankedItem(string Name, int Count);

    public sealed record MonthlyActivityItem(DateTime Month, int WorkoutCount);

    public sealed record RecentSession(
        int Id,
        DateTime PerformedAtUtc,
        DateTime PerformedAtLocal,
        int ExerciseCount,
        int SetCount);
}
