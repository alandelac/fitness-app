using FitnessApp.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnessApp.Data;

public class FitnessDbContext(DbContextOptions<FitnessDbContext> options) : DbContext(options)
{
    public DbSet<MuscleGroup> MuscleGroups => Set<MuscleGroup>();

    public DbSet<FocusMuscleGroup> FocusMuscleGroups => Set<FocusMuscleGroup>();

    public DbSet<Exercise> Exercises => Set<Exercise>();

    public DbSet<EquipmentType> EquipmentTypes => Set<EquipmentType>();

    public DbSet<EquipmentItem> EquipmentItems => Set<EquipmentItem>();

    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();

    public DbSet<ExerciseLog> ExerciseLogs => Set<ExerciseLog>();

    public DbSet<ExerciseSet> ExerciseSets => Set<ExerciseSet>();

    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MuscleGroup>(entity =>
        {
            entity.Property(group => group.Name)
                .HasMaxLength(100)
                .UseCollation("NOCASE")
                .IsRequired();
            entity.Property(group => group.Description).HasMaxLength(500);
            entity.HasIndex(group => group.Name).IsUnique();
        });

        modelBuilder.Entity<FocusMuscleGroup>(entity =>
        {
            entity.Property(group => group.Name)
                .HasMaxLength(100)
                .UseCollation("NOCASE")
                .IsRequired();
            entity.HasIndex(group => group.Name).IsUnique();
            entity.HasOne(group => group.MuscleGroup)
                .WithMany(group => group.FocusGroups)
                .HasForeignKey(group => group.MuscleGroupId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Exercise>(entity =>
        {
            entity.Property(exercise => exercise.Name)
                .HasMaxLength(150)
                .IsRequired();
            entity.Property(exercise => exercise.Description).HasMaxLength(1000);
            entity.Property(exercise => exercise.MediaType).HasConversion<string>().HasMaxLength(10);
            entity.Property(exercise => exercise.MediaFileName).HasMaxLength(255);
            entity.Property(exercise => exercise.MediaRelativePath).HasMaxLength(500);
            entity.Property(exercise => exercise.MediaYouTubeVideoId).HasMaxLength(20);
            entity.Property(exercise => exercise.TotalTimesDone).HasDefaultValue(0);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_Exercise_LikeRating",
                    "\"LikeRating\" BETWEEN 1 AND 5");
                table.HasCheckConstraint(
                    "CK_Exercise_TargetSetCount",
                    "\"TargetSetCount\" IS NULL OR \"TargetSetCount\" >= 1");
                table.HasCheckConstraint(
                    "CK_Exercise_TargetReps",
                    "\"TargetReps\" IS NULL OR \"TargetReps\" >= 1");
                table.HasCheckConstraint(
                    "CK_Exercise_TargetDuration",
                    "\"TargetDurationSeconds\" IS NULL OR \"TargetDurationSeconds\" > 0");
                table.HasCheckConstraint(
                    "CK_Exercise_TargetMetric",
                    "(\"TargetSetCount\" IS NULL AND \"TargetReps\" IS NULL AND \"TargetDurationSeconds\" IS NULL) OR " +
                    "(\"TargetSetCount\" IS NOT NULL AND ((\"TargetReps\" IS NOT NULL AND \"TargetDurationSeconds\" IS NULL) OR " +
                    "(\"TargetReps\" IS NULL AND \"TargetDurationSeconds\" IS NOT NULL)))");
                table.HasCheckConstraint(
                    "CK_Exercise_TotalTimesDone",
                    "\"TotalTimesDone\" >= 0");
                table.HasCheckConstraint(
                    "CK_Exercise_Media",
                    "(\"MediaType\" IS NULL AND \"MediaFileName\" IS NULL AND \"MediaRelativePath\" IS NULL AND \"MediaYouTubeVideoId\" IS NULL) OR " +
                    "(\"MediaType\" = 'Photo' AND \"MediaFileName\" IS NOT NULL AND \"MediaRelativePath\" IS NOT NULL AND \"MediaYouTubeVideoId\" IS NULL) OR " +
                    "(\"MediaType\" = 'Video' AND " +
                    "((\"MediaFileName\" IS NOT NULL AND \"MediaRelativePath\" IS NOT NULL AND \"MediaYouTubeVideoId\" IS NULL) OR " +
                    "(\"MediaFileName\" IS NULL AND \"MediaRelativePath\" IS NULL AND \"MediaYouTubeVideoId\" IS NOT NULL)))");
            });
            entity.HasIndex(exercise => new { exercise.FocusMuscleGroupId, exercise.Name });
            entity.HasOne(exercise => exercise.FocusMuscleGroup)
                .WithMany(group => group.Exercises)
                .HasForeignKey(exercise => exercise.FocusMuscleGroupId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EquipmentType>(entity =>
        {
            entity.Property(type => type.Name)
                .HasMaxLength(100)
                .UseCollation("NOCASE")
                .IsRequired();
            entity.HasIndex(type => type.Name).IsUnique();
        });

        modelBuilder.Entity<EquipmentItem>(entity =>
        {
            entity.Property(item => item.WeightUnit).HasConversion<string>().HasMaxLength(20);
            entity.Property(item => item.BandColor).HasMaxLength(50);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_EquipmentItem_Weight",
                    "\"WeightValue\" IS NULL OR \"WeightValue\" >= 0");
                table.HasCheckConstraint(
                    "CK_EquipmentItem_WeightUnitPair",
                    "(\"WeightValue\" IS NULL AND \"WeightUnit\" IS NULL) OR " +
                    "(\"WeightValue\" IS NOT NULL AND \"WeightUnit\" IS NOT NULL)");
                table.HasCheckConstraint(
                    "CK_EquipmentItem_WeightUnit",
                    "\"WeightUnit\" IS NULL OR \"WeightUnit\" IN ('Kilograms', 'Pounds')");
            });
            entity.HasOne(item => item.EquipmentType)
                .WithMany(type => type.Items)
                .HasForeignKey(item => item.EquipmentTypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExerciseEquipment>(entity =>
        {
            entity.HasKey(link => new { link.ExerciseId, link.EquipmentItemId });
            entity.HasOne(link => link.Exercise)
                .WithMany(exercise => exercise.RequiredEquipment)
                .HasForeignKey(link => link.ExerciseId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(link => link.EquipmentItem)
                .WithMany(item => item.Exercises)
                .HasForeignKey(link => link.EquipmentItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WorkoutSession>(entity =>
        {
            entity.Property(session => session.Notes).HasMaxLength(2000);
            entity.HasIndex(session => session.PerformedAtUtc);
        });

        modelBuilder.Entity<ExerciseLog>(entity =>
        {
            entity.Property(log => log.ExerciseNameAtLog).HasMaxLength(150).IsRequired();
            entity.Property(log => log.FocusGroupNameAtLog).HasMaxLength(100).IsRequired();
            entity.Property(log => log.Notes).HasMaxLength(2000);
            entity.Property(log => log.LikeRatingAtLog).HasDefaultValue(3);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint(
                    "CK_ExerciseLog_OrderInSession",
                    "\"OrderInSession\" >= 1");
                table.HasCheckConstraint(
                    "CK_ExerciseLog_LikeRatingAtLog",
                    "\"LikeRatingAtLog\" BETWEEN 1 AND 5");
            });
            entity.HasIndex(log => new { log.WorkoutSessionId, log.OrderInSession }).IsUnique();
            entity.HasIndex(log => new { log.ExerciseId, log.WorkoutSessionId });
            entity.HasOne(log => log.WorkoutSession)
                .WithMany(session => session.ExerciseLogs)
                .HasForeignKey(log => log.WorkoutSessionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(log => log.Exercise)
                .WithMany(exercise => exercise.Logs)
                .HasForeignKey(log => log.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExerciseSet>(entity =>
        {
            entity.Property(set => set.WeightUnit).HasConversion<string>().HasMaxLength(20);
            entity.Property(set => set.Notes).HasMaxLength(1000);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_ExerciseSet_SetNumber", "\"SetNumber\" >= 1");
                table.HasCheckConstraint("CK_ExerciseSet_Reps", "\"Reps\" IS NULL OR \"Reps\" >= 1");
                table.HasCheckConstraint(
                    "CK_ExerciseSet_Weight",
                    "\"WeightValue\" IS NULL OR \"WeightValue\" >= 0");
                table.HasCheckConstraint(
                    "CK_ExerciseSet_WeightUnitPair",
                    "(\"WeightValue\" IS NULL AND \"WeightUnit\" IS NULL) OR " +
                    "(\"WeightValue\" IS NOT NULL AND \"WeightUnit\" IS NOT NULL)");
                table.HasCheckConstraint(
                    "CK_ExerciseSet_WeightUnit",
                    "\"WeightUnit\" IS NULL OR \"WeightUnit\" IN ('Kilograms', 'Pounds')");
                table.HasCheckConstraint(
                    "CK_ExerciseSet_Duration",
                    "\"DurationSeconds\" IS NULL OR \"DurationSeconds\" > 0");
                table.HasCheckConstraint(
                    "CK_ExerciseSet_HasMetric",
                    "\"Reps\" IS NOT NULL OR \"WeightValue\" IS NOT NULL OR \"DurationSeconds\" IS NOT NULL");
            });
            entity.HasIndex(set => new { set.ExerciseLogId, set.SetNumber }).IsUnique();
            entity.HasOne(set => set.ExerciseLog)
                .WithMany(log => log.Sets)
                .HasForeignKey(set => set.ExerciseLogId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExerciseLogEquipment>(entity =>
        {
            entity.Property(link => link.DisplayNameAtLog).HasMaxLength(200).IsRequired();
            entity.Property(link => link.LoadDescriptionAtLog).HasMaxLength(100);
            entity.HasKey(link => new { link.ExerciseLogId, link.EquipmentItemId });
            entity.HasOne(link => link.ExerciseLog)
                .WithMany(log => log.EquipmentUsed)
                .HasForeignKey(link => link.ExerciseLogId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(link => link.EquipmentItem)
                .WithMany(item => item.ExerciseLogs)
                .HasForeignKey(link => link.EquipmentItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserProfile>(entity =>
        {
            entity.Property(profile => profile.Name).HasMaxLength(100);
        });
    }
}
