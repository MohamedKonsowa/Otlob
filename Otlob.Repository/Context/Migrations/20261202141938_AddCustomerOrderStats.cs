using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otlob.Repository.Context.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerOrderStats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastOrderDate",
                table: "AspNetUsers",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OrdersCount",
                table: "AspNetUsers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalSpent",
                table: "AspNetUsers",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // One-time backfill from orders placed before this migration (Orders belongs to the app context
            // and may not exist yet on a brand-new database). Cancelled orders don't count.
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[Orders]') IS NOT NULL
                    EXEC(N'UPDATE u SET u.OrdersCount = s.OrdersCount, u.TotalSpent = s.TotalSpent, u.LastOrderDate = s.LastOrderDate
                           FROM AspNetUsers u
                           JOIN (SELECT UPPER(BuyerEmail) AS NormalizedEmail, COUNT(*) AS OrdersCount,
                                        SUM(Subtotal - Discount + ShippingPrice) AS TotalSpent, MAX(OrderDate) AS LastOrderDate
                                 FROM Orders WHERE Status <> ''Cancelled''
                                 GROUP BY UPPER(BuyerEmail)) s ON s.NormalizedEmail = u.NormalizedEmail');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastOrderDate",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "OrdersCount",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "TotalSpent",
                table: "AspNetUsers");
        }
    }
}
