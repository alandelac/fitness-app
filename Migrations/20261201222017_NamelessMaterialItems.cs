using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261201222017_NamelessMaterialItems : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_EquipmentType_Category",
            table: "EquipmentTypes");

        migrationBuilder.DropIndex(
            name: "IX_EquipmentItems_EquipmentTypeId_Name",
            table: "EquipmentItems");

        migrationBuilder.DropColumn(
            name: "Category",
            table: "EquipmentTypes");

        migrationBuilder.DropColumn(
            name: "Description",
            table: "EquipmentTypes");

        migrationBuilder.DropColumn(
            name: "Name",
            table: "EquipmentItems");

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentItems_EquipmentTypeId",
            table: "EquipmentItems",
            column: "EquipmentTypeId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_EquipmentItems_EquipmentTypeId",
            table: "EquipmentItems");

        migrationBuilder.AddColumn<string>(
            name: "Category",
            table: "EquipmentTypes",
            type: "TEXT",
            maxLength: 30,
            nullable: false,
            defaultValue: "Other");

        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "EquipmentTypes",
            type: "TEXT",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Name",
            table: "EquipmentItems",
            type: "TEXT",
            maxLength: 150,
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql(
            "UPDATE EquipmentItems SET Name = 'Material ' || Id");

        migrationBuilder.AddCheckConstraint(
            name: "CK_EquipmentType_Category",
            table: "EquipmentTypes",
            sql: "\"Category\" IN ('Weight', 'ResistanceBand', 'Mat', 'Balance', 'Other')");

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentItems_EquipmentTypeId_Name",
            table: "EquipmentItems",
            columns: new[] { "EquipmentTypeId", "Name" },
            unique: true,
            filter: "\"IsDeleted\" = 0");
    }
}
