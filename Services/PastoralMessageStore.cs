using System.Text.Json;
using CovenantMedia.Models;

namespace CovenantMedia.Services;

public class PastoralMessageStore(IWebHostEnvironment environment, IConfiguration configuration)
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private string DirectoryPath => configuration["PastoralMessages:StoragePath"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "PastoralMessages");
    private string Catalog => Path.Combine(DirectoryPath, "messages.json");

    private List<PastoralMessage> Read()
    {
        if (File.Exists(Catalog)) return JsonSerializer.Deserialize<List<PastoralMessage>>(File.ReadAllText(Catalog)) ?? [];
        return [
            new PastoralMessage { Id = "7fdab736f4884f92a1dc58493ab52001", Title = "Guided by His instruction", ScriptureReference = "Psalm 32:8 (KJV)", ScriptureText = "I will instruct thee and teach thee in the way which thou shalt go: I will guide thee with mine eye.", Message = "May you be attentive to divine instructions.\n\nMay your heart be receptive to His teachings.\n\nMay your eyes never miss His divine guidance. As you intentionally walk in His mentorship, you will neither be alone nor stranded in the remaining journey of 2026 and beyond, in the precious Name of Jesus.\n\nAmen.\n\nGood morning, and a happy Thanksgiving Sunday to you.", IsPublished = true },
            new PastoralMessage { Id = "7fdab736f4884f92a1dc58493ab52002", Title = "Freedom from every snare", ScriptureReference = "Psalm 124:7 (KJV)", ScriptureText = "Our soul is escaped as a bird out of the snare of the fowlers: the snare is broken, and we are escaped.", Message = "As you tarry in His presence daily, I sincerely pray for you and all your loved ones:\n\nYou will not be a victim of circumstances. You will escape every trap of the enemies. Your freedom shall be total and you will never be entangled again, in the precious Name of Jesus.\n\nAmen.\n\nGood morning, and stay blessed.", PostedOn = new DateOnly(2026, 10, 8), IsPublished = true },
            new PastoralMessage { Id = "7fdab736f4884f92a1dc58493ab52003", Title = "Healing and restoration", ScriptureReference = "2 Kings 2:21-22 (KJV)", ScriptureText = "And he went forth unto the spring of the waters, and cast the salt in there, and said, Thus saith the Lord, I have healed these waters; there shall not be from thence any more death or barren land. So the waters were healed unto this day, according to the saying of Elisha which he spake.", Message = "The blood of Jesus will locate and speak deliverance to your foundation, break every curse, and speak sweetness and dominion to all facets of your life, in the precious Name of Jesus.\n\nAmen.\n\nGood morning, and stay blessed.", PostedOn = new DateOnly(2026, 10, 8), IsPublished = true }
        ];
    }

    public async Task<List<PastoralMessage>> All()
    {
        await gate.WaitAsync();
        try { return Read(); }
        finally { gate.Release(); }
    }

    public async Task Save(PastoralMessage message)
    {
        await gate.WaitAsync();
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var messages = Read();
            if (string.IsNullOrWhiteSpace(message.Id)) message.Id = Guid.NewGuid().ToString("N");
            var index = messages.FindIndex(x => x.Id == message.Id);
            if (index < 0) messages.Add(message); else messages[index] = message;
            var temp = Catalog + ".tmp";
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(messages));
            File.Move(temp, Catalog, true);
        }
        finally { gate.Release(); }
    }

    public async Task Delete(string id)
    {
        await gate.WaitAsync();
        try
        {
            var messages = Read();
            if (messages.RemoveAll(x => x.Id == id) > 0)
            {
                Directory.CreateDirectory(DirectoryPath);
                var temp = Catalog + ".tmp";
                await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(messages));
                File.Move(temp, Catalog, true);
            }
        }
        finally { gate.Release(); }
    }
}
