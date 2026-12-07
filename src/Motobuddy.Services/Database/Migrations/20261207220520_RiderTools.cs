using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class RiderTools : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var sqlite = ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite";
            string Type(string sqlServer, string sqliteType) => sqlite ? sqliteType : sqlServer;

            migrationBuilder.AddColumn<DateTime>(
                name: "PublishedAt",
                table: "Routes",
                type: Type("datetime2", "TEXT"),
                nullable: true);

            if (sqlite)
                migrationBuilder.Sql("ALTER TABLE Routes ADD COLUMN SourceRouteId INTEGER REFERENCES Routes(Id) ON DELETE RESTRICT");
            else
                migrationBuilder.AddColumn<int>(
                    name: "SourceRouteId",
                    table: "Routes",
                    type: Type("int", "INTEGER"),
                    nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Attended",
                table: "Participations",
                type: Type("bit", "INTEGER"),
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "FeatureNotices",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    RiderId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    RouteId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    RideId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    PeerId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    Kind = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Text = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    IsRead = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeatureNotices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FeatureNotices_Rides_RideId",
                        column: x => x.RideId,
                        principalTable: "Rides",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FeatureNotices_Routes_RouteId",
                        column: x => x.RouteId,
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Preferences",
                columns: table => new
                {
                    RiderId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    RideRegistration = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false),
                    RideChanges = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false),
                    Messages = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false),
                    SavedSearches = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false),
                    Announcements = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Preferences", x => x.RiderId);
                    table.ForeignKey(
                        name: "FK_Preferences_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoadAlerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    RouteId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    RiderId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Kind = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Text = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    IsHidden = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoadAlerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoadAlerts_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoadAlerts_Routes_RouteId",
                        column: x => x.RouteId,
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SavedSearches",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    RiderId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Kind = table.Column<string>(type: Type("nvarchar(450)", "TEXT"), nullable: false),
                    Label = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Name = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: true),
                    Region = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: true),
                    StyleId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    SurfaceId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    DifficultyId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    MinKm = table.Column<double>(type: Type("float", "REAL"), nullable: true),
                    MaxKm = table.Column<double>(type: Type("float", "REAL"), nullable: true),
                    MinRating = table.Column<double>(type: Type("float", "REAL"), nullable: true),
                    Pace = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    HasSpace = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedSearches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SavedSearches_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VerifiedReviews",
                columns: table => new
                {
                    RideId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    RiderId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Stars = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Review = table.Column<string>(type: Type("nvarchar(1000)", "TEXT"), maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerifiedReviews", x => new { x.RideId, x.RiderId });
                    table.ForeignKey(
                        name: "FK_VerifiedReviews_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VerifiedReviews_Rides_RideId",
                        column: x => x.RideId,
                        principalTable: "Rides",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Routes_SourceRouteId",
                table: "Routes",
                column: "SourceRouteId");

            migrationBuilder.CreateIndex(
                name: "IX_FeatureNotices_RideId",
                table: "FeatureNotices",
                column: "RideId");

            migrationBuilder.CreateIndex(
                name: "IX_FeatureNotices_RiderId_Id",
                table: "FeatureNotices",
                columns: new[] { "RiderId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_FeatureNotices_RouteId",
                table: "FeatureNotices",
                column: "RouteId");

            migrationBuilder.CreateIndex(
                name: "IX_RoadAlerts_RiderId",
                table: "RoadAlerts",
                column: "RiderId");

            migrationBuilder.CreateIndex(
                name: "IX_RoadAlerts_RouteId_ExpiresAt",
                table: "RoadAlerts",
                columns: new[] { "RouteId", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_Kind_RiderId",
                table: "SavedSearches",
                columns: new[] { "Kind", "RiderId" });

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_RiderId",
                table: "SavedSearches",
                column: "RiderId");

            migrationBuilder.CreateIndex(
                name: "IX_VerifiedReviews_RiderId",
                table: "VerifiedReviews",
                column: "RiderId");

            if (!sqlite)
                migrationBuilder.AddForeignKey(
                    name: "FK_Routes_Routes_SourceRouteId",
                    table: "Routes",
                    column: "SourceRouteId",
                    principalTable: "Routes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Routes_Routes_SourceRouteId",
                table: "Routes");

            migrationBuilder.DropTable(
                name: "FeatureNotices");

            migrationBuilder.DropTable(
                name: "Preferences");

            migrationBuilder.DropTable(
                name: "RoadAlerts");

            migrationBuilder.DropTable(
                name: "SavedSearches");

            migrationBuilder.DropTable(
                name: "VerifiedReviews");

            migrationBuilder.DropIndex(
                name: "IX_Routes_SourceRouteId",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "SourceRouteId",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "Attended",
                table: "Participations");
        }
    }
}
