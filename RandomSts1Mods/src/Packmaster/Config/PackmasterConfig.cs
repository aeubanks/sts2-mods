using System.Reflection;
using BaseLib.Config;
using Packmaster.Packs;

namespace Packmaster.Config;

public class PackmasterConfig : SimpleModConfig
{
    [ConfigHoverTip]
    public static bool AllPacksMode { get; set; } = false;

    [ConfigHoverTip]
    [ConfigSlider(3.0, 10.0, 1.0)]
    [ConfigVisibleIf(nameof(AllPacksMode), Invert = true)]
    public static int PacksPerRun { get; set; } = 7;

    [ConfigSection("PackFilter", CollapsedByDefault = true)]
    [ConfigHoverTip]
    [ConfigButton("EnableAllButton")]
    public static void EnableAllPacks(ModConfig config)
    {
        SetAllPacksEnabled(true);
        config.Changed();
        config.Save();
    }

    [ConfigHoverTip]
    [ConfigButton("DisableAllButton")]
    public static void DisableAllPacks(ModConfig config)
    {
        SetAllPacksEnabled(false);
        config.Changed();
        config.Save();
    }

    [ConfigHoverTip]
    public static bool PackAggression { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackAlignment { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackAllForOne { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackAnomaly { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackArcana { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackBardInspire { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackBasics { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackBatter { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackBellord { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackBitingCold { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackBlacksmiths { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackWomanInBlue { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackBoardGame { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackBulwark { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackClaw { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackColorless { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackCreativity { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackDefect { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackDistortion { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackDragonwrath { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackEnergyAndEcho { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackEvenOdd { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackFarmer { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackContentCreator { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackDimensionGate { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackGoWithTheFlow { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackGoddessOfExplosions { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackHermit { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackHighEnergy { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackIronclad { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackGems { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackLegacy { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackMadScience { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackMarisa { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackMonsterHunter { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackOddities { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackOrb { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackPinnacle { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackPixie { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackPrismatic { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackPsychic { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackQuiet { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackReplicators { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackRimworld { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackRingOfPain { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackRip { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackShaman { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackSilent { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackStatus { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackStrikes { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackSummons { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackThievery { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackPoison { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackTransmutation { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackUtility { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackWarden { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackWarlock { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackWeapons { get; set; } = true;

    [ConfigHoverTip]
    public static bool PackWatcher { get; set; } = true;

    private static readonly Dictionary<string, PropertyInfo> PackToggleProperties =
        typeof(PackmasterConfig)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(bool) && p.Name.StartsWith("Pack", StringComparison.Ordinal) && p.Name != nameof(PacksPerRun))
            .ToDictionary(p => p.Name["Pack".Length..], p => p, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyDictionary<string, PropertyInfo> GetPackToggleProperties() => PackToggleProperties;

    public static bool IsPackEnabled(string packId)
    {
        if (string.Equals(packId, PackDefinitions.CoreSetId, StringComparison.OrdinalIgnoreCase))
            return true;

        return !PackToggleProperties.TryGetValue(packId, out var prop)
            || (bool)(prop.GetValue(null) ?? true);
    }

    public static void SetPackEnabled(string packId, bool enabled)
    {
        if (PackToggleProperties.TryGetValue(packId, out var prop))
        {
            prop.SetValue(null, enabled);
        }
    }

    public static void SetAllPacksEnabled(bool enabled)
    {
        foreach (var prop in PackToggleProperties.Values)
        {
            prop.SetValue(null, enabled);
        }
    }

    public static bool AreAllPacksEnabled() =>
        PackToggleProperties.Values.All(p => (bool)(p.GetValue(null) ?? true));

    public static IReadOnlyList<PackDefinition> GetEnabledPacks() =>
        PackRegistry.AllPacks
            .Where(p => p.AlwaysInclude || IsPackEnabled(p.Id))
            .ToList();
}
