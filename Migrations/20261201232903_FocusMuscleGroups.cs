using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261201232903_FocusMuscleGroups : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FocusMuscleGroups",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false, collation: "NOCASE"),
                MuscleGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FocusMuscleGroups", x => x.Id);
                table.ForeignKey(
                    name: "FK_FocusMuscleGroups_MuscleGroups_MuscleGroupId",
                    column: x => x.MuscleGroupId,
                    principalTable: "MuscleGroups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FocusMuscleGroups_MuscleGroupId",
            table: "FocusMuscleGroups",
            column: "MuscleGroupId");

        migrationBuilder.CreateIndex(
            name: "IX_FocusMuscleGroups_Name",
            table: "FocusMuscleGroups",
            column: "Name",
            unique: true);

        migrationBuilder.AddColumn<int>(
            name: "FocusMuscleGroupId",
            table: "Exercises",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.Sql(
            """
            INSERT INTO "FocusMuscleGroups" ("Name", "MuscleGroupId", "IsDeleted")
            SELECT "Name", "Id", 0 FROM "MuscleGroups";

            UPDATE "Exercises"
            SET "FocusMuscleGroupId" = (
                SELECT "FocusMuscleGroups"."Id"
                FROM "FocusMuscleGroups"
                WHERE "FocusMuscleGroups"."MuscleGroupId" = "Exercises"."MuscleGroupId");
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_Exercises_MuscleGroups_MuscleGroupId",
            table: "Exercises");

        migrationBuilder.DropIndex(
            name: "IX_Exercises_MuscleGroupId_Name",
            table: "Exercises");

        migrationBuilder.AlterColumn<int>(
            name: "FocusMuscleGroupId",
            table: "Exercises",
            type: "INTEGER",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "INTEGER",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Exercises_FocusMuscleGroupId_Name",
            table: "Exercises",
            columns: new[] { "FocusMuscleGroupId", "Name" });

        migrationBuilder.AddForeignKey(
            name: "FK_Exercises_FocusMuscleGroups_FocusMuscleGroupId",
            table: "Exercises",
            column: "FocusMuscleGroupId",
            principalTable: "FocusMuscleGroups",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.DropColumn(
            name: "MuscleGroupId",
            table: "Exercises");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            PRAGMA foreign_keys = OFF;
            BEGIN TRANSACTION;

            CREATE TABLE "__focus_down_exercises" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_Exercises" PRIMARY KEY AUTOINCREMENT,
                "Description" TEXT NULL,
                "LikeRating" INTEGER NOT NULL,
                "MuscleGroupId" INTEGER NOT NULL,
                "Name" TEXT NOT NULL,
                CONSTRAINT "CK_Exercise_LikeRating" CHECK ("LikeRating" BETWEEN 1 AND 5),
                CONSTRAINT "FK_Exercises_MuscleGroups_MuscleGroupId"
                    FOREIGN KEY ("MuscleGroupId") REFERENCES "MuscleGroups" ("Id") ON DELETE RESTRICT
            );

            INSERT INTO "__focus_down_exercises" ("Id", "Description", "LikeRating", "MuscleGroupId", "Name")
            SELECT exercise."Id", exercise."Description", exercise."LikeRating",
                   focusGroup."MuscleGroupId", exercise."Name"
            FROM "Exercises" AS exercise
            INNER JOIN "FocusMuscleGroups" AS focusGroup
                ON focusGroup."Id" = exercise."FocusMuscleGroupId";

            DROP TABLE "Exercises";
            ALTER TABLE "__focus_down_exercises" RENAME TO "Exercises";
            DROP TABLE "FocusMuscleGroups";

            CREATE INDEX "IX_Exercises_MuscleGroupId_Name"
                ON "Exercises" ("MuscleGroupId", "Name");

            COMMIT;
            PRAGMA foreign_keys = ON;
            """,
            suppressTransaction: true);
    }
}
