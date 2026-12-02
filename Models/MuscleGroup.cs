namespace FitnessApp.Models;

public class MuscleGroup
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public ICollection<FocusMuscleGroup> FocusGroups { get; set; } = new List<FocusMuscleGroup>();
}
