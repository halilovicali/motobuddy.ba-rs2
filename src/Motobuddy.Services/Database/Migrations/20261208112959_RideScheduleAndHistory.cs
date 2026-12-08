using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class RideScheduleAndHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "EstimatedDurationSeconds",
                table: "Rides",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.Sql("""
                UPDATE Rides
                SET EstimatedDurationSeconds = CASE
                    WHEN (SELECT DurationSeconds FROM Routes WHERE Id = Rides.RouteId) < 1 THEN 1
                    ELSE CEILING((SELECT DurationSeconds FROM Routes WHERE Id = Rides.RouteId))
                END;
                """);

            migrationBuilder.AddColumn<string>(
                name: "DecisionReason",
                table: "Participations",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Detail",
                table: "Notifications",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ParticipationEvents",
                columns: table => new
                {
                    Id = table.Column<int>(
                        type: ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite" ? "INTEGER" : "int",
                        nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1")
                        .Annotation("Sqlite:Autoincrement", true),
                    RideId = table.Column<int>(type: "int", nullable: false),
                    RiderId = table.Column<int>(type: "int", nullable: false),
                    ActorId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParticipationEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ParticipationEvents_Participations_RideId_RiderId",
                        columns: x => new { x.RideId, x.RiderId },
                        principalTable: "Participations",
                        principalColumns: new[] { "RideId", "RiderId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ParticipationEvents_Riders_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParticipationEvents_ActorId",
                table: "ParticipationEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_ParticipationEvents_RideId_RiderId",
                table: "ParticipationEvents",
                columns: new[] { "RideId", "RiderId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ParticipationEvents");

            migrationBuilder.DropColumn(
                name: "EstimatedDurationSeconds",
                table: "Rides");

            migrationBuilder.DropColumn(
                name: "DecisionReason",
                table: "Participations");

            migrationBuilder.DropColumn(
                name: "Detail",
                table: "Notifications");
        }
    }
}
