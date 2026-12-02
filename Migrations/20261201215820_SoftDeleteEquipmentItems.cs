using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261201215820_SoftDeleteEquipmentItems : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_EquipmentItems_EquipmentTypeId_Name",
            table: "EquipmentItems");

        migrationBuilder.AddColumn<bool>(
            name: "IsDeleted",
            table: "EquipmentItems",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentItems_EquipmentTypeId_Name",
            table: "EquipmentItems",
            columns: new[] { "EquipmentTypeId", "Name" },
            unique: true,
            filter: "\"IsDeleted\" = 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_EquipmentItems_EquipmentTypeId_Name",
            table: "EquipmentItems");

        migrationBuilder.DropColumn(
            name: "IsDeleted",
            table: "EquipmentItems");

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentItems_EquipmentTypeId_Name",
            table: "EquipmentItems",
            columns: new[] { "EquipmentTypeId", "Name" },
            unique: true);
    }
}
