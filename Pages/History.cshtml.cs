using FitnessApp.Data;
using FitnessApp.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Pages;

public class HistoryModel(FitnessDbContext db) : PageModel
{
    public IReadOnlyList<WorkoutSession> Sessions { get; private set; } = [];

    public static IReadOnlyList<SetSummary> SummarizeSets(IEnumerable<ExerciseSet> sets)
    {
        return sets
            .OrderBy(set => set.SetNumber)
            .GroupBy(set => new
            {
                set.Reps,
                set.WeightValue,
                set.WeightUnit,
                set.DurationSeconds
            })
            .Select(group => new
            {
                FirstSetNumber = group.Min(set => set.SetNumber),
                Summary = new SetSummary(
                    group.Count(),
                    group.Key.Reps,
                    group.Key.WeightValue,
                    group.Key.WeightUnit,
                    group.Key.DurationSeconds)
            })
            .OrderBy(item => item.FirstSetNumber)
            .Select(item => item.Summary)
            .ToList();
    }

    public async Task OnGetAsync()
    {
        Sessions = await db.WorkoutSessions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(session => session.ExerciseLogs.OrderBy(log => log.OrderInSession))
                .ThenInclude(log => log.Sets.OrderBy(set => set.SetNumber))
            .Include(session => session.ExerciseLogs)
                .ThenInclude(log => log.EquipmentUsed.OrderBy(link => link.DisplayNameAtLog))
            .OrderByDescending(session => session.PerformedAtUtc)
            .ToListAsync();
    }

    public sealed record SetSummary(
        int SetCount,
        int? Reps,
        double? WeightValue,
        WeightUnit? WeightUnit,
        int? DurationSeconds);
}
