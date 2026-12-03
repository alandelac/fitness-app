namespace FitnessApp.Models;

public class ExerciseLogEquipment
{
    public int ExerciseLogId { get; set; }

    public ExerciseLog ExerciseLog { get; set; } = null!;

    public int EquipmentItemId { get; set; }

    public EquipmentItem EquipmentItem { get; set; } = null!;

    public string DisplayNameAtLog { get; set; } = "";

    public string? LoadDescriptionAtLog { get; set; }
}
