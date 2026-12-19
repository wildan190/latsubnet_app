using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LatsubnetBackend.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConvertVariantLabelToIsGlobal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsGlobal",
                table: "products",
                type: "tinyint(1)",
                nullable: true);

            // Pindahkan data lama: label "Global" -> true, "Lokal"/"Local" -> false,
            // nilai lain/kosong dibiarkan NULL. "products" tidak di-wipe.
            migrationBuilder.Sql(
                "UPDATE products SET IsGlobal = 1 WHERE UPPER(VariantLabel) LIKE '%GLOBAL%';");
            migrationBuilder.Sql(
                "UPDATE products SET IsGlobal = 0 WHERE UPPER(VariantLabel) LIKE '%LOKAL%' OR UPPER(VariantLabel) LIKE '%LOCAL%';");

            migrationBuilder.DropColumn(
                name: "VariantLabel",
                table: "products");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VariantLabel",
                table: "products",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.Sql(
                "UPDATE products SET VariantLabel = CASE WHEN IsGlobal = 1 THEN 'Global' WHEN IsGlobal = 0 THEN 'Lokal' ELSE NULL END;");

            migrationBuilder.DropColumn(
                name: "IsGlobal",
                table: "products");
        }
    }
}
