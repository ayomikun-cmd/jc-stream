using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class AddPastorAndMinistries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MinistryGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: false),
                    MeetingInfo = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    MoreInfoUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MinistryGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PastorProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Biography = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    PhotoUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PastorProfiles", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "MinistryGroups",
                columns: new[] { "Id", "Description", "DisplayOrder", "IsPublished", "MeetingInfo", "MoreInfoUrl", "Name" },
                values: new object[] { 1, "Children’s Church is available during services. Speak with a welcome team member when you arrive and they will point you in the right direction.", 0, true, "During church services", null, "Children’s Church" });

            migrationBuilder.InsertData(
                table: "PastorProfiles",
                columns: new[] { "Id", "Biography", "Name", "PhotoUrl", "Role" },
                values: new object[] { 1, "An author, pastor, mentor and teacher of the Word, Dr. Oloyede is a visionary leader and a soldier of Christ, serving the church through the gospel of Jesus Christ.", "Dr. Morakinyo Oloyede", "/images/pastor-morakinyo-oloyede.jpg", "Pastor-in-Charge of Zone, RCCG Jesus Covenant" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MinistryGroups");

            migrationBuilder.DropTable(
                name: "PastorProfiles");
        }
    }
}
