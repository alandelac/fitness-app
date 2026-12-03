using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261203043008_ExerciseMedia : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "MediaFileName",
            table: "Exercises",
            type: "TEXT",
            maxLength: 255,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "MediaRelativePath",
            table: "Exercises",
            type: "TEXT",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "MediaType",
            table: "Exercises",
            type: "TEXT",
            maxLength: 10,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "MediaYouTubeVideoId",
            table: "Exercises",
            type: "TEXT",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_Exercise_Media",
            table: "Exercises",
            sql: "(\"MediaType\" IS NULL AND \"MediaFileName\" IS NULL AND \"MediaRelativePath\" IS NULL AND \"MediaYouTubeVideoId\" IS NULL) OR (\"MediaType\" = 'Photo' AND \"MediaFileName\" IS NOT NULL AND \"MediaRelativePath\" IS NOT NULL AND \"MediaYouTubeVideoId\" IS NULL) OR (\"MediaType\" = 'Video' AND ((\"MediaFileName\" IS NOT NULL AND \"MediaRelativePath\" IS NOT NULL AND \"MediaYouTubeVideoId\" IS NULL) OR (\"MediaFileName\" IS NULL AND \"MediaRelativePath\" IS NULL AND \"MediaYouTubeVideoId\" IS NOT NULL)))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Exercise_Media",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "MediaFileName",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "MediaRelativePath",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "MediaType",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "MediaYouTubeVideoId",
            table: "Exercises");
    }
}
