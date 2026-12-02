using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261202044444_ExerciseRepository : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsDeleted",
            table: "Exercises",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "LastPerformedAtUtc",
            table: "Exercises",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TargetDurationSeconds",
            table: "Exercises",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TargetReps",
            table: "Exercises",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TargetSetCount",
            table: "Exercises",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TotalTimesDone",
            table: "Exercises",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddCheckConstraint(
            name: "CK_Exercise_TargetDuration",
            table: "Exercises",
            sql: "\"TargetDurationSeconds\" IS NULL OR \"TargetDurationSeconds\" > 0");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Exercise_TargetMetric",
            table: "Exercises",
            sql: "(\"TargetSetCount\" IS NULL AND \"TargetReps\" IS NULL AND \"TargetDurationSeconds\" IS NULL) OR (\"TargetSetCount\" IS NOT NULL AND ((\"TargetReps\" IS NOT NULL AND \"TargetDurationSeconds\" IS NULL) OR (\"TargetReps\" IS NULL AND \"TargetDurationSeconds\" IS NOT NULL)))");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Exercise_TargetReps",
            table: "Exercises",
            sql: "\"TargetReps\" IS NULL OR \"TargetReps\" >= 1");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Exercise_TargetSetCount",
            table: "Exercises",
            sql: "\"TargetSetCount\" IS NULL OR \"TargetSetCount\" >= 1");

        migrationBuilder.AddCheckConstraint(
            name: "CK_Exercise_TotalTimesDone",
            table: "Exercises",
            sql: "\"TotalTimesDone\" >= 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Exercise_TargetDuration",
            table: "Exercises");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Exercise_TargetMetric",
            table: "Exercises");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Exercise_TargetReps",
            table: "Exercises");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Exercise_TargetSetCount",
            table: "Exercises");

        migrationBuilder.DropCheckConstraint(
            name: "CK_Exercise_TotalTimesDone",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "IsDeleted",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "LastPerformedAtUtc",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "TargetDurationSeconds",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "TargetReps",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "TargetSetCount",
            table: "Exercises");

        migrationBuilder.DropColumn(
            name: "TotalTimesDone",
            table: "Exercises");
    }
}
