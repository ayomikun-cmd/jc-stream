using CovenantMedia.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <summary>
    /// The Postgres provider sends no value for the rowversion-style token, and some inserts arrive with an
    /// explicit NULL. Allowing NULL keeps the existing concurrency behaviour on reads while never blocking an
    /// insert.
    /// </summary>
    [DbContext(typeof(MediaDbContext))]
    [Migration("20261206111500_PostgresServiceRowVersionNullable")]
    public partial class PostgresServiceRowVersionNullable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "Services" ALTER COLUMN "RowVersion" DROP NOT NULL;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "Services" SET "RowVersion" = '\x00'::bytea WHERE "RowVersion" IS NULL;""");
            migrationBuilder.Sql("""ALTER TABLE "Services" ALTER COLUMN "RowVersion" SET NOT NULL;""");
        }
    }
}
