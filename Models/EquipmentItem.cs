namespace FitnessApp.Models;

public class EquipmentItem
{
    public int Id { get; set; }

    public int EquipmentTypeId { get; set; }

    public EquipmentType EquipmentType { get; set; } = null!;

    public double? WeightValue { get; set; }

    public WeightUnit? WeightUnit { get; set; }

    public string? BandColor { get; set; }

    public bool IsDeleted { get; set; }

    public ICollection<ExerciseEquipment> Exercises { get; set; } = new List<ExerciseEquipment>();

    public ICollection<ExerciseLogEquipment> ExerciseLogs { get; set; } = new List<ExerciseLogEquipment>();
}
