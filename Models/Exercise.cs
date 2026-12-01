namespace FitnessApp.Models;

public class Exercise
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public int MuscleGroupId { get; set; }

    public MuscleGroup MuscleGroup { get; set; } = null!;

    public int LikeRating { get; set; }

    public ICollection<ExerciseEquipment> RequiredEquipment { get; set; } = new List<ExerciseEquipment>();

    public ICollection<ExerciseLog> Logs { get; set; } = new List<ExerciseLog>();
}
