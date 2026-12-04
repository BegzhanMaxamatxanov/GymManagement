using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GymManagement.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Specializations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Specializations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Specializations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Specializations_Name",
                table: "Specializations",
                column: "Name",
                unique: true);

            // The starting list, plus whatever coaches and applicants already use.
            migrationBuilder.Sql("""
                INSERT INTO "Specializations" ("Name")
                VALUES ('Силовые тренировки'), ('Персональный тренинг'), ('Бодибилдинг'), ('Пауэрлифтинг'),
                       ('Тяжёлая атлетика'), ('Лёгкая атлетика'), ('Кроссфит'), ('Функциональный тренинг'),
                       ('Кардио и HYROX'), ('Йога и растяжка'), ('Бокс и единоборства'), ('Реабилитация');

                INSERT INTO "Specializations" ("Name")
                SELECT DISTINCT ON (lower(used.name)) used.name
                FROM (
                    SELECT left(btrim("Specialization"), 100) AS name FROM "Trainers"
                    UNION
                    SELECT left(btrim("RequestedSpecialization"), 100) FROM "Users"
                ) AS used
                WHERE used.name <> ''
                  AND NOT EXISTS (SELECT 1 FROM "Specializations" s WHERE lower(s."Name") = lower(used.name))
                ORDER BY lower(used.name), used.name;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Specializations");
        }
    }
}
