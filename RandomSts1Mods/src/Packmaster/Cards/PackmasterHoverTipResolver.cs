using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Downfall.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Orbs;
using Packmaster.Cards.Claw;
using Packmaster.Cards.Creativity;
using Packmaster.Cards.Farmer;
using Packmaster.Cards.HighEnergy;
using Packmaster.Cards.Legacy;
using Packmaster.Cards.MonsterHunter;
using Packmaster.Cards.Quiet;
using Packmaster.Cards.Rimworld;
using Packmaster.Cards.Rip;
using Packmaster.Cards.Summons;
using Packmaster.Cards.Warlock;
using Packmaster.Core;
using Packmaster.Orbs;
using Packmaster.Powers;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Cards;

/// <summary>
/// Automatically attaches missing Orb, Power, Keyword, and Token Card hover tips to Packmaster
/// cards based on terms referenced in their localized descriptions. Cached once per card Type.
/// </summary>
public static class PackmasterHoverTipResolver
{
    private static readonly Regex GoldTagRegex = new(@"\[gold\]([^\[]+?)\[/gold\]", RegexOptions.Compiled);
    private static readonly Regex TemplateBlockRegex = new(@"\{[^{}]*\}", RegexOptions.Compiled);
    private static readonly ConcurrentDictionary<Type, IHoverTip[]> Cache = new();

    private static Func<PackmasterCard, IHoverTip[]> Orb<T>() where T : OrbModel =>
        _ => [HoverTipFactory.FromOrb<T>()];

    private static Func<PackmasterCard, IHoverTip[]> Pow<T>() where T : PowerModel =>
        _ => [HoverTipFactory.FromPower<T>()];

    private static Func<PackmasterCard, IHoverTip[]> StaticTip(StaticHoverTip tip) =>
        _ => [HoverTipFactory.Static(tip)];

    private static Func<PackmasterCard, IHoverTip[]> CardKw(CardKeyword kw) =>
        _ => [HoverTipFactory.FromKeyword(kw)];

    private static Func<PackmasterCard, IHoverTip[]> Kw(string keyPrefix) =>
        _ => [new HoverTip(
            new LocString("gameplay_ui", $"PACKMASTER-{keyPrefix}_KEYWORD.title"),
            new LocString("gameplay_ui", $"PACKMASTER-{keyPrefix}_KEYWORD.description"))];

    private static Func<PackmasterCard, IHoverTip[]> CardTip<T>() where T : CardModel =>
        self => self is T ? [] : [HoverTipFactory.FromCard<T>()];

    private static readonly Dictionary<string, Func<PackmasterCard, IHoverTip[]>> TermMap = BuildTermMap();

    private static readonly (string Name, Func<IHoverTip[]> Tips)[] PlainWeaponOrbMentions =
    [
        ("Cat O' Nine Tails", () => [HoverTipFactory.FromOrb<CatONineTailsOrb>()]),
        ("Powder Keg", () => [HoverTipFactory.FromOrb<PowderKegOrb>()]),
        ("Reaper's Scythe", () => [HoverTipFactory.FromOrb<ReapersScytheOrb>(), HoverTipFactory.FromPower<ReapersMarkPower>()]),
        ("Sword of Fire", () => [HoverTipFactory.FromOrb<SwordOfFireOrb>()]),
        ("Sword of Wisdom", () => [HoverTipFactory.FromOrb<SwordOfWisdomOrb>()]),
        ("Sword of Chaos", () => [HoverTipFactory.FromOrb<SwordOfChaosOrb>()]),
    ];

