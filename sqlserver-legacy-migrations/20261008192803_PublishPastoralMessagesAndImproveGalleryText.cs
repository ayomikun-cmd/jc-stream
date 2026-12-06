using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CovenantMedia.Migrations
{
    /// <inheritdoc />
    public partial class PublishPastoralMessagesAndImproveGalleryText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Publish the WhatsApp messages the church supplied. Update imported drafts
            // in place, or add a starter entry when it has not been imported before.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [PastoralMessages] WHERE [Title] = N'Guided by His instruction')
                    UPDATE [PastoralMessages]
                    SET [ScriptureReference] = N'Psalm 32:8 (KJV)',
                        [ScriptureText] = N'I will instruct thee and teach thee in the way which thou shalt go: I will guide thee with mine eye.',
                        [Message] = N'May you be attentive to divine instructions.

                May your heart be receptive to His teachings.

                May your eyes never miss His divine guidance. As you intentionally walk in His mentorship, you will neither be alone nor stranded in the remaining journey of 2026 and beyond, in the precious Name of Jesus.

                Amen.

                Good morning, and a happy Thanksgiving Sunday to you.', [IsPublished] = 1
                    WHERE [Title] = N'Guided by His instruction';
                ELSE
                    INSERT INTO [PastoralMessages] ([Id],[Title],[ScriptureReference],[ScriptureText],[Message],[PostedAtUtc],[IsPublished])
                    VALUES (N'7fdab736f4884f92a1dc58493ab52001',N'Guided by His instruction',N'Psalm 32:8 (KJV)',N'I will instruct thee and teach thee in the way which thou shalt go: I will guide thee with mine eye.',N'May you be attentive to divine instructions.

                May your heart be receptive to His teachings.

                May your eyes never miss His divine guidance. As you intentionally walk in His mentorship, you will neither be alone nor stranded in the remaining journey of 2026 and beyond, in the precious Name of Jesus.

                Amen.

                Good morning, and a happy Thanksgiving Sunday to you.',NULL,1);

                IF EXISTS (SELECT 1 FROM [PastoralMessages] WHERE [Title] = N'Freedom from every snare')
                    UPDATE [PastoralMessages]
                    SET [ScriptureReference] = N'Psalm 124:7 (KJV)',
                        [ScriptureText] = N'Our soul is escaped as a bird out of the snare of the fowlers: the snare is broken, and we are escaped.',
                        [Message] = N'As you tarry in His presence daily, I sincerely pray for you and all your loved ones:

                You will not be a victim of circumstances. You will escape every trap of the enemies. Your freedom shall be total and you will never be entangled again, in the precious Name of Jesus.

                Amen.

                Good morning, and stay blessed.',
                        [PostedAtUtc] = COALESCE([PostedAtUtc], '2026-10-07T23:00:00'), [IsPublished] = 1
                    WHERE [Title] = N'Freedom from every snare';
                ELSE
                    INSERT INTO [PastoralMessages] ([Id],[Title],[ScriptureReference],[ScriptureText],[Message],[PostedAtUtc],[IsPublished])
                    VALUES (N'7fdab736f4884f92a1dc58493ab52002',N'Freedom from every snare',N'Psalm 124:7 (KJV)',N'Our soul is escaped as a bird out of the snare of the fowlers: the snare is broken, and we are escaped.',N'As you tarry in His presence daily, I sincerely pray for you and all your loved ones:

                You will not be a victim of circumstances. You will escape every trap of the enemies. Your freedom shall be total and you will never be entangled again, in the precious Name of Jesus.

                Amen.

                Good morning, and stay blessed.','2026-10-07T23:00:00',1);

                IF EXISTS (SELECT 1 FROM [PastoralMessages] WHERE [Title] = N'Healing and restoration')
                    UPDATE [PastoralMessages]
                    SET [ScriptureReference] = N'2 Kings 2:21-22 (KJV)',
                        [ScriptureText] = N'And he went forth unto the spring of the waters, and cast the salt in there, and said, Thus saith the Lord, I have healed these waters; there shall not be from thence any more death or barren land. So the waters were healed unto this day, according to the saying of Elisha which he spake.',
                        [Message] = N'The blood of Jesus will locate and speak deliverance to your foundation, break every curse, and speak sweetness and dominion to all facets of your life, in the precious Name of Jesus.

                Amen.

                Good morning, and stay blessed.',
                        [PostedAtUtc] = COALESCE([PostedAtUtc], '2026-10-07T23:00:00'), [IsPublished] = 1
                    WHERE [Title] = N'Healing and restoration';
                ELSE
                    INSERT INTO [PastoralMessages] ([Id],[Title],[ScriptureReference],[ScriptureText],[Message],[PostedAtUtc],[IsPublished])
                    VALUES (N'7fdab736f4884f92a1dc58493ab52003',N'Healing and restoration',N'2 Kings 2:21-22 (KJV)',N'And he went forth unto the spring of the waters, and cast the salt in there, and said, Thus saith the Lord, I have healed these waters; there shall not be from thence any more death or barren land. So the waters were healed unto this day, according to the saying of Elisha which he spake.',N'The blood of Jesus will locate and speak deliverance to your foundation, break every curse, and speak sweetness and dominion to all facets of your life, in the precious Name of Jesus.

                Amen.

                Good morning, and stay blessed.','2026-10-07T23:00:00',1);

                -- Update only starter text so later changes made by the media team survive.
                UPDATE [GalleryPhotos] SET [Caption]=N'The church congregation gathers for worship at Jesus Covenant.', [AltText]=N'Congregation standing together in worship inside the church.' WHERE [File]=N'worship.jpg' AND [Caption] IN (N'The congregation gathers for worship at Jesus Covenant',N'Worship and fellowship at Jesus Covenant');
                UPDATE [GalleryPhotos] SET [Caption]=N'A wide view of the congregation seated together during a church service.', [AltText]=N'Rows of church members gathered for a service in the sanctuary.' WHERE [File]=N'congregation-wide.png' AND [Caption] IN (N'Church members seated together during a service',N'Worship and fellowship at Jesus Covenant');
                UPDATE [GalleryPhotos] SET [Caption]=N'Church members smile and celebrate together during worship.', [AltText]=N'Members of the congregation smiling during a joyful moment of worship.' WHERE [File]=N'congregation-joy.png' AND [Caption] IN (N'Members celebrate together during worship',N'Worship and fellowship at Jesus Covenant');
                UPDATE [GalleryPhotos] SET [Caption]=N'Members worship and pray together near the church altar.', [AltText]=N'People gathered in prayer and worship at the altar.' WHERE [File]=N'church-altar.png' AND [Caption] IN (N'A moment of prayer and worship at the altar',N'Worship and fellowship at Jesus Covenant');
                UPDATE [GalleryPhotos] SET [Caption]=N'The church family gathers to give thanks during a thanksgiving service.', [AltText]=N'Church members celebrating and giving thanks together.' WHERE [File]=N'church-thanksgiving.png' AND [Caption] IN (N'The church family celebrates a thanksgiving service',N'Worship and fellowship at Jesus Covenant');
                UPDATE [GalleryPhotos] SET [Caption]=N'Members spend time together in fellowship after worship.', [AltText]=N'Church members talking together during fellowship.' WHERE [File]=N'congregation-fellowship.png' AND [Caption] IN (N'Members sharing fellowship after worship',N'Worship and fellowship at Jesus Covenant');
                """);
        }
            // Keep the content on rollback so an accidental code rollback does not
            // silently remove church messages or accessibility descriptions.
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
