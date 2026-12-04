using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagement.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MoreSpecializations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Directions from the former fixed list of coach activity types that the starting list lacked.
            migrationBuilder.Sql("""
                INSERT INTO "Specializations" ("Name")
                SELECT added.name
                FROM (VALUES ('Похудение и фитнес'), ('Плавание и аквафитнес'), ('Групповые программы')) AS added(name)
                WHERE NOT EXISTS (SELECT 1 FROM "Specializations" s WHERE lower(s."Name") = lower(added.name));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Coach cards store the name itself, so removing list entries leaves them intact.
            migrationBuilder.Sql("""
                DELETE FROM "Specializations"
                WHERE "Name" IN ('Похудение и фитнес', 'Плавание и аквафитнес', 'Групповые программы');
                """);
        }
    }
}
