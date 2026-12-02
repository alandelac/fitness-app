namespace FitnessApp.Models;

public class ExerciseEquipment
{
    public int ExerciseId { get; set; }

    public Exercise Exercise { get; set; } = null!;

    public int EquipmentItemId { get; set; }

    public EquipmentItem EquipmentItem { get; set; } = null!;
}
