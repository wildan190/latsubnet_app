using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LatsubnetBackend.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductVariantLabel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VariantLabel",
                table: "products",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VariantLabel",
                table: "products");
        }
    }
}
