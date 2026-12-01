namespace FitnessApp.Models;

public class EquipmentItem
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public int EquipmentTypeId { get; set; }

    public EquipmentType EquipmentType { get; set; } = null!;

    public double? WeightValue { get; set; }

    public WeightUnit? WeightUnit { get; set; }

    public string? BandColor { get; set; }

    public ICollection<ExerciseLogEquipment> ExerciseLogs { get; set; } = new List<ExerciseLogEquipment>();
}
