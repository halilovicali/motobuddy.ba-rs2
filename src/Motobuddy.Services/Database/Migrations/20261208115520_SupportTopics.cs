using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Motobuddy.Services.Database.Migrations
{
    /// <inheritdoc />
    public partial class SupportTopics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                migrationBuilder.Sql("""
                    ALTER TABLE Tickets ADD COLUMN CategoryId INTEGER REFERENCES Categories(Id) ON DELETE RESTRICT;
                    INSERT INTO Categories (Kind, Name, NormalizedName, IsActive)
                    SELECT 5, MIN(TopicName), UPPER(TopicName), 1
                    FROM (SELECT COALESCE(NULLIF(TRIM(Category), ''), 'General') AS TopicName FROM Tickets)
                    GROUP BY UPPER(TopicName);

                    UPDATE Tickets SET CategoryId = (
                        SELECT Id FROM Categories
                        WHERE Kind = 5 AND NormalizedName = UPPER(COALESCE(NULLIF(TRIM(Tickets.Category), ''), 'General'))
                    );
                    ALTER TABLE Tickets DROP COLUMN Category;
                    CREATE INDEX IX_Tickets_CategoryId ON Tickets (CategoryId);
                    CREATE TRIGGER TR_Tickets_RequireCategory_Insert BEFORE INSERT ON Tickets
                    WHEN NEW.CategoryId IS NULL
                    BEGIN SELECT RAISE(ABORT, 'A ticket requires a support topic.'); END;
                    CREATE TRIGGER TR_Tickets_RequireCategory_Update BEFORE UPDATE OF CategoryId ON Tickets
                    WHEN NEW.CategoryId IS NULL
                    BEGIN SELECT RAISE(ABORT, 'A ticket requires a support topic.'); END;
                    """);
                return;
            }

            migrationBuilder.AddColumn<int>(
                name: "CategoryId", table: "Tickets", type: "int", nullable: true);
            migrationBuilder.Sql("""
                INSERT INTO Categories (Kind, Name, NormalizedName, IsActive)
                SELECT 5, MIN(TopicName), UPPER(TopicName), 1
                FROM (
                    SELECT CONVERT(nvarchar(80), COALESCE(NULLIF(TRIM(Category), ''), 'General')) AS TopicName FROM Tickets
                ) AS topics
                GROUP BY UPPER(TopicName);

                UPDATE ticket SET CategoryId = category.Id
                FROM Tickets AS ticket
                JOIN Categories AS category
                    ON category.Kind = 5 AND category.NormalizedName = UPPER(CONVERT(nvarchar(80), COALESCE(NULLIF(TRIM(ticket.Category), ''), 'General')));
                """);
            migrationBuilder.AlterColumn<int>(
                name: "CategoryId", table: "Tickets", type: "int", nullable: false,
                oldClrType: typeof(int), oldType: "int", oldNullable: true);
            migrationBuilder.DropColumn(name: "Category", table: "Tickets");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_CategoryId",
                table: "Tickets",
                column: "CategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Categories_CategoryId",
                table: "Tickets",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Categories_CategoryId",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_CategoryId",
                table: "Tickets");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Tickets",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
            migrationBuilder.Sql("""
                UPDATE ticket SET Category = category.Name
                FROM Tickets AS ticket JOIN Categories AS category ON ticket.CategoryId = category.Id;
                """);
            migrationBuilder.DropColumn(name: "CategoryId", table: "Tickets");
            migrationBuilder.Sql("DELETE FROM Categories WHERE Kind = 5;");
        }
    }
}
