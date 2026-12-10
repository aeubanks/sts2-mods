using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Downfall.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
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

    private static HoverTip KeywordTip(string keyPrefix) =>
        new(
            new LocString("gameplay_ui", $"PACKMASTER-{keyPrefix}_KEYWORD.title"),
            new LocString("gameplay_ui", $"PACKMASTER-{keyPrefix}_KEYWORD.description"));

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

            AddTipsForTerm(cleaned, card, tips);
        }

        // Also match Weapon Orb names that may appear in plain text without [gold] tags.
        CheckPlainWeaponOrbMentions(raw, tips);

        if (tips.Count == 0)
            return [];

        return IHoverTip.RemoveDupes(tips).ToArray();
    }

    private static string NormalizeTerm(string raw)
    {
        // Strip SmartFormat blocks like {IfUpgraded:show:+|} or {Cards:plural:Wound|Wounds}
        string s = TemplateBlockRegex.Replace(raw, match =>
        {
            string inner = match.Value;
            int pluralIdx = inner.IndexOf(":plural:", StringComparison.OrdinalIgnoreCase);
            if (pluralIdx >= 0)
            {
                string rest = inner[(pluralIdx + ":plural:".Length)..^1];
                int pipe = rest.IndexOf('|');
                return pipe >= 0 ? rest[..pipe] : rest;
            }
            return string.Empty;
        });

        return s.Trim().TrimEnd(':', '.', ',');
    }

    private static void CheckPlainWeaponOrbMentions(string raw, List<IHoverTip> tips)
    {
        if (raw.Contains("Cat O' Nine Tails", StringComparison.OrdinalIgnoreCase))
            tips.Add(HoverTipFactory.FromOrb<CatONineTailsOrb>());
        if (raw.Contains("Powder Keg", StringComparison.OrdinalIgnoreCase))
            tips.Add(HoverTipFactory.FromOrb<PowderKegOrb>());
        if (raw.Contains("Reaper's Scythe", StringComparison.OrdinalIgnoreCase))
        {
            tips.Add(HoverTipFactory.FromOrb<ReapersScytheOrb>());
            tips.Add(HoverTipFactory.FromPower<ReapersMarkPower>());
        }
        if (raw.Contains("Sword of Fire", StringComparison.OrdinalIgnoreCase))
            tips.Add(HoverTipFactory.FromOrb<SwordOfFireOrb>());
        if (raw.Contains("Sword of Wisdom", StringComparison.OrdinalIgnoreCase))
            tips.Add(HoverTipFactory.FromOrb<SwordOfWisdomOrb>());
        if (raw.Contains("Sword of Chaos", StringComparison.OrdinalIgnoreCase))
            tips.Add(HoverTipFactory.FromOrb<SwordOfChaosOrb>());
    }

    private static void AddTipsForTerm(string term, PackmasterCard self, List<IHoverTip> tips)
    {
        // Normalize trailing numbers for terms like "Persist 2" / "Persist 3"
        if (term.StartsWith("Persist", StringComparison.OrdinalIgnoreCase))
        {
            tips.Add(KeywordTip("PERSIST"));
            return;
        }

        switch (term.ToLowerInvariant())
        {
            // ---- Packmaster Orbs ----
            case "oblivion":
                tips.Add(HoverTipFactory.FromOrb<OblivionOrb>());
                tips.Add(HoverTipFactory.FromPower<RuinPower>());
                break;
            case "fire spirit":
                tips.Add(HoverTipFactory.FromOrb<FireSpiritOrb>());
                tips.Add(HoverTipFactory.FromPower<IgnitePower>());
                tips.Add(HoverTipFactory.FromPower<FocusPower>());
                break;
            case "leprechaun":
                tips.Add(HoverTipFactory.FromOrb<LeprechaunOrb>());
                tips.Add(HoverTipFactory.FromPower<JinxPower>());
                break;
            case "rainbow louse":
                tips.Add(HoverTipFactory.FromOrb<LouseOrb>());
                break;
            case "panda":
            case "pandas":
                tips.Add(HoverTipFactory.FromOrb<PandaOrb>());
                break;
            case "porcupine":
                tips.Add(HoverTipFactory.FromOrb<PorcupineOrb>());
                tips.Add(HoverTipFactory.FromCard<Quill>());
                tips.Add(HoverTipFactory.FromPower<ThornsPower>());
                break;
            case "swarm of bees":
                tips.Add(HoverTipFactory.FromOrb<SwarmOfBeesOrb>());
                break;
            case "wolf":
                tips.Add(HoverTipFactory.FromOrb<WolfOrb>());
                break;
            case "light":
                tips.Add(HoverTipFactory.FromOrb<LightOrb>());
                tips.Add(HoverTipFactory.FromPower<ConfessionPower>());
                break;
            case "wanderbot":
                tips.Add(HoverTipFactory.FromOrb<WanderbotOrb>());
                break;
            case "cutlass":
                tips.Add(HoverTipFactory.FromOrb<CutlassOrb>());
                break;

            // ---- Vanilla Orbs ----
            case "lightning":
                tips.Add(HoverTipFactory.FromOrb<LightningOrb>());
                break;
            case "frost":
                tips.Add(HoverTipFactory.FromOrb<FrostOrb>());
                break;
            case "dark":
                tips.Add(HoverTipFactory.FromOrb<DarkOrb>());
                break;
            case "plasma":
                tips.Add(HoverTipFactory.FromOrb<PlasmaOrb>());
                break;

            // ---- Packmaster Powers ----
            case "fallout":
                tips.Add(HoverTipFactory.FromPower<FalloutPower>());
                break;
            case "ignite":
                tips.Add(HoverTipFactory.FromPower<IgnitePower>());
                break;
            case "frostbite":
                tips.Add(HoverTipFactory.FromPower<FrostbitePower>());
                break;
            case "ruin":
                tips.Add(HoverTipFactory.FromPower<RuinPower>());
                break;
            case "jinx":
                tips.Add(HoverTipFactory.FromPower<JinxPower>());
                break;
            case "penance":
                tips.Add(HoverTipFactory.FromPower<PenancePower>());
                break;
            case "confession":
                tips.Add(HoverTipFactory.FromPower<ConfessionPower>());
                break;
            case "aggression":
                tips.Add(HoverTipFactory.FromPower<AggressionStancePower>());
                break;
            case "distortion":
                tips.Add(HoverTipFactory.FromPower<DistortionPower>());
                break;
            case "rue":
                tips.Add(HoverTipFactory.FromPower<RuePower>());
                break;
            case "charge up":
            case "charge-up":
                tips.Add(HoverTipFactory.FromPower<ChargeUpPower>());
                break;
            case "inspiration":
                tips.Add(HoverTipFactory.FromPower<InspirationPower>());
                break;
            case "rend":
                tips.Add(HoverTipFactory.FromPower<RendPower>());
                break;
            case "hunted":
                tips.Add(HoverTipFactory.FromPower<HuntersMarkPower>());
                break;
            case "reaper's mark":
                tips.Add(HoverTipFactory.FromPower<ReapersMarkPower>());
                break;
            case "duplication":
            case "duplicate":
                tips.Add(HoverTipFactory.FromPower<DuplicationPackmasterPower>());
                break;
            case "dice":
            case "d6":
            case "d8":
            case "d20":
                tips.Add(HoverTipFactory.FromPower<DicePower>());
                break;
            case "advantage":
                tips.Add(HoverTipFactory.FromPower<AdvantagePower>());
                break;
            case "jail":
                tips.Add(HoverTipFactory.FromPower<JailPower>());
                break;
            case "temp hp":
            case "temporary hp":
                tips.Add(HoverTipFactory.FromPower<DownfallTempHpPower>());
                break;
            case "enraged":
                tips.Add(HoverTipFactory.FromPower<EnragePowerPlayer>());
                break;
            case "invincible":
                tips.Add(HoverTipFactory.FromPower<MhInvinciblePower>());
                break;
            case "addiction":
                tips.Add(HoverTipFactory.FromPower<LuciferiumAddictionPower>());
                break;
            case "mark":
                tips.Add(HoverTipFactory.FromPower<PmMarkPower>());
                break;

            // ---- Vanilla Powers ----
            case "strength":
                tips.Add(HoverTipFactory.FromPower<StrengthPower>());
                break;
            case "dexterity":
                tips.Add(HoverTipFactory.FromPower<DexterityPower>());
                break;
            case "focus":
                tips.Add(HoverTipFactory.FromPower<FocusPower>());
                break;
            case "weak":
                tips.Add(HoverTipFactory.FromPower<WeakPower>());
                break;
            case "vulnerable":
                tips.Add(HoverTipFactory.FromPower<VulnerablePower>());
                break;
            case "poison":
            case "poisoned":
                tips.Add(HoverTipFactory.FromPower<PoisonPower>());
                break;
            case "plating":
                tips.Add(HoverTipFactory.FromPower<PlatingPower>());
                break;
            case "thorns":
                tips.Add(HoverTipFactory.FromPower<ThornsPower>());
                break;
            case "artifact":
                tips.Add(HoverTipFactory.FromPower<ArtifactPower>());
                break;
            case "intangible":
                tips.Add(HoverTipFactory.FromPower<IntangiblePower>());
                break;
            case "vigor":
                tips.Add(HoverTipFactory.FromPower<VigorPower>());
                break;
            case "ritual":
                tips.Add(HoverTipFactory.FromPower<RitualPower>());
                break;
            case "slow":
                tips.Add(HoverTipFactory.FromPower<SlowPower>());
                break;
            case "the bomb":
                tips.Add(HoverTipFactory.FromPower<TheBombPower>());
                break;
            case "frail":
                tips.Add(HoverTipFactory.FromPower<FrailPower>());
                break;
            case "regen":
                tips.Add(HoverTipFactory.FromPower<RegenPower>());
                break;
            case "blur":
                tips.Add(HoverTipFactory.FromPower<BlurPower>());
                break;
            case "buffer":
                tips.Add(HoverTipFactory.FromPower<BufferPower>());
                break;
            case "rebound":
                tips.Add(HoverTipFactory.FromPower<ReboundPower>());
                break;
            case "doom":
                tips.Add(HoverTipFactory.FromPower<DoomPower>());
                break;

            // ---- Vanilla Static & Keyword Tips ----
            case "block":
                tips.Add(HoverTipFactory.Static(StaticHoverTip.Block));
                break;
            case "channel":
                tips.Add(HoverTipFactory.Static(StaticHoverTip.Channeling));
                break;
            case "evoke":
                tips.Add(HoverTipFactory.Static(StaticHoverTip.Evoke));
                break;
            case "fatal":
                tips.Add(HoverTipFactory.Static(StaticHoverTip.Fatal));
                break;
            case "exhaust":
            case "exhausts":
            case "exhausted":
                tips.Add(HoverTipFactory.FromKeyword(CardKeyword.Exhaust));
                break;
            case "ethereal":
                tips.Add(HoverTipFactory.FromKeyword(CardKeyword.Ethereal));
                break;
            case "retain":
            case "retained":
                tips.Add(HoverTipFactory.FromKeyword(CardKeyword.Retain));
                break;
            case "innate":
                tips.Add(HoverTipFactory.FromKeyword(CardKeyword.Innate));
                break;
            case "unplayable":
                tips.Add(HoverTipFactory.FromKeyword(CardKeyword.Unplayable));
                break;

            // ---- Packmaster Custom Keyword Tips ----
            case "bounty":
                tips.Add(KeywordTip("BOUNTY"));
                break;
            case "echo":
                tips.Add(KeywordTip("ECHO"));
                break;
            case "flow":
                tips.Add(KeywordTip("FLOW"));
                break;
            case "scry":
                tips.Add(KeywordTip("SCRY"));
                break;
            case "sharpen":
                tips.Add(KeywordTip("SHARPEN"));
                break;
            case "amplify":
            case "amplified":
                tips.Add(KeywordTip("AMPLIFY"));
                break;
            case "modify":
            case "modified":
                tips.Add(KeywordTip("MODIFY"));
                break;
            case "gem":
            case "gem (2 uses)":
                tips.Add(KeywordTip("GEM"));
                break;
            case "transmute":
            case "transmuted":
                tips.Add(KeywordTip("TRANSMUTE"));
                break;
            case "mutable":
                tips.Add(KeywordTip("MUTABLE"));
                break;
            case "rippable":
                tips.Add(KeywordTip("RIPPABLE"));
                break;
            case "occult":
                tips.Add(KeywordTip("OCCULT"));
                break;
            case "locking":
            case "locked":
                tips.Add(KeywordTip("LOCKING"));
                break;
            case "weapon":
            case "weapons":
                tips.Add(KeywordTip("WEAPON"));
                break;
            case "synergy":
                tips.Add(KeywordTip("SYNERGY"));
                break;
            case "on fire":
                tips.Add(KeywordTip("ON_FIRE"));
                break;
            case "absorb":
                tips.Add(KeywordTip("ABSORB"));
                break;
            case "nonlethal":
                tips.Add(KeywordTip("NONLETHAL"));
                break;
            case "startup":
                tips.Add(KeywordTip("STARTUP"));
                break;
            case "unnate":
                tips.Add(KeywordTip("UNNATE"));
                break;
            case "megathereal":
                tips.Add(KeywordTip("MEGATHERAL"));
                break;
            case "odd":
                tips.Add(KeywordTip("ODD"));
                break;
            case "even":
                tips.Add(KeywordTip("EVEN"));
                break;
            case "first":
                tips.Add(KeywordTip("FIRST"));
                break;

            // ---- Token / Generated Card Previews (skip self-reference) ----
            case "ghost claw":
            case "ghost claws":
                AddCardTip<GhostClaw>(self, tips);
                break;
            case "cannonball":
            case "cannonballs":
                AddCardTip<Cannonball>(self, tips);
                break;
            case "fertilizer":
                AddCardTip<Fertilizer>(self, tips);
                break;
            case "miracle":
                AddCardTip<Miracle>(self, tips);
                break;
            case "smite":
                AddCardTip<PmSmite>(self, tips);
                break;
            case "safety":
                AddCardTip<PmSafety>(self, tips);
                break;
            case "imp":
            case "imps":
                AddCardTip<Imp>(self, tips);
                break;
            case "quill":
            case "quills":
                AddCardTip<Quill>(self, tips);
                break;
            case "stick":
                AddCardTip<Stick>(self, tips);
                break;
            case "weight":
            case "weights":
                AddCardTip<Weight>(self, tips);
                break;
            case "food":
                AddCardTip<Food>(self, tips);
                break;
            case "art":
            case "art card":
                AddCardTip<RipArtCard>(self, tips);
                break;
            case "core blinder":
                AddCardTip<CoreBlinder>(self, tips);
                break;
            case "core blaster":
                AddCardTip<CoreBlaster>(self, tips);
                break;
            case "despair":
                AddCardTip<Despair>(self, tips);
                break;
            case "dazed":
                AddCardTip<VanillaCards.Dazed>(self, tips);
                break;
            case "wound":
            case "wounds":
                AddCardTip<VanillaCards.Wound>(self, tips);
                break;
            case "burn":
            case "burns":
                AddCardTip<VanillaCards.Burn>(self, tips);
                break;
            case "slimed":
                AddCardTip<VanillaCards.Slimed>(self, tips);
                break;
            case "void":
                AddCardTip<VanillaCards.Void>(self, tips);
                break;
            case "shiv":
            case "shivs":
                AddCardTip<VanillaCards.Shiv>(self, tips);
                break;
        }
    }

    private static void AddCardTip<T>(PackmasterCard self, List<IHoverTip> tips) where T : CardModel
    {
        if (self is T)
            return;
        tips.Add(HoverTipFactory.FromCard<T>());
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
