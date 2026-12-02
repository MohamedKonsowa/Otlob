using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otlob.Repository.Context.Migrations.AppDb
{
    /// <inheritdoc />
    public partial class UseEntityUpdateRequestsPackage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EntitiesUpdateRequests_IsCompleted_SystemCreationDate",
                table: "EntitiesUpdateRequests");

            migrationBuilder.AlterColumn<DateTime>(
                name: "SystemCreationDate",
                table: "EntitiesUpdateRequests",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldDefaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.CreateIndex(
                name: "IX_EntitiesUpdateRequests_IsCompleted_SystemCreationDate",
                table: "EntitiesUpdateRequests",
                columns: new[] { "IsCompleted", "SystemCreationDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EntitiesUpdateRequests_IsCompleted_SystemCreationDate",
                table: "EntitiesUpdateRequests");

            migrationBuilder.AlterColumn<DateTime>(
                name: "SystemCreationDate",
                table: "EntitiesUpdateRequests",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.CreateIndex(
                name: "IX_EntitiesUpdateRequests_IsCompleted_SystemCreationDate",
                table: "EntitiesUpdateRequests",
                columns: new[] { "IsCompleted", "SystemCreationDate" })
                .Annotation("SqlServer:Include", new[] { "RetryCount" });
        }
    }
}
