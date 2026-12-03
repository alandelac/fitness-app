using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261203183519_WorkoutHistoryLoadSnapshot : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "LoadDescriptionAtLog",
            table: "ExerciseLogEquipment",
            type: "TEXT",
            maxLength: 100,
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE ExerciseLogEquipment
            SET LoadDescriptionAtLog = (
                SELECT CASE
                    WHEN EquipmentItems.WeightValue IS NOT NULL THEN
                        printf('%g', EquipmentItems.WeightValue) || ' ' ||
                        EquipmentItems.WeightUnit
                    WHEN EquipmentItems.BandColor IS NOT NULL AND EquipmentItems.BandColor <> '' THEN
                        EquipmentItems.BandColor
                    ELSE NULL
                END
                FROM EquipmentItems
                WHERE EquipmentItems.Id = ExerciseLogEquipment.EquipmentItemId
            );
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LoadDescriptionAtLog",
            table: "ExerciseLogEquipment");
    }
}
