using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class ProfileAndAnnouncementImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnnouncementImages",
                columns: table => new
                {
                    AnnouncementId = table.Column<int>(type: "int", nullable: false),
                    Jpeg = table.Column<byte[]>(type: ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite" ? "BLOB" : "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnnouncementImages", x => x.AnnouncementId);
                    table.ForeignKey(
                        name: "FK_AnnouncementImages_Announcements_AnnouncementId",
                        column: x => x.AnnouncementId,
                        principalTable: "Announcements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RiderPhotos",
                columns: table => new
                {
                    RiderId = table.Column<int>(type: "int", nullable: false),
                    Jpeg = table.Column<byte[]>(type: ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite" ? "BLOB" : "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RiderPhotos", x => x.RiderId);
                    table.ForeignKey(
                        name: "FK_RiderPhotos_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnnouncementImages");

            migrationBuilder.DropTable(
                name: "RiderPhotos");
        }
    }
}