    private static Dictionary<string, Func<PackmasterCard, IHoverTip[]>> BuildTermMap()
    {
        var m = new Dictionary<string, Func<PackmasterCard, IHoverTip[]>>(StringComparer.OrdinalIgnoreCase);
        void Add(Func<PackmasterCard, IHoverTip[]> factory, params string[] names)
        {
            foreach (var n in names) m[n] = factory;
        }

        // Packmaster Orbs (with their referenced powers/cards)
        Add(_ => [HoverTipFactory.FromOrb<OblivionOrb>(), HoverTipFactory.FromPower<RuinPower>()], "oblivion");
        Add(_ => [HoverTipFactory.FromOrb<FireSpiritOrb>(), HoverTipFactory.FromPower<IgnitePower>(), HoverTipFactory.FromPower<FocusPower>()], "fire spirit");
        Add(_ => [HoverTipFactory.FromOrb<LeprechaunOrb>(), HoverTipFactory.FromPower<JinxPower>()], "leprechaun");
        Add(_ => [HoverTipFactory.FromOrb<PorcupineOrb>(), HoverTipFactory.FromCard<Quill>(), HoverTipFactory.FromPower<ThornsPower>()], "porcupine");
        Add(_ => [HoverTipFactory.FromOrb<LightOrb>(), HoverTipFactory.FromPower<ConfessionPower>()], "light");
        Add(Orb<LouseOrb>(), "rainbow louse");
        Add(Orb<PandaOrb>(), "panda", "pandas");
        Add(Orb<SwarmOfBeesOrb>(), "swarm of bees");
        Add(Orb<WolfOrb>(), "wolf");
        Add(Orb<WanderbotOrb>(), "wanderbot");
        Add(Orb<CutlassOrb>(), "cutlass");

        // Vanilla Orbs
        Add(Orb<LightningOrb>(), "lightning");
        Add(Orb<FrostOrb>(), "frost");
        Add(Orb<DarkOrb>(), "dark");
        Add(Orb<PlasmaOrb>(), "plasma");

        // Packmaster Powers
        Add(Pow<FalloutPower>(), "fallout");
        Add(Pow<IgnitePower>(), "ignite");
        Add(Pow<FrostbitePower>(), "frostbite");
        Add(Pow<RuinPower>(), "ruin");
        Add(Pow<JinxPower>(), "jinx");
        Add(Pow<PenancePower>(), "penance");
        Add(Pow<ConfessionPower>(), "confession");
        Add(Pow<AggressionStancePower>(), "aggression");
        Add(Pow<DistortionPower>(), "distortion");
        Add(Pow<RuePower>(), "rue");
        Add(Pow<ChargeUpPower>(), "charge up", "charge-up");
        Add(Pow<InspirationPower>(), "inspiration");
        Add(Pow<RendPower>(), "rend");
        Add(Pow<HuntersMarkPower>(), "hunted");
        Add(Pow<ReapersMarkPower>(), "reaper's mark");
        Add(Pow<DuplicationPackmasterPower>(), "duplication", "duplicate");
        Add(Pow<DicePower>(), "dice", "d6", "d8", "d20");
        Add(Pow<AdvantagePower>(), "advantage");
        Add(Pow<JailPower>(), "jail");
        Add(Pow<DownfallTempHpPower>(), "temp hp", "temporary hp");
        Add(Pow<EnragePowerPlayer>(), "enraged");
        Add(Pow<MhInvinciblePower>(), "invincible");
        Add(Pow<LuciferiumAddictionPower>(), "addiction");
        Add(Pow<PmMarkPower>(), "mark");

        // Vanilla Powers
        Add(Pow<StrengthPower>(), "strength");
        Add(Pow<DexterityPower>(), "dexterity");
        Add(Pow<FocusPower>(), "focus");
        Add(Pow<WeakPower>(), "weak");
        Add(Pow<VulnerablePower>(), "vulnerable");
        Add(Pow<PoisonPower>(), "poison", "poisoned");
        Add(Pow<PlatingPower>(), "plating");
        Add(Pow<ThornsPower>(), "thorns");
        Add(Pow<ArtifactPower>(), "artifact");
        Add(Pow<IntangiblePower>(), "intangible");
        Add(Pow<VigorPower>(), "vigor");
        Add(Pow<RitualPower>(), "ritual");
        Add(Pow<SlowPower>(), "slow");
        Add(Pow<TheBombPower>(), "the bomb");
        Add(Pow<FrailPower>(), "frail");
        Add(Pow<RegenPower>(), "regen");
        Add(Pow<BlurPower>(), "blur");
        Add(Pow<BufferPower>(), "buffer");
        Add(Pow<ReboundPower>(), "rebound");
        Add(Pow<DoomPower>(), "doom");

        // Vanilla Static & Keyword Tips
        Add(StaticTip(StaticHoverTip.Block), "block");
        Add(StaticTip(StaticHoverTip.Channeling), "channel");
        Add(StaticTip(StaticHoverTip.Evoke), "evoke");
        Add(StaticTip(StaticHoverTip.Fatal), "fatal");
        Add(CardKw(CardKeyword.Exhaust), "exhaust", "exhausts", "exhausted");
        Add(CardKw(CardKeyword.Ethereal), "ethereal");
        Add(CardKw(CardKeyword.Retain), "retain", "retained");
        Add(CardKw(CardKeyword.Innate), "innate");
        Add(CardKw(CardKeyword.Unplayable), "unplayable");

        // Packmaster Custom Keyword Tips
        Add(Kw("BOUNTY"), "bounty");
        Add(Kw("ECHO"), "echo");
        Add(Kw("FLOW"), "flow");
        Add(Kw("SCRY"), "scry");
        Add(Kw("SHARPEN"), "sharpen");
        Add(Kw("AMPLIFY"), "amplify", "amplified");
        Add(Kw("MODIFY"), "modify", "modified");
        Add(Kw("GEM"), "gem", "gem (2 uses)");
        Add(Kw("TRANSMUTE"), "transmute", "transmuted");
        Add(Kw("MUTABLE"), "mutable");
        Add(Kw("RIPPABLE"), "rippable");
        Add(Kw("OCCULT"), "occult");
        Add(Kw("LOCKING"), "locking", "locked");
        Add(Kw("WEAPON"), "weapon", "weapons");
        Add(Kw("SYNERGY"), "synergy");
        Add(Kw("ON_FIRE"), "on fire");
        Add(Kw("ABSORB"), "absorb");
        Add(Kw("NONLETHAL"), "nonlethal");
        Add(Kw("STARTUP"), "startup");
        Add(Kw("UNNATE"), "unnate");
        Add(Kw("MEGATHERAL"), "megathereal");
        Add(Kw("ODD"), "odd");
        Add(Kw("EVEN"), "even");
        Add(Kw("FIRST"), "first");

        // Token / Generated Card Previews
        Add(CardTip<GhostClaw>(), "ghost claw", "ghost claws");
        Add(CardTip<Cannonball>(), "cannonball", "cannonballs");
        Add(CardTip<Fertilizer>(), "fertilizer");
        Add(CardTip<Miracle>(), "miracle");
        Add(CardTip<PmSmite>(), "smite");
        Add(CardTip<PmSafety>(), "safety");
        Add(CardTip<Imp>(), "imp", "imps");
        Add(CardTip<Quill>(), "quill", "quills");
        Add(CardTip<Stick>(), "stick");
        Add(CardTip<Weight>(), "weight", "weights");
        Add(CardTip<Food>(), "food");
        Add(CardTip<RipArtCard>(), "art", "art card");
        Add(CardTip<CoreBlinder>(), "core blinder");
        Add(CardTip<CoreBlaster>(), "core blaster");
        Add(CardTip<Despair>(), "despair");
        Add(CardTip<VanillaCards.Dazed>(), "dazed");
        Add(CardTip<VanillaCards.Wound>(), "wound", "wounds");
        Add(CardTip<VanillaCards.Burn>(), "burn", "burns");
        Add(CardTip<VanillaCards.Slimed>(), "slimed");
        Add(CardTip<VanillaCards.Void>(), "void");
        Add(CardTip<VanillaCards.Shiv>(), "shiv", "shivs");

        return m;
    }

