using botology.Models;

namespace botology.Services;

internal sealed record WizardPlugin(string InternalName, string Name, string? RepositoryUrl = InstallerCatalog.DefaultPinnedRepository);

internal sealed record WizardSetup(string? Description, IReadOnlyList<WizardPlugin> Required, IReadOnlyList<WizardPlugin> Recommended);

internal static class PluginWizards
{
    private static readonly WizardPlugin Ads = new("ADS", "AI Duty Solver");
    private static readonly WizardPlugin Dps = new("DPS", "DPS");
    private static readonly WizardPlugin FrenRider = new("FrenRider", "FrenRider");
    private static readonly WizardPlugin Gmc = new("BMRVariantLoader", "God Mod Companion");
    private static readonly WizardPlugin XaDatabase = new("XADatabase", "XA Database");
    private static readonly WizardPlugin XaSlave = new("XASlave", "XA Slave");
    private static readonly WizardPlugin WigglyQuest = new("WigglyQuest", "WigglyQuest");
    private static readonly WizardPlugin QuestCompanion = new("QSTCompanion", "Questionable Companion");

    private const string RebornFeed = "https://raw.githubusercontent.com/FFXIV-CombatReborn/CombatRebornRepo/main/pluginmaster.json";
    private const string NightmareFeed = "https://raw.githubusercontent.com/NightmareXIV/MyDalamudPlugins/main/pluginmaster.json";
    private const string PunishFeed = "https://love.puni.sh/ment.json";
    private const string VeynFeed = "https://puni.sh/api/repository/veyn";
    private static readonly WizardPlugin AutoDuty = new("AutoDuty", "AutoDuty", "https://puni.sh/api/repository/erdelf");
    private static readonly WizardPlugin AutoRetainer = new("AutoRetainer", "AutoRetainer", PunishFeed);
    private static readonly WizardPlugin BossMod = new("BossMod", "BossMod", VeynFeed);
    private static readonly WizardPlugin BossModReborn = new("GmcBossMod", "God Mod Companion Backend",
        "https://raw.githubusercontent.com/McVaxius/BMRVariantLoader-Public/main/repo.json");
    private static readonly WizardPlugin GodMod = new("GodMod", "GodMod", null);
    private static readonly WizardPlugin Lifestream = new("Lifestream", "Lifestream", NightmareFeed);
    private static readonly WizardPlugin PandorasBox = new("PandorasBox", "Pandora's Box", PunishFeed);
    private static readonly WizardPlugin Questionable = new("Questionable", "Questionable", null);
    private static readonly WizardPlugin RotationSolver = new("RotationSolver", "Rotation Solver Reborn", RebornFeed);
    private static readonly WizardPlugin TextAdvance = new("TextAdvance", "TextAdvance", NightmareFeed);
    private static readonly WizardPlugin Vnavmesh = new("vnavmesh", "vnavmesh", VeynFeed);
    private static readonly WizardPlugin Wrath = new("WrathCombo", "Wrath Combo", PunishFeed);
    private static readonly WizardPlugin YesAlready = new("YesAlready", "YesAlready", PunishFeed);

    // Public Aethertek suite. Keep the list available while the installer is loading the feed.
    internal static IReadOnlyList<WizardPlugin> Plugins { get; } =
    [
        new("AethertekPluginManager", "Aethertek Plugin Manager"), Ads, new("AnimaHelper", "Anima Helper"),
        new("botology", "Botology"), new("BozjaSuite", "Bozja Suite"), new("ChocoboColourized", "Chocobo Colourized"),
        new("ChokeAbo", "Choke-abo"), new("dad", "DAD"), new("DDuck", "Deep Ducking"), new("dheacon", "Dheacon"),
        new("DhogGPT", "DhogGPT"), new("DhogNav", "DhogNav"), Dps, new("EurekaSuite", "Eureka Suite"),
        new("footballer", "Footballer"), FrenRider, Gmc, new("Coppelia", "HealBot"),
        new("HelloFellowHuman", "Hello Fellow Human"), new("Influx", "Influx"), new("Krangler", "Krangler"),
        new("LootGoblin", "Loot Goblin"), new("MandervilleHelper", "Manderville Helper"), new("MOGTOME", "MOGTOME"),
        new("mom", "MOM"), new("PhantomHelper", "Phantom Helper"), QuestCompanion,
        new("TTSL", "Thick Thighs Save Lives"), new("VERMAXION", "VerMAXion"), WigglyQuest, XaDatabase,
        new("XAHudNavigator", "XA HUD Navigator"), XaSlave, new("XAZod", "XA Zod"), new("ZodiacHelper", "Zodiac Helper"),
    ];

