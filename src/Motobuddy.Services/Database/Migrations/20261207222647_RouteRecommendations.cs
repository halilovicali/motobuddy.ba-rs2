using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class RouteRecommendations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var sqlite = ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite";
            string Type(string sqlServer, string sqliteType) => sqlite ? sqliteType : sqlServer;

            migrationBuilder.CreateTable(
                name: "RecommendationFeedback",
                columns: table => new
                {
                    RiderId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Kind = table.Column<string>(type: Type("nvarchar(10)", "TEXT"), maxLength: 10, nullable: false),
                    ItemId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    RouteId = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    CreatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecommendationFeedback", x => new { x.RiderId, x.Kind, x.ItemId });
                    table.ForeignKey(
                        name: "FK_RecommendationFeedback_Riders_RiderId",
                        column: x => x.RiderId,
                        principalTable: "Riders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecommendationFeedback_Routes_RouteId",
                        column: x => x.RouteId,
                        principalTable: "Routes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecommendationVersions",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false)
                        .Annotation(sqlite ? "Sqlite:Autoincrement" : "SqlServer:Identity", sqlite ? true : "1, 1"),
                    RequestedBy = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Status = table.Column<string>(type: Type("nvarchar(15)", "TEXT"), maxLength: 15, nullable: false),
                    Failure = table.Column<string>(type: Type("nvarchar(500)", "TEXT"), maxLength: 500, nullable: true),
                    RequestedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: false),
                    StartedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: true),
                    FinishedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: true),
                    InteractionCount = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    TrainingPairs = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    EvaluationPairs = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    RiderCount = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    RouteCount = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    Rmse = table.Column<double>(type: Type("float", "REAL"), nullable: true),
                    Mae = table.Column<double>(type: Type("float", "REAL"), nullable: true),
                    BaselineRmse = table.Column<double>(type: Type("float", "REAL"), nullable: true),
                    RiderIdsJson = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: true),
                    RouteIdsJson = table.Column<string>(type: Type("nvarchar(max)", "TEXT"), nullable: true),
                    ModelData = table.Column<byte[]>(type: Type("varbinary(max)", "BLOB"), nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecommendationVersions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecommendationDeployments",
                columns: table => new
                {
                    Id = table.Column<int>(type: Type("int", "INTEGER"), nullable: false),
                    VersionId = table.Column<int>(type: Type("int", "INTEGER"), nullable: true),
                    ActivatedAt = table.Column<DateTime>(type: Type("datetime2", "TEXT"), nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecommendationDeployments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecommendationDeployments_RecommendationVersions_VersionId",
                        column: x => x.VersionId,
                        principalTable: "RecommendationVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "RecommendationDeployments",
                columns: new[] { "Id", "ActivatedAt", "VersionId" },
                values: new object[] { 1, null, null });

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationDeployments_VersionId",
                table: "RecommendationDeployments",
                column: "VersionId");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationFeedback_RouteId",
                table: "RecommendationFeedback",
                column: "RouteId");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationVersions_Status_Id",
                table: "RecommendationVersions",
                columns: new[] { "Status", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecommendationDeployments");

            migrationBuilder.DropTable(
                name: "RecommendationFeedback");

            migrationBuilder.DropTable(
                name: "RecommendationVersions");
        }
    }
}
