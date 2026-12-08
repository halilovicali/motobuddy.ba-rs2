using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class RouteRegions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                migrationBuilder.Sql("""
                    ALTER TABLE Routes ADD COLUMN RegionId INTEGER REFERENCES Categories(Id) ON DELETE RESTRICT;

                    INSERT INTO Categories (Kind, Name, NormalizedName, IsActive)
                    SELECT 4, MIN(RegionName), UPPER(RegionName), 1
                    FROM (SELECT COALESCE(NULLIF(TRIM(Region), ''), 'Unspecified') AS RegionName FROM Routes)
                    GROUP BY UPPER(RegionName);

                    UPDATE Routes SET RegionId = (
                        SELECT Id FROM Categories
                        WHERE Kind = 4 AND NormalizedName = UPPER(COALESCE(NULLIF(TRIM(Routes.Region), ''), 'Unspecified'))
                    );
                    ALTER TABLE Routes DROP COLUMN Region;
                    CREATE INDEX IX_Routes_RegionId ON Routes (RegionId);

                    CREATE TRIGGER TR_Routes_RequireRegion_Insert BEFORE INSERT ON Routes
                    WHEN NEW.RegionId IS NULL
                    BEGIN SELECT RAISE(ABORT, 'A route requires a region.'); END;
                    CREATE TRIGGER TR_Routes_RequireRegion_Update BEFORE UPDATE OF RegionId ON Routes
                    WHEN NEW.RegionId IS NULL
                    BEGIN SELECT RAISE(ABORT, 'A route requires a region.'); END;
                    """);
                return;
            }

            migrationBuilder.AddColumn<int>(
                name: "RegionId",
                table: "Routes",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedName",
                table: "Categories",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Categories",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60);

            migrationBuilder.Sql("""
                INSERT INTO Categories (Kind, Name, NormalizedName, IsActive)
                SELECT 4, MIN(RegionName), UPPER(RegionName), 1
                FROM (SELECT COALESCE(NULLIF(TRIM(Region), ''), 'Unspecified') AS RegionName FROM Routes) AS names
                GROUP BY UPPER(RegionName);

                UPDATE route SET RegionId = category.Id
                FROM Routes AS route
                JOIN Categories AS category
                    ON category.Kind = 4 AND category.NormalizedName = UPPER(COALESCE(NULLIF(TRIM(route.Region), ''), 'Unspecified'));
                """);

            migrationBuilder.AlterColumn<int>(
                name: "RegionId", table: "Routes", type: "int", nullable: false,
                oldClrType: typeof(int), oldType: "int", oldNullable: true);

            migrationBuilder.DropColumn(name: "Region", table: "Routes");

            migrationBuilder.CreateIndex(
                name: "IX_Routes_RegionId",
                table: "Routes",
                column: "RegionId");

            migrationBuilder.AddForeignKey(
                name: "FK_Routes_Categories_RegionId",
                table: "Routes",
                column: "RegionId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Routes_Categories_RegionId",
                table: "Routes");

            migrationBuilder.DropIndex(
                name: "IX_Routes_RegionId",
                table: "Routes");

            migrationBuilder.AddColumn<string>(
                name: "Region",
                table: "Routes",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE route SET Region = category.Name
                FROM Routes AS route JOIN Categories AS category ON route.RegionId = category.Id;
                """);

            migrationBuilder.DropColumn(name: "RegionId", table: "Routes");
            migrationBuilder.Sql("DELETE FROM Categories WHERE Kind = 4;");

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedName",
                table: "Categories",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Categories",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);
        }
    }
}
