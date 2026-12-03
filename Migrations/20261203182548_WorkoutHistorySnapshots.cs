using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261203182548_WorkoutHistorySnapshots : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ExerciseNameAtLog",
            table: "ExerciseLogs",
            type: "TEXT",
            maxLength: 150,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "FocusGroupNameAtLog",
            table: "ExerciseLogs",
            type: "TEXT",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "DisplayNameAtLog",
            table: "ExerciseLogEquipment",
            type: "TEXT",
            maxLength: 200,
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql(
            """
            UPDATE ExerciseLogs
            SET ExerciseNameAtLog = (
                    SELECT Name
                    FROM Exercises
                    WHERE Exercises.Id = ExerciseLogs.ExerciseId
                ),
                FocusGroupNameAtLog = (
                    SELECT FocusMuscleGroups.Name
                    FROM Exercises
                    INNER JOIN FocusMuscleGroups
                        ON FocusMuscleGroups.Id = Exercises.FocusMuscleGroupId
                    WHERE Exercises.Id = ExerciseLogs.ExerciseId
                );
            """);

        migrationBuilder.Sql(
            """
            UPDATE ExerciseLogEquipment
            SET DisplayNameAtLog = (
                SELECT CASE
                    WHEN EquipmentItems.WeightValue IS NOT NULL THEN
                        EquipmentTypes.Name || ' (' ||
                        printf('%g', EquipmentItems.WeightValue) || ' ' ||
                        EquipmentItems.WeightUnit || ')'
                    WHEN EquipmentItems.BandColor IS NOT NULL AND EquipmentItems.BandColor <> '' THEN
                        EquipmentTypes.Name || ' (' || EquipmentItems.BandColor || ')'
                    ELSE EquipmentTypes.Name
                END
                FROM EquipmentItems
                INNER JOIN EquipmentTypes
                    ON EquipmentTypes.Id = EquipmentItems.EquipmentTypeId
                WHERE EquipmentItems.Id = ExerciseLogEquipment.EquipmentItemId
            );
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ExerciseNameAtLog",
            table: "ExerciseLogs");

        migrationBuilder.DropColumn(
            name: "FocusGroupNameAtLog",
            table: "ExerciseLogs");

        migrationBuilder.DropColumn(
            name: "DisplayNameAtLog",
            table: "ExerciseLogEquipment");
    }
}
