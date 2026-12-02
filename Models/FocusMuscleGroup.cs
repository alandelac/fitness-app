namespace FitnessApp.Models;

public class FocusMuscleGroup
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public int MuscleGroupId { get; set; }

    public MuscleGroup MuscleGroup { get; set; } = null!;

    public bool IsDeleted { get; set; }

    public ICollection<Exercise> Exercises { get; set; } = new List<Exercise>();
}
