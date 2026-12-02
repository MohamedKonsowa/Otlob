using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otlob.Repository.Context.Migrations.AppDb
{
    /// <inheritdoc />
    public partial class AddEntityUpdateRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastOrderedAt",
                table: "Products",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SoldQuantity",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "BuyerUserId",
                table: "Orders",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EntitiesUpdateRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntityName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    EntityRowId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    EntityPropertiesUpdateRequestsTags = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SystemCreationDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    IsCompleted = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntitiesUpdateRequests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_BuyerUserId",
                table: "Orders",
                column: "BuyerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EntitiesUpdateRequests_EntityName",
                table: "EntitiesUpdateRequests",
                column: "EntityName");

            migrationBuilder.CreateIndex(
                name: "IX_EntitiesUpdateRequests_IsCompleted_SystemCreationDate",
                table: "EntitiesUpdateRequests",
                columns: new[] { "IsCompleted", "SystemCreationDate" })
                .Annotation("SqlServer:Include", new[] { "RetryCount" });

            // One-time backfill for data that existed before this migration. From now on, entity update
            // requests queued by orders keep these columns current.
            migrationBuilder.Sql("""
                UPDATE p SET p.SoldQuantity = s.Sold, p.LastOrderedAt = s.LastOrderedAt
                FROM Products p
                JOIN (SELECT i.Product_ProductId AS ProductId, SUM(i.Quantity) AS Sold, MAX(o.OrderDate) AS LastOrderedAt
                      FROM OrderItems i JOIN Orders o ON o.Id = i.OrderId
                      WHERE o.Status <> 'Cancelled'
                      GROUP BY i.Product_ProductId) s ON s.ProductId = p.Id;
                """);

            // AspNetUsers belongs to the Identity context and may not exist yet on a brand-new database.
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[AspNetUsers]') IS NOT NULL
                    EXEC(N'UPDATE o SET o.BuyerUserId = u.Id FROM Orders o JOIN AspNetUsers u ON u.NormalizedEmail = UPPER(o.BuyerEmail)');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EntitiesUpdateRequests");

            migrationBuilder.DropIndex(
                name: "IX_Orders_BuyerUserId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "LastOrderedAt",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "SoldQuantity",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "BuyerUserId",
                table: "Orders");
        }
    }
}
