using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class Administration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var sqlite = ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite";
            string Type(string sqlServer, string sqliteType) => sqlite ? sqliteType : sqlServer;

            migrationBuilder.AddColumn<bool>(
                name: "IsRemoved",
                table: "Routes",
                type: Type("bit", "INTEGER"),
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsRemoved",
                table: "Rides",
                type: Type("bit", "INTEGER"),
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SuspendedUntil",
                table: "Riders",
                type: Type("datetime2", "TEXT"),
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AccountNotices",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    RiderId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Text = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    TicketId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountNotices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Announcements",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    Title = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Body = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Audience = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    StartsAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: true),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Announcements", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Audit",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    AdministratorId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Target = table.Column<string>(type: Type("nvarchar(30)", "TEXT"), maxLength: 30, nullable: false),
                    TargetId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Action = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Reason = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Audit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ContentReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    ReporterId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Target = table.Column<string>(type: Type("nvarchar(30)", "TEXT"), maxLength: 30, nullable: false),
                    TargetId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Reason = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Description = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: true),
                    Status = table.Column<string>(type: Type("nvarchar(20)", "TEXT"), maxLength: 20, nullable: false),
                    MergedIntoId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContentReports_Riders_ReporterId",
                        column: x => x.ReporterId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Settings",
                columns: table => new
                {
                    Key = table.Column<string>(type: Type("nvarchar(80)", "TEXT"), maxLength: 80, nullable: false),
                    Value = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "Tickets",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    RiderId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    AdministratorId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    Title = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Description = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Category = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Priority = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Status = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tickets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tickets_Riders_AdministratorId",
                        column: x => x.AdministratorId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Tickets_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TicketReplies",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    TicketId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    AuthorId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Text = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: false),
                    Internal = table.Column<bool>(type: Type("bit", "INTEGER"), nullable: false),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketReplies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TicketReplies_Tickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "Tickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountNotices_RiderId_CreatedAt",
                table: "AccountNotices",
                columns: new[] { "RiderId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Audit_Target_TargetId_Id",
                table: "Audit",
                columns: new[] { "Target", "TargetId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ContentReports_ReporterId_Target_TargetId",
                table: "ContentReports",
                columns: new[] { "ReporterId", "Target", "TargetId" },
                unique: true,
                filter: "[Status] = 'Open'");

            migrationBuilder.CreateIndex(
                name: "IX_ContentReports_Target_TargetId",
                table: "ContentReports",
                columns: new[] { "Target", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_TicketReplies_TicketId",
                table: "TicketReplies",
                column: "TicketId");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_AdministratorId",
                table: "Tickets",
                column: "AdministratorId");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_RiderId_CreatedAt",
                table: "Tickets",
                columns: new[] { "RiderId", "CreatedAt" });
            migrationBuilder.Sql("""
                INSERT INTO ContentReports (ReporterId, Target, TargetId, Reason, Status, CreatedAt)
                SELECT ReporterId, 'message', MessageId, Reason, 'Open', CreatedAt FROM MessageReports
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountNotices");

            migrationBuilder.DropTable(
                name: "Announcements");

            migrationBuilder.DropTable(
                name: "Audit");

            migrationBuilder.DropTable(
                name: "ContentReports");

            migrationBuilder.DropTable(
                name: "Settings");

            migrationBuilder.DropTable(
                name: "TicketReplies");

            migrationBuilder.DropTable(
                name: "Tickets");

            migrationBuilder.DropColumn(
                name: "IsRemoved",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "IsRemoved",
                table: "Rides");

            migrationBuilder.DropColumn(
                name: "SuspendedUntil",
                table: "Riders");
        }
    }
}
