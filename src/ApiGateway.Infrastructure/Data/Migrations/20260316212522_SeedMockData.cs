using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ApiGateway.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeedMockData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Customers",
                columns: new[] { "Id", "CreatedAt", "Email", "IsActive", "Name", "TierId" },
                values: new object[] { new Guid("4b5c719e-4b68-450a-9d33-4ab6de061f00"), new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "admin@acme.example.com", true, "Acme Corp (Mock)", new Guid("00000000-0000-0000-0000-000000000002") });

            migrationBuilder.UpdateData(
                table: "Tiers",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000002"),
                column: "UpdatedAt",
                value: new DateTime(2026, 3, 16, 21, 25, 21, 948, DateTimeKind.Utc).AddTicks(5290));

            migrationBuilder.InsertData(
                table: "ApiUsers",
                columns: new[] { "Id", "ApiKeyHash", "ApiKeyPrefix", "CreatedAt", "CustomerId", "Email", "IsActive", "Name" },
                values: new object[] { new Guid("cb7b7496-cfbf-41f2-aba4-6be44d0ab02a"), "7ba88f380e2bd2b3a94f74a0f3cdb2b502fdf251f829ad44cd009de9f632ed96", "sk_test_", new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("4b5c719e-4b68-450a-9d33-4ab6de061f00"), "developer@acme.example.com", true, "Acme Primary Key" });

            migrationBuilder.InsertData(
                table: "MonthlyUsageSummaries",
                columns: new[] { "Id", "BilledAmountUsd", "ComputedAt", "CustomerId", "EndpointBreakdownJson", "Month", "TotalRequests", "Year" },
                values: new object[] { new Guid("33333333-3333-3333-3333-333333333333"), 50.00m, new DateTime(2024, 3, 1, 2, 0, 0, 0, DateTimeKind.Utc), new Guid("4b5c719e-4b68-450a-9d33-4ab6de061f00"), "{\"\\/api\\/proxy\\/weather\": 1, \"\\/api\\/proxy\\/news\": 1}", 2, 2L, 2024 });

            migrationBuilder.InsertData(
                table: "ApiUsageLogs",
                columns: new[] { "Id", "ApiUserId", "CustomerId", "Endpoint", "HttpMethod", "IpAddress", "ResponseTimeMs", "StatusCode", "Timestamp" },
                values: new object[,]
                {
                    { new Guid("11111111-1111-1111-1111-111111111111"), new Guid("cb7b7496-cfbf-41f2-aba4-6be44d0ab02a"), new Guid("4b5c719e-4b68-450a-9d33-4ab6de061f00"), "/api/proxy/weather", "GET", "127.0.0.1", 45L, 200, new DateTime(2024, 2, 1, 12, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("22222222-2222-2222-2222-222222222222"), new Guid("cb7b7496-cfbf-41f2-aba4-6be44d0ab02a"), new Guid("4b5c719e-4b68-450a-9d33-4ab6de061f00"), "/api/proxy/news", "GET", "127.0.0.2", 120L, 200, new DateTime(2024, 2, 2, 15, 30, 0, 0, DateTimeKind.Utc) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ApiUsageLogs",
                keyColumn: "Id",
                keyValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.DeleteData(
                table: "ApiUsageLogs",
                keyColumn: "Id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222222"));

            migrationBuilder.DeleteData(
                table: "MonthlyUsageSummaries",
                keyColumn: "Id",
                keyValue: new Guid("33333333-3333-3333-3333-333333333333"));

            migrationBuilder.DeleteData(
                table: "ApiUsers",
                keyColumn: "Id",
                keyValue: new Guid("cb7b7496-cfbf-41f2-aba4-6be44d0ab02a"));

            migrationBuilder.DeleteData(
                table: "Customers",
                keyColumn: "Id",
                keyValue: new Guid("4b5c719e-4b68-450a-9d33-4ab6de061f00"));

            migrationBuilder.UpdateData(
                table: "Tiers",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000002"),
                column: "UpdatedAt",
                value: new DateTime(2024, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc));
        }
    }
}
