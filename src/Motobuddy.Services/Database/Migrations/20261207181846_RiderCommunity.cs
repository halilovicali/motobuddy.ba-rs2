using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class RiderCommunity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var sqlite = ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite";
            var integer = sqlite ? "INTEGER" : "int";
            var boolean = sqlite ? "INTEGER" : "bit";
            var timestamp = sqlite ? "TEXT" : "datetime2";

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                table: "Rides",
                type: boolean,
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Blocks",
                columns: table => new
                {
                    BlockerId = table.Column<int>(type: integer, nullable: false),
                    BlockedId = table.Column<int>(type: integer, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Blocks", x => new { x.BlockerId, x.BlockedId });
                    table.ForeignKey(
                        name: "FK_Blocks_Riders_BlockedId",
                        column: x => x.BlockedId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Blocks_Riders_BlockerId",
                        column: x => x.BlockerId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Comments",
                columns: table => new
                {
                    Id = table.Column<int>(type: integer, nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    RiderId = table.Column<int>(type: integer, nullable: false),
                    RouteId = table.Column<int>(type: integer, nullable: true),
                    RideId = table.Column<int>(type: integer, nullable: true),
                    Text = table.Column<string>(type: sqlite ? "TEXT" : "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsHidden = table.Column<bool>(type: boolean, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: timestamp, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Comments", x => x.Id);
                    table.CheckConstraint("CK_Comments_Target", "([RouteId] IS NULL AND [RideId] IS NOT NULL) OR ([RouteId] IS NOT NULL AND [RideId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_Comments_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Comments_Rides_RideId",
                        column: x => x.RideId,
                        principalTable: "Rides",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Comments_Routes_RouteId",
                        column: x => x.RouteId,
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Follows",
                columns: table => new
                {
                    FollowerId = table.Column<int>(type: integer, nullable: false),
                    FollowedId = table.Column<int>(type: integer, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Follows", x => new { x.FollowerId, x.FollowedId });
                    table.ForeignKey(
                        name: "FK_Follows_Riders_FollowedId",
                        column: x => x.FollowedId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Follows_Riders_FollowerId",
                        column: x => x.FollowerId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Messages",
                columns: table => new
                {
                    Id = table.Column<int>(type: integer, nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    SenderId = table.Column<int>(type: integer, nullable: false),
                    RecipientId = table.Column<int>(type: integer, nullable: true),
                    RideId = table.Column<int>(type: integer, nullable: true),
                    Text = table.Column<string>(type: sqlite ? "TEXT" : "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsHidden = table.Column<bool>(type: boolean, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: timestamp, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Messages", x => x.Id);
                    table.CheckConstraint("CK_Messages_Target", "([RecipientId] IS NULL AND [RideId] IS NOT NULL) OR ([RecipientId] IS NOT NULL AND [RideId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_Messages_Riders_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Messages_Riders_SenderId",
                        column: x => x.SenderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Messages_Rides_RideId",
                        column: x => x.RideId,
                        principalTable: "Rides",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reactions",
                columns: table => new
                {
                    Id = table.Column<int>(type: integer, nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    RiderId = table.Column<int>(type: integer, nullable: false),
                    RouteId = table.Column<int>(type: integer, nullable: true),
                    RideId = table.Column<int>(type: integer, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reactions", x => x.Id);
                    table.CheckConstraint("CK_Reactions_Target", "([RouteId] IS NULL AND [RideId] IS NOT NULL) OR ([RouteId] IS NOT NULL AND [RideId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_Reactions_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reactions_Rides_RideId",
                        column: x => x.RideId,
                        principalTable: "Rides",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reactions_Routes_RouteId",
                        column: x => x.RouteId,
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MessageReports",
                columns: table => new
                {
                    MessageId = table.Column<int>(type: integer, nullable: false),
                    ReporterId = table.Column<int>(type: integer, nullable: false),
                    Reason = table.Column<string>(type: sqlite ? "TEXT" : "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: timestamp, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageReports", x => new { x.MessageId, x.ReporterId });
                    table.ForeignKey(
                        name: "FK_MessageReports_Messages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Messages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MessageReports_Riders_ReporterId",
                        column: x => x.ReporterId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Blocks_BlockedId",
                table: "Blocks",
                column: "BlockedId");

            migrationBuilder.CreateIndex(
                name: "IX_Comments_RideId_Id",
                table: "Comments",
                columns: new[] { "RideId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Comments_RiderId",
                table: "Comments",
                column: "RiderId");

            migrationBuilder.CreateIndex(
                name: "IX_Comments_RouteId_Id",
                table: "Comments",
                columns: new[] { "RouteId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Follows_FollowedId",
                table: "Follows",
                column: "FollowedId");

            migrationBuilder.CreateIndex(
                name: "IX_MessageReports_ReporterId",
                table: "MessageReports",
                column: "ReporterId");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_RecipientId",
                table: "Messages",
                column: "RecipientId");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_RideId_Id",
                table: "Messages",
                columns: new[] { "RideId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Messages_SenderId_RecipientId_Id",
                table: "Messages",
                columns: new[] { "SenderId", "RecipientId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Reactions_RideId_RiderId",
                table: "Reactions",
                columns: new[] { "RideId", "RiderId" },
                unique: true,
                filter: "[RideId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Reactions_RiderId",
                table: "Reactions",
                column: "RiderId");

            migrationBuilder.CreateIndex(
                name: "IX_Reactions_RouteId_RiderId",
                table: "Reactions",
                columns: new[] { "RouteId", "RiderId" },
                unique: true,
                filter: "[RouteId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Blocks");

            migrationBuilder.DropTable(
                name: "Comments");

            migrationBuilder.DropTable(
                name: "Follows");

            migrationBuilder.DropTable(
                name: "MessageReports");

            migrationBuilder.DropTable(
                name: "Reactions");

            migrationBuilder.DropTable(
                name: "Messages");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                table: "Rides");
        }
    }
}
