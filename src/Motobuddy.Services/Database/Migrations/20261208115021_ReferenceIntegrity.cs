using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class ReferenceIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_TicketReplies_AuthorId",
                table: "TicketReplies",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_DifficultyId",
                table: "SavedSearches",
                column: "DifficultyId");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_StyleId",
                table: "SavedSearches",
                column: "StyleId");

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearches_SurfaceId",
                table: "SavedSearches",
                column: "SurfaceId");

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationVersions_RequestedBy",
                table: "RecommendationVersions",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FeatureNotices_PeerId",
                table: "FeatureNotices",
                column: "PeerId");

            migrationBuilder.CreateIndex(
                name: "IX_ContentReports_MergedIntoId",
                table: "ContentReports",
                column: "MergedIntoId");

            migrationBuilder.CreateIndex(
                name: "IX_Audit_AdministratorId",
                table: "Audit",
                column: "AdministratorId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountNotices_TicketId",
                table: "AccountNotices",
                column: "TicketId");

            migrationBuilder.AddForeignKey(
                name: "FK_AccountNotices_Riders_RiderId",
                table: "AccountNotices",
                column: "RiderId",
                principalTable: "Riders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AccountNotices_Tickets_TicketId",
                table: "AccountNotices",
                column: "TicketId",
                principalTable: "Tickets",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Audit_Riders_AdministratorId",
                table: "Audit",
                column: "AdministratorId",
                principalTable: "Riders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ContentReports_ContentReports_MergedIntoId",
                table: "ContentReports",
                column: "MergedIntoId",
                principalTable: "ContentReports",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FeatureNotices_Riders_PeerId",
                table: "FeatureNotices",
                column: "PeerId",
                principalTable: "Riders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RecommendationVersions_Riders_RequestedBy",
                table: "RecommendationVersions",
                column: "RequestedBy",
                principalTable: "Riders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SavedSearches_Categories_DifficultyId",
                table: "SavedSearches",
                column: "DifficultyId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SavedSearches_Categories_StyleId",
                table: "SavedSearches",
                column: "StyleId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SavedSearches_Categories_SurfaceId",
                table: "SavedSearches",
                column: "SurfaceId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TicketReplies_Riders_AuthorId",
                table: "TicketReplies",
                column: "AuthorId",
                principalTable: "Riders",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AccountNotices_Riders_RiderId",
                table: "AccountNotices");

            migrationBuilder.DropForeignKey(
                name: "FK_AccountNotices_Tickets_TicketId",
                table: "AccountNotices");

            migrationBuilder.DropForeignKey(
                name: "FK_Audit_Riders_AdministratorId",
                table: "Audit");

            migrationBuilder.DropForeignKey(
                name: "FK_ContentReports_ContentReports_MergedIntoId",
                table: "ContentReports");

            migrationBuilder.DropForeignKey(
                name: "FK_FeatureNotices_Riders_PeerId",
                table: "FeatureNotices");

            migrationBuilder.DropForeignKey(
                name: "FK_RecommendationVersions_Riders_RequestedBy",
                table: "RecommendationVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_SavedSearches_Categories_DifficultyId",
                table: "SavedSearches");

            migrationBuilder.DropForeignKey(
                name: "FK_SavedSearches_Categories_StyleId",
                table: "SavedSearches");

            migrationBuilder.DropForeignKey(
                name: "FK_SavedSearches_Categories_SurfaceId",
                table: "SavedSearches");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketReplies_Riders_AuthorId",
                table: "TicketReplies");

            migrationBuilder.DropIndex(
                name: "IX_TicketReplies_AuthorId",
                table: "TicketReplies");

            migrationBuilder.DropIndex(
                name: "IX_SavedSearches_DifficultyId",
                table: "SavedSearches");

            migrationBuilder.DropIndex(
                name: "IX_SavedSearches_StyleId",
                table: "SavedSearches");

            migrationBuilder.DropIndex(
                name: "IX_SavedSearches_SurfaceId",
                table: "SavedSearches");

            migrationBuilder.DropIndex(
                name: "IX_RecommendationVersions_RequestedBy",
                table: "RecommendationVersions");

            migrationBuilder.DropIndex(
                name: "IX_FeatureNotices_PeerId",
                table: "FeatureNotices");

            migrationBuilder.DropIndex(
                name: "IX_ContentReports_MergedIntoId",
                table: "ContentReports");

            migrationBuilder.DropIndex(
                name: "IX_Audit_AdministratorId",
                table: "Audit");

            migrationBuilder.DropIndex(
                name: "IX_AccountNotices_TicketId",
                table: "AccountNotices");
        }
    }
}
