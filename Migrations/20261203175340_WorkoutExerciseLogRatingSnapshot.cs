using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261203175340_WorkoutExerciseLogRatingSnapshot : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "LikeRatingAtLog",
            table: "ExerciseLogs",
            type: "INTEGER",
            nullable: false,
            defaultValue: 3);

        migrationBuilder.AddCheckConstraint(
            name: "CK_ExerciseLog_LikeRatingAtLog",
            table: "ExerciseLogs",
            sql: "\"LikeRatingAtLog\" BETWEEN 1 AND 5");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_ExerciseLog_LikeRatingAtLog",
            table: "ExerciseLogs");

        migrationBuilder.DropColumn(
            name: "LikeRatingAtLog",
            table: "ExerciseLogs");
    }
}
