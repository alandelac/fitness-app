using System.Globalization;
using FitnessApp.Data;
using FitnessApp.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class StatisticsModel(FitnessDbContext db) : PageModel
{
    private static readonly string[] FocusGroupColors =
    [
        "#0d6efd",
        "#198754",
        "#fd7e14",
        "#6f42c1",
        "#dc3545",
        "#20c997",
        "#ffc107",
        "#0dcaf0",
        "#d63384",
        "#6610f2",
        "#6c757d",
        "#795548"
    ];

    public int TotalWorkouts { get; private set; }
    public int TotalExerciseCompletions { get; private set; }
    public int UniqueExercises { get; private set; }
    public int ActiveTrainingDays { get; private set; }
    public RankedExercise? MostPerformedExercise { get; private set; }
    public RankedExercise? LeastPerformedExercise { get; private set; }
    public IReadOnlyList<RankedExercise> ExerciseLeaderboard { get; private set; } = [];
    public IReadOnlyList<RankedItem> FocusGroupDistribution { get; private set; } = [];
    public IReadOnlyList<FocusGroupSlice> FocusGroupSlices { get; private set; } = [];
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
            .ToList();

        FocusGroupSlices = BuildFocusGroupSlices(FocusGroupDistribution, TotalExerciseCompletions);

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

    public static IReadOnlyList<FocusGroupSlice> BuildFocusGroupSlices(
        IReadOnlyList<RankedItem> distribution,
        int totalCount)
    {
        if (distribution.Count == 0 || totalCount <= 0)
        {
            return [];
        }

        const double centerX = 100.0;
        const double centerY = 100.0;
        const double radius = 90.0;

        var slices = new List<FocusGroupSlice>(distribution.Count);
        var currentAngle = -Math.PI / 2.0;

        for (var i = 0; i < distribution.Count; i++)
        {
            var item = distribution[i];
            var fraction = item.Count / (double)totalCount;
            var percentage = fraction * 100.0;
            var color = FocusGroupColors[i % FocusGroupColors.Length];
            var isFullCircle = item.Count >= totalCount;

            string pathData;
            if (isFullCircle)
            {
                pathData = string.Empty;
            }
            else
            {
                var sweepAngle = fraction * 2.0 * Math.PI;
                var endAngle = currentAngle + sweepAngle;
                var x1 = centerX + radius * Math.Cos(currentAngle);
                var y1 = centerY + radius * Math.Sin(currentAngle);
                var x2 = centerX + radius * Math.Cos(endAngle);
                var y2 = centerY + radius * Math.Sin(endAngle);
                var largeArcFlag = sweepAngle > Math.PI ? 1 : 0;

                pathData = string.Create(
                    CultureInfo.InvariantCulture,
                    $"M {centerX:0.###} {centerY:0.###} L {x1:0.###} {y1:0.###} A {radius:0.###} {radius:0.###} 0 {largeArcFlag} 1 {x2:0.###} {y2:0.###} Z");
                currentAngle = endAngle;
            }

            slices.Add(new FocusGroupSlice(item.Name, item.Count, percentage, color, pathData, isFullCircle));
        }

        return slices;
    }

    public sealed record RankedExercise(string Name, int Count);

    public sealed record RankedItem(string Name, int Count);

    public sealed record FocusGroupSlice(
        string Name,
        int Count,
        double Percentage,
        string Color,
        string PathData,
        bool IsFullCircle);

    public sealed record MonthlyActivityItem(DateTime Month, int WorkoutCount);

    public sealed record RecentSession(
        int Id,
        DateTime PerformedAtUtc,
        DateTime PerformedAtLocal,
        int ExerciseCount,
        int SetCount);
}