    internal static bool IsInstalled(InstallerCatalogSnapshot snapshot, WizardPlugin plugin)
        => snapshot.Entries.Any(entry => entry.IsInstalled
            && string.Equals(entry.Manifest.InternalName, plugin.InternalName, StringComparison.OrdinalIgnoreCase));

    internal static string? Repository(InstallerCatalogSnapshot snapshot, WizardPlugin plugin)
    {
        if (plugin.RepositoryUrl is not null)
            return plugin.RepositoryUrl;

        var urls = snapshot.Entries
            .Where(entry => !entry.Repository.IsOfficial
                && string.Equals(entry.Manifest.InternalName, plugin.InternalName, StringComparison.OrdinalIgnoreCase))
            .Select(entry => InstallerCatalog.NormalizeRepository(entry.Repository.Url))
            .Where(url => url is not null).Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return urls.Length == 1 ? urls[0] : null;
    }

    internal static WizardSetup SetupFor(WizardPlugin plugin, InstallerCatalogSnapshot snapshot)
    {
        var godMod = IsInstalled(snapshot, GodMod);
        var combat = godMod ? GodMod : BossModReborn;

        return plugin.InternalName switch
        {
            "MOGTOME" => Mogtome(snapshot, godMod),
            "ADS" => new("Duty automation", [Vnavmesh], [FrenRider, Gmc]),
            "DDuck" => new("Deep dungeon automation", [BossModReborn, Gmc], [Vnavmesh]),
            "FrenRider" => new("Combat automation", godMod ? [GodMod] : [BossModReborn, Gmc], [Vnavmesh, Lifestream]),
            "BMRVariantLoader" => new("Combat provider", [combat], []),
            "dad" => new("Duty automation", [FrenRider, Ads, Vnavmesh, XaDatabase, XaSlave,
                IsInstalled(snapshot, BossMod) && !IsInstalled(snapshot, combat) ? BossMod : combat], []),
            "mom" => new("PvP automation", [combat, Gmc, Vnavmesh], []),
            "LootGoblin" => new("Map travel", [Lifestream, Vnavmesh], [Ads, XaDatabase]),
            "Coppelia" => IsInstalled(snapshot, BossMod) && !IsInstalled(snapshot, BossModReborn)
                ? new("Combat automation", [FrenRider, Vnavmesh, BossMod], [Lifestream, QuestCompanion])
                : new("Combat automation", [FrenRider, Vnavmesh, BossModReborn, Gmc], [Lifestream, QuestCompanion]),
            "QSTCompanion" => new("Character rotation", [AutoRetainer, IsInstalled(snapshot, Questionable) ? Questionable : WigglyQuest], []),
            "VERMAXION" => new("AutoRetainer integration", [AutoRetainer], []),
            "WigglyQuest" => new(null, [Vnavmesh, Lifestream, TextAdvance, QuestCombat(snapshot)], [PandorasBox, QuestCompanion]),
            "XADatabase" => new(null, [], [XaSlave]),
            "XAHudNavigator" => new(null, [], [XaDatabase, XaSlave]),
            _ => new(null, [], []),
        };
    }

    private static WizardPlugin QuestCombat(InstallerCatalogSnapshot snapshot)
        => IsInstalled(snapshot, BossMod) ? BossMod
            : IsInstalled(snapshot, Wrath) ? Wrath
            : IsInstalled(snapshot, RotationSolver) ? RotationSolver : BossMod;

    private static WizardSetup Mogtome(InstallerCatalogSnapshot snapshot, bool godMod)
    {
        var autoDuty = !IsInstalled(snapshot, Ads) && IsInstalled(snapshot, AutoDuty);
        var duty = autoDuty ? AutoDuty : Ads;
        var description = (autoDuty, godMod) switch
        {
            (true, true) => "AutoDuty + GodMod setup",
            (true, false) => "AutoDuty + BossMod Reborn setup",
            (false, true) => "ADS + GodMod setup",
            _ => "ADS + BossMod Reborn setup",
        };
        return godMod
            ? new(description, [duty, GodMod, Vnavmesh, XaSlave, YesAlready], [Gmc, FrenRider, Dps])
            : new(description, [duty, BossModReborn, Gmc, Vnavmesh, XaSlave, YesAlready], [FrenRider, Dps]);
    }
}
