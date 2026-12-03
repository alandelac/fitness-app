namespace FitnessApp.Models;

public class ExerciseLog
{
    public int Id { get; set; }

    public int WorkoutSessionId { get; set; }

    public WorkoutSession WorkoutSession { get; set; } = null!;

    public int ExerciseId { get; set; }

    public Exercise Exercise { get; set; } = null!;

    public string ExerciseNameAtLog { get; set; } = "";

    public string FocusGroupNameAtLog { get; set; } = "";

    public int OrderInSession { get; set; }

    public int LikeRatingAtLog { get; set; } = 3;

    public string? Notes { get; set; }

    public ICollection<ExerciseSet> Sets { get; set; } = new List<ExerciseSet>();

    public ICollection<ExerciseLogEquipment> EquipmentUsed { get; set; } = new List<ExerciseLogEquipment>();
}
