using FitnessApp.Data;
using FitnessApp.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class IndexModel(FitnessDbContext db, UserProfileService userProfileService) : PageModel
{
    public static readonly int[] AllowedRanges = [7, 30, 365];

    public int SelectedRange { get; private set; } = 7;

    public IReadOnlyList<DailyExerciseCount> DailyCounts { get; private set; } = [];

    public int TotalExercises { get; private set; }

    public int ActiveDaysCount { get; private set; }

    public int MaxDailyCount { get; private set; }

    public int YAxisMax { get; private set; } = 4;

    public IReadOnlyList<int> YAxisTicks { get; private set; } = [0, 1, 2, 3, 4];

    public LastWorkoutSummary? LastWorkout { get; private set; }

    public string? UserName { get; private set; }

    public async Task OnGetAsync(int? range = null)
    {
        var timeZone = TimeZoneInfo.Local;
        var todayLocal = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone));
        UserName = await userProfileService.GetNameAsync();
        await LoadChartAsync(range, todayLocal, timeZone);
        await LoadLastWorkoutAsync(timeZone);
    }

    public async Task LoadLastWorkoutAsync(TimeZoneInfo timeZone)
    {
        var latest = await db.WorkoutSessions
            .AsNoTracking()
            .OrderByDescending(session => session.PerformedAtUtc)
            .ThenByDescending(session => session.Id)
            .Select(session => new
            {
                session.PerformedAtUtc,
                FocusGroups = session.ExerciseLogs
                    .OrderBy(log => log.OrderInSession)
                    .Select(log => log.FocusGroupNameAtLog)
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (latest is null)
        {
            LastWorkout = null;
            return;
        }

        var performedAtUtc = DateTime.SpecifyKind(latest.PerformedAtUtc, DateTimeKind.Utc);
        var performedAtLocal = TimeZoneInfo.ConvertTimeFromUtc(performedAtUtc, timeZone);
        var distinctFocusGroups = latest.FocusGroups
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        LastWorkout = new LastWorkoutSummary(
            performedAtUtc,
            performedAtLocal,
            latest.FocusGroups.Count,
            distinctFocusGroups);
    }

    public async Task LoadChartAsync(int? range, DateOnly todayLocal, TimeZoneInfo timeZone)
    {
        SelectedRange = NormalizeRange(range);
        var startDateLocal = todayLocal.AddDays(-(SelectedRange - 1));
        var utcStartBuffer = startDateLocal.AddDays(-1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var utcEndBuffer = todayLocal.AddDays(2).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var sessionCounts = await db.WorkoutSessions
            .AsNoTracking()
            .Where(session => session.PerformedAtUtc >= utcStartBuffer && session.PerformedAtUtc < utcEndBuffer)
            .Select(session => new
            {
                session.PerformedAtUtc,
                ExerciseCount = session.ExerciseLogs.Count
            })
            .ToListAsync();

        var countsByDate = sessionCounts
            .Select(item => new
            {
                LocalDate = DateOnly.FromDateTime(
                    TimeZoneInfo.ConvertTimeFromUtc(
                        DateTime.SpecifyKind(item.PerformedAtUtc, DateTimeKind.Utc),
                        timeZone)),
                item.ExerciseCount
            })
            .Where(item => item.LocalDate >= startDateLocal && item.LocalDate <= todayLocal)
            .GroupBy(item => item.LocalDate)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.ExerciseCount));

        var dailyCounts = new List<DailyExerciseCount>(SelectedRange);
        for (var i = 0; i < SelectedRange; i++)
        {
            var date = startDateLocal.AddDays(i);
            dailyCounts.Add(new DailyExerciseCount(date, countsByDate.GetValueOrDefault(date, 0)));
        }

        DailyCounts = dailyCounts;
        TotalExercises = dailyCounts.Sum(item => item.Count);
        ActiveDaysCount = dailyCounts.Count(item => item.Count > 0);
        MaxDailyCount = dailyCounts.Count > 0 ? dailyCounts.Max(item => item.Count) : 0;

        var step = Math.Max(1, (int)Math.Ceiling(MaxDailyCount / 4.0));
        YAxisMax = step * 4;
        YAxisTicks = [0, step, step * 2, step * 3, step * 4];
    }

    public static int NormalizeRange(int? range)
    {
        return range is 7 or 30 or 365 ? range.Value : 7;
    }

    public sealed record DailyExerciseCount(DateOnly Date, int Count);

    public sealed record LastWorkoutSummary(
        DateTime PerformedAtUtc,
        DateTime PerformedAtLocal,
        int ExerciseCount,
        IReadOnlyList<string> FocusGroups);
}
