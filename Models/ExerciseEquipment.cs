namespace FitnessApp.Models;

public class ExerciseEquipment
{
    public int ExerciseId { get; set; }

    public Exercise Exercise { get; set; } = null!;

    public int EquipmentTypeId { get; set; }

    public EquipmentType EquipmentType { get; set; } = null!;
}
