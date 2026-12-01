namespace FitnessApp.Models;

public class EquipmentType
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public EquipmentCategory Category { get; set; }

    public string? Description { get; set; }

    public ICollection<EquipmentItem> Items { get; set; } = new List<EquipmentItem>();

    public ICollection<ExerciseEquipment> Exercises { get; set; } = new List<ExerciseEquipment>();
}
