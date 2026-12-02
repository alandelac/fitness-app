namespace FitnessApp.Models;

public class WorkoutSession
{
    public int Id { get; set; }

    public DateTime PerformedAtUtc { get; set; }

    public string? Notes { get; set; }

    public ICollection<ExerciseLog> ExerciseLogs { get; set; } = new List<ExerciseLog>();
}
