using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddGivingAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GivingAccounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AccountName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    PaymentUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GivingAccounts", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "GivingAccounts",
                columns: new[] { "Id", "AccountName", "AccountNumber", "BankName", "DisplayOrder", "IsActive", "PaymentUrl" },
                values: new object[] { 1, "R. C .C. G JESUS COVENANT", "0029414689", "Guaranty Trust Bank", 0, true, null });

            migrationBuilder.CreateIndex(
                name: "IX_GivingAccounts_IsActive_DisplayOrder",
                table: "GivingAccounts",
                columns: new[] { "IsActive", "DisplayOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GivingAccounts");
        }
    }
}