    public static IHoverTip[] GetResolvedTips(PackmasterCard card) =>
        Cache.GetOrAdd(card.GetType(), _ => ResolveForCard(card));

    private static IHoverTip[] ResolveForCard(PackmasterCard card)
    {
        if (!card.Description.Exists())
            return [];

        string raw = card.Description.GetRawText();
        if (string.IsNullOrEmpty(raw))
            return [];

        var tips = new List<IHoverTip>();
        var seenTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match m in GoldTagRegex.Matches(raw))
        {
            string cleaned = NormalizeTerm(m.Groups[1].Value);
            if (cleaned.Length == 0 || !seenTerms.Add(cleaned))
                continue;

            if (cleaned.StartsWith("Persist", StringComparison.OrdinalIgnoreCase))
                tips.AddRange(Kw("PERSIST")(card));
            else if (TermMap.TryGetValue(cleaned, out var factory))
                tips.AddRange(factory(card));
        }

        foreach (var (name, factory) in PlainWeaponOrbMentions)
        {
            if (raw.Contains(name, StringComparison.OrdinalIgnoreCase))
                tips.AddRange(factory());
        }

        return tips.Count == 0 ? [] : IHoverTip.RemoveDupes(tips).ToArray();
    }

    private static string NormalizeTerm(string raw)
    {
        string s = TemplateBlockRegex.Replace(raw, match =>
        {
            string inner = match.Value;
            int pluralIdx = inner.IndexOf(":plural:", StringComparison.OrdinalIgnoreCase);
            if (pluralIdx < 0)
                return string.Empty;
            string rest = inner[(pluralIdx + ":plural:".Length)..^1];
            int pipe = rest.IndexOf('|');
            return pipe >= 0 ? rest[..pipe] : rest;
        });

        return s.Trim().TrimEnd(':', '.', ',');
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.HoverTips), MethodType.Getter)]
internal static class PackmasterCardHoverTipsPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref IEnumerable<IHoverTip> __result)
    {
        if (__instance is not PackmasterCard pmCard)
            return;

        var extra = PackmasterHoverTipResolver.GetResolvedTips(pmCard);
        if (extra.Length == 0)
            return;

        var combined = new List<IHoverTip>(__result);
        var existingTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var existingIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var existing in combined)
        {
            if (!string.IsNullOrEmpty(existing.Id))
                existingIds.Add(existing.Id);
            if (existing is HoverTip ht && !string.IsNullOrEmpty(ht.Title))
                existingTitles.Add(ht.Title);
        }

        foreach (var tip in extra)
        {
            if (!string.IsNullOrEmpty(tip.Id) && !existingIds.Add(tip.Id))
                continue;
            if (tip is HoverTip ht && !string.IsNullOrEmpty(ht.Title) && !existingTitles.Add(ht.Title))
                continue;
            combined.Add(tip);
        }

        __result = combined;
    }
}
