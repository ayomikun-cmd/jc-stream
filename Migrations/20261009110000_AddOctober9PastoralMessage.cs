using CovenantMedia.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations;

[DbContext(typeof(MediaDbContext))]
[Migration("20261009110000_AddOctober9PastoralMessage")]
public sealed class AddOctober9PastoralMessage : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Add the pastor's 9 October message once without replacing admin-edited content.
        migrationBuilder.Sql("""
            IF NOT EXISTS (
                SELECT 1 FROM [PastoralMessages]
                WHERE [Title] = N'The Lord Was With Him'
                  AND [PostedAtUtc] = '2026-10-08T23:00:00'
            )
            BEGIN
                INSERT INTO [PastoralMessages]
                    ([Id], [Title], [ScriptureReference], [ScriptureText], [Message], [PostedAtUtc], [IsPublished])
                VALUES
                    (N'9fdab736f4884f92a1dc58493ab52009',
                     N'The Lord Was With Him',
                     N'1 Samuel 18:14 (NIV)',
                     N'David continued to succeed in everything he did, for the Lord was with him.',
                     N'Going forward, the presence of the Lord will continually be upon you, and whatever you lay your hands on shall prosper.

                Your progress shall be unstoppable.

                Your being in charge shall be unquestionable, and you will go from prosperity to flourishing in the precious Name of Jesus.

                Amen.

                Good morning, and stay blessed.',
                     '2026-10-08T23:00:00',
                     1);
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve published church content if the code is rolled back.
    }
}
