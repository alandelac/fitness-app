namespace FitnessApp.Models;

public class Exercise
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public int FocusMuscleGroupId { get; set; }

    public FocusMuscleGroup FocusMuscleGroup { get; set; } = null!;

    public int LikeRating { get; set; } = 3;

    public int? TargetSetCount { get; set; }

    public int? TargetReps { get; set; }

    public int? TargetDurationSeconds { get; set; }

    public int TotalTimesDone { get; set; }

    public DateTime? LastPerformedAtUtc { get; set; }

    public bool IsDeleted { get; set; }

    public ExerciseMediaType? MediaType { get; set; }

    public string? MediaFileName { get; set; }

    public string? MediaRelativePath { get; set; }

    public string? MediaYouTubeVideoId { get; set; }

    public ICollection<ExerciseEquipment> RequiredEquipment { get; set; } = new List<ExerciseEquipment>();

    public ICollection<ExerciseLog> Logs { get; set; } = new List<ExerciseLog>();
}
