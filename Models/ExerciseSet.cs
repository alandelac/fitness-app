namespace FitnessApp.Models;

public class ExerciseSet
{
    public int Id { get; set; }

    public int ExerciseLogId { get; set; }

    public ExerciseLog ExerciseLog { get; set; } = null!;

    public int SetNumber { get; set; }

    public int? Reps { get; set; }

    public double? WeightValue { get; set; }

    public WeightUnit? WeightUnit { get; set; }

    public int? DurationSeconds { get; set; }

    public string? Notes { get; set; }
}
