using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnessApp.Migrations;

/// <inheritdoc />
public partial class _20261202171518_SpecificExerciseMaterials : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            ALTER TABLE "ExerciseEquipment" RENAME TO "ExerciseEquipment_TypeLegacy";

            CREATE TABLE "ExerciseEquipment" (
                "ExerciseId" INTEGER NOT NULL,
                "EquipmentItemId" INTEGER NOT NULL,
                CONSTRAINT "PK_ExerciseEquipment" PRIMARY KEY ("ExerciseId", "EquipmentItemId"),
                CONSTRAINT "FK_ExerciseEquipment_EquipmentItems_EquipmentItemId"
                    FOREIGN KEY ("EquipmentItemId") REFERENCES "EquipmentItems" ("Id")
                    ON DELETE RESTRICT,
                CONSTRAINT "FK_ExerciseEquipment_Exercises_ExerciseId"
                    FOREIGN KEY ("ExerciseId") REFERENCES "Exercises" ("Id")
                    ON DELETE CASCADE
            );

            INSERT INTO "ExerciseEquipment" ("ExerciseId", "EquipmentItemId")
            SELECT DISTINCT legacy."ExerciseId", item."Id"
            FROM "ExerciseEquipment_TypeLegacy" AS legacy
            INNER JOIN "EquipmentItems" AS item
                ON item."EquipmentTypeId" = legacy."EquipmentTypeId"
            WHERE item."IsDeleted" = 0;

            DROP TABLE "ExerciseEquipment_TypeLegacy";
            """);

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseEquipment_EquipmentItemId",
            table: "ExerciseEquipment",
            column: "EquipmentItemId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            ALTER TABLE "ExerciseEquipment" RENAME TO "ExerciseEquipment_ItemLegacy";

            CREATE TABLE "ExerciseEquipment" (
                "ExerciseId" INTEGER NOT NULL,
                "EquipmentTypeId" INTEGER NOT NULL,
                CONSTRAINT "PK_ExerciseEquipment" PRIMARY KEY ("ExerciseId", "EquipmentTypeId"),
                CONSTRAINT "FK_ExerciseEquipment_EquipmentTypes_EquipmentTypeId"
                    FOREIGN KEY ("EquipmentTypeId") REFERENCES "EquipmentTypes" ("Id")
                    ON DELETE RESTRICT,
                CONSTRAINT "FK_ExerciseEquipment_Exercises_ExerciseId"
                    FOREIGN KEY ("ExerciseId") REFERENCES "Exercises" ("Id")
                    ON DELETE CASCADE
            );

            INSERT INTO "ExerciseEquipment" ("ExerciseId", "EquipmentTypeId")
            SELECT DISTINCT legacy."ExerciseId", item."EquipmentTypeId"
            FROM "ExerciseEquipment_ItemLegacy" AS legacy
            INNER JOIN "EquipmentItems" AS item
                ON item."Id" = legacy."EquipmentItemId";

            DROP TABLE "ExerciseEquipment_ItemLegacy";
            """);

        migrationBuilder.CreateIndex(
            name: "IX_ExerciseEquipment_EquipmentTypeId",
            table: "ExerciseEquipment",
            column: "EquipmentTypeId");
    }
}
