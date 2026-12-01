using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261201212937_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EquipmentTypes",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE"),
                Category = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EquipmentTypes", x => x.Id);
                table.CheckConstraint("CK_EquipmentType_Category", "\"Category\" IN ('Weight', 'ResistanceBand', 'Mat', 'Balance', 'Other')");
            });

        migrationBuilder.CreateTable(
            name: "MuscleGroups",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE"),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MuscleGroups", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WorkoutSessions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                PerformedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkoutSessions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EquipmentItems",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                EquipmentTypeId = table.Column<int>(type: "INTEGER", nullable: false),
                WeightValue = table.Column<double>(type: "REAL", nullable: true),
                WeightUnit = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                BandColor = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EquipmentItems", x => x.Id);
                table.CheckConstraint("CK_EquipmentItem_Weight", "\"WeightValue\" IS NULL OR \"WeightValue\" >= 0");
                table.CheckConstraint("CK_EquipmentItem_WeightUnit", "\"WeightUnit\" IS NULL OR \"WeightUnit\" IN ('Kilograms', 'Pounds')");
                table.CheckConstraint("CK_EquipmentItem_WeightUnitPair", "(\"WeightValue\" IS NULL AND \"WeightUnit\" IS NULL) OR (\"WeightValue\" IS NOT NULL AND \"WeightUnit\" IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_EquipmentItems_EquipmentTypes_EquipmentTypeId",
                    column: x => x.EquipmentTypeId,
                    principalTable: "EquipmentTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Exercises",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                MuscleGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                LikeRating = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Exercises", x => x.Id);
                table.CheckConstraint("CK_Exercise_LikeRating", "\"LikeRating\" BETWEEN 1 AND 5");
                table.ForeignKey(
                    name: "FK_Exercises_MuscleGroups_MuscleGroupId",
                    column: x => x.MuscleGroupId,
                    principalTable: "MuscleGroups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ExerciseEquipment",
            columns: table => new
            {
                ExerciseId = table.Column<int>(type: "INTEGER", nullable: false),
                EquipmentTypeId = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExerciseEquipment", x => new { x.ExerciseId, x.EquipmentTypeId });
                table.ForeignKey(
                    name: "FK_ExerciseEquipment_EquipmentTypes_EquipmentTypeId",
                    column: x => x.EquipmentTypeId,
                    principalTable: "EquipmentTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ExerciseEquipment_Exercises_ExerciseId",
                    column: x => x.ExerciseId,
                    principalTable: "Exercises",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ExerciseLogs",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                WorkoutSessionId = table.Column<int>(type: "INTEGER", nullable: false),
                ExerciseId = table.Column<int>(type: "INTEGER", nullable: false),
                OrderInSession = table.Column<int>(type: "INTEGER", nullable: false),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExerciseLogs", x => x.Id);
                table.CheckConstraint("CK_ExerciseLog_OrderInSession", "\"OrderInSession\" >= 1");
                table.ForeignKey(
                    name: "FK_ExerciseLogs_Exercises_ExerciseId",
                    column: x => x.ExerciseId,
                    principalTable: "Exercises",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ExerciseLogs_WorkoutSessions_WorkoutSessionId",
                    column: x => x.WorkoutSessionId,
                    principalTable: "WorkoutSessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ExerciseLogEquipment",
            columns: table => new
            {
                ExerciseLogId = table.Column<int>(type: "INTEGER", nullable: false),
                EquipmentItemId = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExerciseLogEquipment", x => new { x.ExerciseLogId, x.EquipmentItemId });
                table.ForeignKey(
                    name: "FK_ExerciseLogEquipment_EquipmentItems_EquipmentItemId",
                    column: x => x.EquipmentItemId,
                    principalTable: "EquipmentItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ExerciseLogEquipment_ExerciseLogs_ExerciseLogId",
                    column: x => x.ExerciseLogId,
                    principalTable: "ExerciseLogs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ExerciseSets",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                ExerciseLogId = table.Column<int>(type: "INTEGER", nullable: false),
                SetNumber = table.Column<int>(type: "INTEGER", nullable: false),
                Reps = table.Column<int>(type: "INTEGER", nullable: true),
                WeightValue = table.Column<double>(type: "REAL", nullable: true),
                WeightUnit = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                DurationSeconds = table.Column<int>(type: "INTEGER", nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExerciseSets", x => x.Id);
                table.CheckConstraint("CK_ExerciseSet_Duration", "\"DurationSeconds\" IS NULL OR \"DurationSeconds\" > 0");
                table.CheckConstraint("CK_ExerciseSet_HasMetric", "\"Reps\" IS NOT NULL OR \"WeightValue\" IS NOT NULL OR \"DurationSeconds\" IS NOT NULL");
                table.CheckConstraint("CK_ExerciseSet_Reps", "\"Reps\" IS NULL OR \"Reps\" >= 1");
                table.CheckConstraint("CK_ExerciseSet_SetNumber", "\"SetNumber\" >= 1");
                table.CheckConstraint("CK_ExerciseSet_Weight", "\"WeightValue\" IS NULL OR \"WeightValue\" >= 0");
                table.CheckConstraint("CK_ExerciseSet_WeightUnit", "\"WeightUnit\" IS NULL OR \"WeightUnit\" IN ('Kilograms', 'Pounds')");
                table.CheckConstraint("CK_ExerciseSet_WeightUnitPair", "(\"WeightValue\" IS NULL AND \"WeightUnit\" IS NULL) OR (\"WeightValue\" IS NOT NULL AND \"WeightUnit\" IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_ExerciseSets_ExerciseLogs_ExerciseLogId",
                    column: x => x.ExerciseLogId,
                    principalTable: "ExerciseLogs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentItems_EquipmentTypeId_Name",
            table: "EquipmentItems",
            columns: new[] { "EquipmentTypeId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentTypes_Name",
            table: "EquipmentTypes",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseEquipment_EquipmentTypeId",
            table: "ExerciseEquipment",
            column: "EquipmentTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseLogEquipment_EquipmentItemId",
            table: "ExerciseLogEquipment",
            column: "EquipmentItemId");

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseLogs_ExerciseId_WorkoutSessionId",
            table: "ExerciseLogs",
            columns: new[] { "ExerciseId", "WorkoutSessionId" });

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseLogs_WorkoutSessionId_OrderInSession",
            table: "ExerciseLogs",
            columns: new[] { "WorkoutSessionId", "OrderInSession" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Exercises_MuscleGroupId_Name",
            table: "Exercises",
            columns: new[] { "MuscleGroupId", "Name" });

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseSets_ExerciseLogId_SetNumber",
            table: "ExerciseSets",
            columns: new[] { "ExerciseLogId", "SetNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MuscleGroups_Name",
            table: "MuscleGroups",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkoutSessions_PerformedAtUtc",
            table: "WorkoutSessions",
            column: "PerformedAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ExerciseEquipment");

        migrationBuilder.DropTable(
            name: "ExerciseLogEquipment");

        migrationBuilder.DropTable(
            name: "ExerciseSets");

        migrationBuilder.DropTable(
            name: "EquipmentItems");

        migrationBuilder.DropTable(
            name: "ExerciseLogs");

        migrationBuilder.DropTable(
            name: "EquipmentTypes");

        migrationBuilder.DropTable(
            name: "Exercises");

        migrationBuilder.DropTable(
            name: "WorkoutSessions");

        migrationBuilder.DropTable(
            name: "MuscleGroups");
    }
}
