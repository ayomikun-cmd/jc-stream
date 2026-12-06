using CovenantMedia.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <summary>
    /// RowVersion was a SQL Server rowversion column, which the database generated. Postgres has no such type,
    /// and Npgsql leaves the column out of an INSERT, so every new service failed with "null value in column
    /// RowVersion violates not-null constraint". A default keeps the concurrency token populated on insert.
    /// </summary>
    [DbContext(typeof(MediaDbContext))]
    [Migration("20261206110000_PostgresServiceRowVersionDefault")]
    public partial class PostgresServiceRowVersionDefault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "Services" ALTER COLUMN "RowVersion" SET DEFAULT '\x00'::bytea;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "Services" ALTER COLUMN "RowVersion" DROP DEFAULT;""");
        }
    }
}
