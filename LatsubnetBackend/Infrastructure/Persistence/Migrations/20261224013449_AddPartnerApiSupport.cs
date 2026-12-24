using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LatsubnetBackend.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPartnerApiSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PartnerRefId",
                table: "orders",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            // Index komposit (UserId, PartnerRefId) dibuat LEBIH DULU agar prefix UserId-nya
            // dapat menopang foreign key FK_orders_users_UserId. Dengan begitu index tunggal
            // IX_orders_UserId aman dilepas. Jika drop index dilakukan tanpa pengganti, MySQL
            // menolak: "Cannot drop index 'IX_orders_UserId': needed in a foreign key constraint".
            migrationBuilder.CreateIndex(
                name: "IX_orders_UserId_PartnerRefId",
                table: "orders",
                columns: new[] { "UserId", "PartnerRefId" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_orders_UserId",
                table: "orders");

            migrationBuilder.CreateTable(
                name: "api_request_logs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    ApiKeyId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    PartnerName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Method = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Path = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    QueryString = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RefId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RequestBody = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    ResponseBody = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IpAddress = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    IsError = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_request_logs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_api_request_logs_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_api_request_logs_ApiKeyId",
                table: "api_request_logs",
                column: "ApiKeyId");

            migrationBuilder.CreateIndex(
                name: "IX_api_request_logs_CreatedAt",
                table: "api_request_logs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_api_request_logs_UserId",
                table: "api_request_logs",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "api_request_logs");

            // Kebalikan dari Up(): buat ulang index tunggal LEBIH DULU (supaya FK tetap
            // punya index penopang), baru lepas index komposit lalu kolomnya.
            migrationBuilder.CreateIndex(
                name: "IX_orders_UserId",
                table: "orders",
                column: "UserId");

            migrationBuilder.DropIndex(
                name: "IX_orders_UserId_PartnerRefId",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "PartnerRefId",
                table: "orders");
        }
    }
}
