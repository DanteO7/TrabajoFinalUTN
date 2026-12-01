using backend_proyecto.Config;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend_proyecto.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261201113000_EnableUnaccentExtension")]
    public partial class EnableUnaccentExtension : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep the extension installed; other database objects may rely on it.
        }
    }
}
