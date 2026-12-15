using System.Reflection;
using System.Runtime.CompilerServices;
using BaseLib.Patches.Saves;
using HarmonyLib;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models.Orbs;
using Packmaster.Cards.Basics;
using Packmaster.Cards.Claw;
using Packmaster.Cards.Legacy;
using Packmaster.Powers;

namespace Packmaster.Core;

public interface IClawCard;

public interface IBasicCard;

public interface IColorlessCard;

public sealed class CardModState
{
    public bool IsBasic;
    public bool HasStrikeTag;
    public bool HasClawTag;
    public int MakeGhostClawCount;
    public int ExtraPlayCount;
    public int KillerQueenDamage;

    // Mad Science & Gems modifiers
    public bool IsModified;
    public int BonusBlockOnPlay;
    public int DrawCardsOnPlay;
    public int ChannelFrostOnPlay;
    public int ChannelLightningOnPlay;
    public int GainCannonballOnPlay;
    public bool CannonballUpgraded;
    public CardModel? AbsorbedCard;
    public int ReduceDebuffsOnPlay;
    public int RollD6OnPlay;
    public int EnergyNextTurnOnPlay;
    public int TempStrengthOnPlay;
    public bool HasPersist;
    public int PersistTurnRound = -1;
    public int PersistPlaysThisTurn;

    // Psychic pack modifiers
    public bool IsOccult;
    public bool IsLocked;
    public int UnplayableTurnRound = -1;
    public bool PlayedViaOccult;

    // Transmutation pack modifiers
    public int PurityBonus;
    public int MutableDamage;
    public int MutableBlock;
    public int MutableDrawOnTransmute;
    public bool MutableFreeToPlay;
    public bool MutableTransmuteSelf;

    // Pixie, Rimworld, Rip, Blacksmiths modifiers
    public bool IsPaintedForeign;
    public int OnFireCount;
    public bool IsRippable;
    public bool IsRipTextHalf;
    public int BonusUpgradeCount;
}

public static class PackmasterCardModifiers
{
    private static readonly ConditionalWeakTable<CardModel, CardModState> States = new();
    private static bool _saveRegistered;

    public static void Initialize()
    {
        if (_saveRegistered)
            return;
        _saveRegistered = true;

        ExtendedSaveTypes.RegisterSavedValue<CardModel, string>(
            "packmaster_card_mods",
            getter: SerializeCardMods,
            setter: DeserializeCardMods,
            serializer: (val, writer) => writer.WriteString(val ?? string.Empty),
            deserializer: reader => reader.ReadString());
    }

    private static string? SerializeCardMods(CardModel card)
    {
        if (!States.TryGetValue(card, out var s))
            return null;

        var parts = new List<string>();
        if (s.IsModified) parts.Add("mod=1");
        if (s.BonusBlockOnPlay > 0) parts.Add($"blk={s.BonusBlockOnPlay}");
        if (s.DrawCardsOnPlay > 0) parts.Add($"drw={s.DrawCardsOnPlay}");
        if (s.ChannelFrostOnPlay > 0) parts.Add($"frst={s.ChannelFrostOnPlay}");
        if (s.ChannelLightningOnPlay > 0) parts.Add($"ltng={s.ChannelLightningOnPlay}");
        if (s.GainCannonballOnPlay > 0) parts.Add($"cb={s.GainCannonballOnPlay}");
        if (s.CannonballUpgraded) parts.Add("cbu=1");
        if (s.ReduceDebuffsOnPlay > 0) parts.Add($"clns={s.ReduceDebuffsOnPlay}");
        if (s.RollD6OnPlay > 0) parts.Add($"d6={s.RollD6OnPlay}");
        if (s.EnergyNextTurnOnPlay > 0) parts.Add($"nrg={s.EnergyNextTurnOnPlay}");
        if (s.TempStrengthOnPlay > 0) parts.Add($"tstr={s.TempStrengthOnPlay}");
        if (s.HasPersist) parts.Add("prs=1");
        if (s.ExtraPlayCount > 0) parts.Add($"xp={s.ExtraPlayCount}");
        if (s.HasStrikeTag) parts.Add("stk=1");
        if (s.HasClawTag) parts.Add("clw=1");
        if (s.IsBasic) parts.Add("bsc=1");
        if (s.MakeGhostClawCount > 0) parts.Add($"gc={s.MakeGhostClawCount}");
        if (s.KillerQueenDamage > 0) parts.Add($"kq={s.KillerQueenDamage}");
        if (s.IsOccult) parts.Add("occ=1");
        return parts.Count > 0 ? string.Join(";", parts) : null;
    }

    private static void DeserializeCardMods(CardModel card, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return;

        var s = States.GetOrCreateValue(card);
        foreach (var token in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = token.IndexOf('=');
            if (eq <= 0 || eq >= token.Length - 1)
                continue;

            string key = token[..eq];
            if (!int.TryParse(token[(eq + 1)..], out int val))
                continue;

            switch (key)
            {
                case "mod": s.IsModified = val != 0; break;
                case "blk": s.BonusBlockOnPlay = val; break;
                case "drw": s.DrawCardsOnPlay = val; break;
                case "frst": s.ChannelFrostOnPlay = val; break;
                case "ltng": s.ChannelLightningOnPlay = val; break;
                case "cb": s.GainCannonballOnPlay = val; break;
                case "cbu": s.CannonballUpgraded = val != 0; break;
                case "clns": s.ReduceDebuffsOnPlay = val; break;
                case "d6": s.RollD6OnPlay = val; break;
                case "nrg": s.EnergyNextTurnOnPlay = val; break;
                case "tstr": s.TempStrengthOnPlay = val; break;
                case "prs": s.HasPersist = val != 0; break;
                case "xp": s.ExtraPlayCount = val; break;
                case "stk": s.HasStrikeTag = val != 0; break;
                case "clw": s.HasClawTag = val != 0; break;
                case "bsc": s.IsBasic = val != 0; break;
                case "gc": s.MakeGhostClawCount = val; break;
                case "kq": s.KillerQueenDamage = val; break;
                case "occ": s.IsOccult = val != 0; break;
            }
        }
    }

    public static List<string> BuildModifierDescriptionLines(CardModState s)
    {
        var lines = new List<string>();
        if (s.TempStrengthOnPlay > 0)
            lines.Add($"Gain {s.TempStrengthOnPlay} temporary [gold]Strength[/gold].");
        if (s.RollD6OnPlay > 0)
            lines.Add(s.RollD6OnPlay == 1 ? "Roll a [gold]D6[/gold]." : $"Roll {s.RollD6OnPlay} [gold]D6s[/gold].");
        if (s.ReduceDebuffsOnPlay > 0)
            lines.Add($"Reduce debuffs by {s.ReduceDebuffsOnPlay}.");
        if (s.ChannelFrostOnPlay > 0)
            lines.Add($"Channel {s.ChannelFrostOnPlay} [gold]Frost[/gold].");
        if (s.ChannelLightningOnPlay > 0)
            lines.Add($"Channel {s.ChannelLightningOnPlay} [gold]Lightning[/gold].");
        if (s.DrawCardsOnPlay > 0)
            lines.Add(s.DrawCardsOnPlay == 1 ? "Draw 1 card." : $"Draw {s.DrawCardsOnPlay} cards.");
        if (s.EnergyNextTurnOnPlay > 0)
            lines.Add($"Next turn, gain {s.EnergyNextTurnOnPlay} Energy.");
        if (s.HasPersist)
            lines.Add("[gold]Persist[/gold] 2.");
        if (s.BonusBlockOnPlay > 0)
            lines.Add($"Gain {s.BonusBlockOnPlay} [gold]Block[/gold].");
        if (s.GainCannonballOnPlay > 0)
            lines.Add(s.GainCannonballOnPlay == 1
                ? $"Add a [gold]Cannonball{(s.CannonballUpgraded ? "+" : "")}[/gold] to your hand."
                : $"Add {s.GainCannonballOnPlay} [gold]Cannonballs{(s.CannonballUpgraded ? "+" : "")}[/gold] to your hand.");
        if (s.ExtraPlayCount > 0)
            lines.Add(s.ExtraPlayCount == 1 ? "Plays twice." : $"Plays {s.ExtraPlayCount + 1} times.");
        if (s.AbsorbedCard is not null)
            lines.Add($"Play [gold]{s.AbsorbedCard.Title}[/gold].");
        if (s.IsRippable && !s.IsRipTextHalf)
            lines.Add("[gold]Rippable[/gold].");
        return lines;
    }

    private static readonly FieldInfo? IsUpgradingField =
        typeof(CardModel).GetField("_isUpgrading", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo? OnUpgradeMethod =
        typeof(CardModel).GetMethod("OnUpgrade", BindingFlags.Instance | BindingFlags.NonPublic);

    public static CardModState GetOrCreate(CardModel card) => States.GetOrCreateValue(card);

    public static bool TryGet(CardModel card, out CardModState? state) => States.TryGetValue(card, out state);

    public static void CopyModifiers(CardModel source, CardModel target)
    {
        if (!States.TryGetValue(source, out var src))
            return;

        var dst = States.GetOrCreateValue(target);
        dst.IsBasic = src.IsBasic;
        dst.HasStrikeTag = src.HasStrikeTag;
        dst.HasClawTag = src.HasClawTag;
        dst.MakeGhostClawCount = src.MakeGhostClawCount;
        dst.ExtraPlayCount = src.ExtraPlayCount;
        dst.KillerQueenDamage = src.KillerQueenDamage;
        dst.IsModified = src.IsModified;
        dst.BonusBlockOnPlay = src.BonusBlockOnPlay;
        dst.DrawCardsOnPlay = src.DrawCardsOnPlay;
        dst.ChannelFrostOnPlay = src.ChannelFrostOnPlay;
        dst.ChannelLightningOnPlay = src.ChannelLightningOnPlay;
        dst.GainCannonballOnPlay = src.GainCannonballOnPlay;
        dst.CannonballUpgraded = src.CannonballUpgraded;
        dst.AbsorbedCard = src.AbsorbedCard;
        dst.ReduceDebuffsOnPlay = src.ReduceDebuffsOnPlay;
        dst.RollD6OnPlay = src.RollD6OnPlay;
        dst.EnergyNextTurnOnPlay = src.EnergyNextTurnOnPlay;
        dst.TempStrengthOnPlay = src.TempStrengthOnPlay;
        dst.HasPersist = src.HasPersist;
        dst.IsOccult = src.IsOccult;
        dst.IsLocked = src.IsLocked;
        dst.UnplayableTurnRound = src.UnplayableTurnRound;
        dst.PurityBonus = src.PurityBonus;
        dst.MutableDamage = src.MutableDamage;
        dst.MutableBlock = src.MutableBlock;
        dst.MutableDrawOnTransmute = src.MutableDrawOnTransmute;
        dst.MutableFreeToPlay = src.MutableFreeToPlay;
        dst.MutableTransmuteSelf = src.MutableTransmuteSelf;
        dst.IsPaintedForeign = src.IsPaintedForeign;
        dst.OnFireCount = src.OnFireCount;
        dst.IsRippable = src.IsRippable;
        dst.IsRipTextHalf = src.IsRipTextHalf;
        dst.BonusUpgradeCount = src.BonusUpgradeCount;
    }

    public static bool IsPaintedForeign(CardModel card) =>
        States.TryGetValue(card, out var s) && s.IsPaintedForeign;

    public static void MarkPaintedForeign(CardModel card) =>
        States.GetOrCreateValue(card).IsPaintedForeign = true;

    public static int GetOnFireCount(CardModel card) =>
        States.TryGetValue(card, out var s) ? s.OnFireCount : 0;

    public static void SetOnFire(CardModel card, int count = 1)
    {
        var state = States.GetOrCreateValue(card);
        state.OnFireCount += Math.Max(1, count);
        card.AddKeyword(CardKeyword.Exhaust);
    }

    public static bool IsRippable(CardModel card) =>
        States.TryGetValue(card, out var s) && s.IsRippable;

    public static void MarkRippable(CardModel card)
    {
        var state = States.GetOrCreateValue(card);
        if (!state.IsRipTextHalf)
            state.IsRippable = true;
    }

    public static bool IsRipTextHalf(CardModel card) =>
        States.TryGetValue(card, out var s) && s.IsRipTextHalf;

    public static bool IsRippableCard(CardModel card) =>
        !IsRipTextHalf(card)
        && card is not IRipArtCard
        && (card is IRipCard || IsRippable(card));

    public static void MarkAsRipTextHalf(CardModel card)
    {
        var state = States.GetOrCreateValue(card);
        state.IsRippable = false;
        state.IsRipTextHalf = true;
    }

    public static bool IsOccult(CardModel card) =>
        States.TryGetValue(card, out var s) && s.IsOccult;

    public static void MarkOccult(CardModel card)
    {
        States.GetOrCreateValue(card).IsOccult = true;
    }

    public static bool IsLocked(CardModel card) =>
        States.TryGetValue(card, out var s) && s.IsLocked;

    public static void LockCard(CardModel card)
    {
        States.GetOrCreateValue(card).IsLocked = true;
    }

    public static void MarkUnplayableThisTurn(CardModel card, int roundNumber)
    {
        States.GetOrCreateValue(card).UnplayableTurnRound = roundNumber;
    }

    public static bool IsUnplayableThisTurn(CardModel card)
    {
        if (!States.TryGetValue(card, out var s) || s.UnplayableTurnRound < 0)
            return false;
        int round = card.CombatState?.RoundNumber ?? card.Owner?.Creature.CombatState?.RoundNumber ?? -1;
        return s.UnplayableTurnRound == round;
    }

    public static bool IsModified(CardModel card) =>
        States.TryGetValue(card, out var s) && s.IsModified;

    public static void MarkModified(CardModel card)
    {
        States.GetOrCreateValue(card).IsModified = true;
    }

    public static bool IsColorlessCard(CardModel card) =>
        card.Pool.IsColorless || card is IColorlessCard;

    public static void AddKillerQueenDamage(CardModel card, int amount)
    {
        if (amount > 0)
        {
            States.GetOrCreateValue(card).KillerQueenDamage += amount;
        }
    }

    public static int GetKillerQueenDamage(CardModel card) =>
        States.TryGetValue(card, out var s) ? s.KillerQueenDamage : 0;

    private static readonly ConditionalWeakTable<PlayerCombatState, StrongBox<int>> UnusedBlockByPlayer = new();

    public static void RecordUnusedBlockLastTurn(Player player, int amount)
    {
        if (player.PlayerCombatState is { } pcs)
        {
            UnusedBlockByPlayer.GetOrCreateValue(pcs).Value = Math.Max(0, amount);
        }
    }

    public static int GetUnusedBlockLastTurn(Player? player) =>
        player?.PlayerCombatState is { } pcs && UnusedBlockByPlayer.TryGetValue(pcs, out var box) ? box.Value : 0;

    public static bool IsBasicCard(CardModel card) =>
        card.Rarity == CardRarity.Basic
        || card is IBasicCard
        || (States.TryGetValue(card, out var s) && s.IsBasic);

    public static void MarkAsBasic(CardModel card)
    {
        States.GetOrCreateValue(card).IsBasic = true;
    }

    public static bool IsStrikeCard(CardModel card) =>
        card.Tags.Contains(CardTag.Strike)
        || (States.TryGetValue(card, out var s) && s.HasStrikeTag);

    public static void AddStrikeTag(CardModel card)
    {
        States.GetOrCreateValue(card).HasStrikeTag = true;
    }

    public static bool IsClawCard(CardModel card) =>
        card is IClawCard
        || card is MegaCrit.Sts2.Core.Models.Cards.Claw
        || (States.TryGetValue(card, out var s) && s.HasClawTag);

    public static void AddClawTag(CardModel card)
    {
        States.GetOrCreateValue(card).HasClawTag = true;
    }

    public static void AddMakeGhostClawModifier(CardModel card, int count = 1)
    {
        var state = States.GetOrCreateValue(card);
        state.MakeGhostClawCount += count;
    }

    public static int GetMakeGhostClawCount(CardModel card) =>
        States.TryGetValue(card, out var s) ? s.MakeGhostClawCount : 0;

    public static void SetExtraPlayCount(CardModel card, int extraPlays)
    {
        States.GetOrCreateValue(card).ExtraPlayCount = Math.Max(0, extraPlays);
    }

    public static int GetExtraPlayCount(CardModel card) =>
        States.TryGetValue(card, out var s) ? s.ExtraPlayCount : 0;

    public static bool IsCurseOrStatus(CardModel card) =>
        card.Type is CardType.Curse or CardType.Status;

    public static async Task ReduceDebuffsAsync(PlayerChoiceContext choiceContext, Creature target, int amount)
    {
        if (amount <= 0 || !target.IsAlive)
            return;

        foreach (var power in target.Powers.Where(p => p.Type == PowerType.Debuff).ToList())
        {
            if (power.Amount > 0)
            {
                await PowerCmd.ModifyAmount(choiceContext, power, -Math.Min(power.Amount, amount), target, null);
            }
            else if (power.Amount < 0)
            {
                int delta = Math.Min(-power.Amount, amount);
                await PowerCmd.ModifyAmount(choiceContext, power, delta, target, null);
            }
        }
    }

    public static int GetBonusUpgradeCount(CardModel card) =>
        States.TryGetValue(card, out var s) ? s.BonusUpgradeCount : 0;

    public static int GetEffectiveUpgradeLevel(CardModel card) =>
        card.CurrentUpgradeLevel + GetBonusUpgradeCount(card);

    public static void ForceUpgrade(CardModel card, int times = 1)
    {
        if (times <= 0 || card.MaxUpgradeLevel <= 0)
            return;

        card.AssertMutable();
        for (int i = 0; i < times; i++)
        {
            if (card.CurrentUpgradeLevel < card.MaxUpgradeLevel)
            {
                CardCmd.Upgrade(card);
            }
            else if (OnUpgradeMethod is not null)
            {
                // Never mutate _currentUpgradeLevel past MaxUpgradeLevel: vanilla FromSerializable and
                // companion mods (e.g. MintySpire2) upgrade a fresh canonical clone CurrentUpgradeLevel
                // times and throw if CurrentUpgradeLevel > MaxUpgradeLevel.
                IsUpgradingField?.SetValue(card, true);
                try
                {
                    OnUpgradeMethod.Invoke(card, null);
                }
                finally
                {
                    IsUpgradingField?.SetValue(card, false);
                }

                States.GetOrCreateValue(card).BonusUpgradeCount++;
                card.DynamicVars.RecalculateForUpgradeOrEnchant();
                card.FinalizeUpgradeInternal();
            }
        }
    }

    public static void SharpenClaws(Player owner, int amount)
    {
        if (amount <= 0 || owner.PlayerCombatState is not { } pcs)
            return;

        IEnumerable<CardModel> cards = pcs.Hand.Cards
            .Concat(pcs.DrawPile.Cards)
            .Concat(pcs.DiscardPile.Cards);

        foreach (var card in cards)
        {
            if (!IsClawCard(card))
                continue;

            if (card.DynamicVars.ContainsKey("Damage") && card.DynamicVars.Damage.BaseValue > 0m)
            {
                card.DynamicVars.Damage.BaseValue += amount;
            }
        }
    }
}

[HarmonyPatch]
internal static class PackmasterCardModifierPatches
{
    [HarmonyPatch(typeof(AbstractModel), nameof(AbstractModel.MutableClone))]
    [HarmonyPostfix]
    private static void MutableClonePostfix(AbstractModel __instance, AbstractModel __result)
    {
        if (__instance is CardModel src && __result is CardModel dst)
        {
            PackmasterCardModifiers.CopyModifiers(src, dst);
        }
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.Tags), MethodType.Getter)]
    [HarmonyPostfix]
    private static void TagsPostfix(CardModel __instance, ref IEnumerable<CardTag> __result)
    {
        if (PackmasterCardModifiers.TryGet(__instance, out var state)
            && state is { HasStrikeTag: true }
            && !__result.Contains(CardTag.Strike))
        {
            __result = __result.Append(CardTag.Strike);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyCardPlayCount))]
    [HarmonyPostfix]
    private static void ModifyCardPlayCountPostfix(
        CardModel card,
        ref int __result)
    {
        int extra = PackmasterCardModifiers.GetExtraPlayCount(card)
            + PackmasterCardModifiers.GetOnFireCount(card);
        if (extra > 0)
        {
            __result += extra;
        }
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.CanPlay),
        new[] { typeof(UnplayableReason), typeof(AbstractModel) },
        new[] { ArgumentType.Out, ArgumentType.Out })]
    [HarmonyPostfix]
    private static void CanPlayPostfix(
        CardModel __instance,
        ref UnplayableReason reason,
        ref AbstractModel? preventer,
        ref bool __result)
    {
        PackmasterCardModifiers.TryGet(__instance, out var state);
        bool gatedBlock = __instance is IGatedPlayCard gated && !gated.IsPlayAllowed();
        bool blockedByUs = gatedBlock
            || (state is not null && (state.IsLocked || PackmasterCardModifiers.IsUnplayableThisTurn(__instance)));

        if (state?.IsOccult == true)
        {
            if (!__result || blockedByUs)
            {
                state.PlayedViaOccult = true;
                reason = UnplayableReason.None;
                preventer = null;
                __result = true;
            }
            else
            {
                state.PlayedViaOccult = false;
            }
        }
        else if (blockedByUs)
        {
            reason |= UnplayableReason.BlockedByHook;
            __result = false;
        }
        else if (state?.IsRipTextHalf == true
            && !__result
            && (reason & ~(UnplayableReason.HasUnplayableKeyword | UnplayableReason.BlockedByCardLogic)) == UnplayableReason.None)
        {
            // Text halves of ripped cards are always playable for 0 Energy to Exhaust (even Status/Curse/Reflex).
            reason = UnplayableReason.None;
            preventer = null;
            __result = true;
        }
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.Title), MethodType.Getter)]
    [HarmonyPostfix]
    private static void TitlePostfix(CardModel __instance, ref string __result)
    {
        if (!PackmasterCardModifiers.TryGet(__instance, out var state) || state is null)
            return;

        if (state.BonusUpgradeCount > 0)
        {
            int total = __instance.CurrentUpgradeLevel + state.BonusUpgradeCount;
            string baseTitle = __result;
            int plusIdx = baseTitle.LastIndexOf('+');
            if (plusIdx > 0)
            {
                string suffix = baseTitle[(plusIdx + 1)..];
                if (suffix.Length == 0 || suffix.All(char.IsDigit))
                {
                    baseTitle = baseTitle[..plusIdx];
                }
            }
            __result = $"{baseTitle}+{total}";
        }

        if (state.IsRipTextHalf && !__result.EndsWith(" (Text)", StringComparison.Ordinal))
        {
            __result += " (Text)";
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyCardPlayResultLocation))]
    [HarmonyPostfix]
    private static void ModifyCardPlayResultLocationPostfix(
        ICombatState combatState,
        CardModel card,
        ref CardLocation __result)
    {
        PackmasterCardModifiers.TryGet(card, out var state);
        if (state is not null && state.IsOccult && state.PlayedViaOccult)
        {
            state.PlayedViaOccult = false;
            __result.pileType = PileType.Exhaust;
            return;
        }

        int persistMax = 0;
        if (card is IPersistCard persistCard)
            persistMax = Math.Max(persistMax, persistCard.PersistMaxPlays);
        if (state?.HasPersist == true)
            persistMax = Math.Max(persistMax, 2);

        if (persistMax >= 2
            && card.Type != CardType.Power
            && __result.pileType == PileType.Discard)
        {
            state ??= PackmasterCardModifiers.GetOrCreate(card);
            int round = combatState.RoundNumber;
            if (state.PersistTurnRound != round)
            {
                state.PersistTurnRound = round;
                state.PersistPlaysThisTurn = 0;
            }
            if (state.PersistPlaysThisTurn < persistMax - 1)
            {
                state.PersistPlaysThisTurn++;
                __result.pileType = PileType.Hand;
            }
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardExhausted))]
    [HarmonyPostfix]
    private static void AfterCardExhaustedPostfix(
        ICombatState combatState,
        PlayerChoiceContext choiceContext,
        CardModel card,
        ref Task __result)
    {
        if (PackmasterCardModifiers.TryGet(card, out var state) && state?.AbsorbedCard is { } absorbed)
        {
            state.AbsorbedCard = null;
            __result = ReturnAbsorbedCardAsync(__result, combatState, card.Owner, absorbed);
        }
    }

    private static async Task ReturnAbsorbedCardAsync(Task original, ICombatState combatState, Player? owner, CardModel absorbed)
    {
        await original;
        if (owner is null || !owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;
        var copy = combatState.CloneCard(absorbed);
        await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, owner);
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardPlayed))]
    [HarmonyPostfix]
    private static void AfterCardPlayedPostfix(
        ICombatState combatState,
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        ref Task __result)
    {
        if (!PackmasterCardModifiers.TryGet(cardPlay.Card, out var state) || state is null)
            return;

        bool hasWork = state.MakeGhostClawCount > 0
            || state.KillerQueenDamage > 0
            || state.BonusBlockOnPlay > 0
            || state.DrawCardsOnPlay > 0
            || state.ChannelFrostOnPlay > 0
            || state.ChannelLightningOnPlay > 0
            || state.GainCannonballOnPlay > 0
            || state.AbsorbedCard is not null
            || state.ReduceDebuffsOnPlay > 0
            || state.RollD6OnPlay > 0
            || state.EnergyNextTurnOnPlay > 0
            || state.TempStrengthOnPlay > 0
            || state.MutableDamage > 0
            || state.MutableBlock > 0
            || state.MutableTransmuteSelf;

        if (hasWork)
        {
            __result = RunCardPlayModifiersAsync(__result, combatState, choiceContext, cardPlay, state);
        }
    }

    private static async Task RunCardPlayModifiersAsync(
        Task original,
        ICombatState combatState,
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        CardModState state)
    {
        await original;
        var owner = cardPlay.Card.Owner;
        if (owner is null || !owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (state.KillerQueenDamage > 0)
        {
            var enemies = combatState.HittableEnemies.ToList();
            if (enemies.Count > 0)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    enemies,
                    state.KillerQueenDamage,
                    ValueProp.Unpowered,
                    dealer: owner.Creature,
                    cardSource: null,
                    cardPlay: null);
            }
        }

        for (int i = 0; i < state.MakeGhostClawCount; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding || !owner.Creature.IsAlive)
                break;
            var ghost = combatState.CreateCard<GhostClaw>(owner);
            await CardPileCmd.AddGeneratedCardToCombat(ghost, PileType.Hand, owner);
        }

        if (state.BonusBlockOnPlay > 0)
        {
            await CreatureCmd.GainBlock(owner.Creature, state.BonusBlockOnPlay, ValueProp.Unpowered, null);
        }

        if (state.DrawCardsOnPlay > 0)
        {
            await CardPileCmd.Draw(choiceContext, state.DrawCardsOnPlay, owner);
        }

        for (int i = 0; i < state.ChannelFrostOnPlay; i++)
        {
            await OrbCmd.Channel<FrostOrb>(choiceContext, owner);
        }

        for (int i = 0; i < state.ChannelLightningOnPlay; i++)
        {
            await OrbCmd.Channel<LightningOrb>(choiceContext, owner);
        }

        for (int i = 0; i < state.GainCannonballOnPlay; i++)
        {
            var cb = combatState.CreateCard<Cannonball>(owner);
            if (state.CannonballUpgraded)
            {
                CardCmd.Upgrade(cb);
            }
            await CardPileCmd.AddGeneratedCardToCombat(cb, PileType.Hand, owner);
        }

        if (state.ReduceDebuffsOnPlay > 0)
        {
            await PackmasterCardModifiers.ReduceDebuffsAsync(choiceContext, owner.Creature, state.ReduceDebuffsOnPlay);
        }

        if (state.RollD6OnPlay > 0)
        {
            await DiceHelper.RollDiceAsync(choiceContext, owner, 6, state.RollD6OnPlay);
        }

        if (state.EnergyNextTurnOnPlay > 0)
        {
            await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, owner.Creature, state.EnergyNextTurnOnPlay, owner.Creature, null);
        }

        if (state.TempStrengthOnPlay > 0)
        {
            await PowerCmd.Apply<FlexPotionPower>(choiceContext, owner.Creature, state.TempStrengthOnPlay, owner.Creature, null);
        }

        if (state.AbsorbedCard is { } absorbed && !CombatManager.Instance.IsOverOrEnding)
        {
            var copy = combatState.CloneCard(absorbed);
            copy.EnergyCost.SetThisTurnOrUntilPlayed(0);
            var target = cardPlay.Target is { IsAlive: true } ? cardPlay.Target : combatState.HittableEnemies.FirstOrDefault();
            await CardCmd.AutoPlay(choiceContext, copy, target, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
        }

        if (state.MutableBlock > 0)
        {
            await CreatureCmd.GainBlock(owner.Creature, state.MutableBlock, ValueProp.Move, null);
        }

        if (state.MutableDamage > 0 && !CombatManager.Instance.IsOverOrEnding)
        {
            var target = cardPlay.Target is { IsAlive: true } ? cardPlay.Target : combatState.HittableEnemies.FirstOrDefault();
            if (target is not null)
            {
                await CreatureCmd.Damage(choiceContext, [target], state.MutableDamage, ValueProp.Move, dealer: owner.Creature, cardSource: cardPlay.Card, cardPlay: cardPlay);
            }
        }

        if (state.MutableTransmuteSelf && !CombatManager.Instance.IsOverOrEnding && cardPlay.Card.Type != CardType.Power)
        {
            await TransmuteHelper.TransmuteCardAsync(choiceContext, owner, cardPlay.Card, PileType.Discard, removeOld: true);
        }
    }
}

[HarmonyPatch]
internal static class PackmasterCardModifierDescriptionPatch
{
    [HarmonyTargetMethod]
    private static MethodBase TargetMethod() =>
        typeof(CardModel)
            .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .First(m => m.Name == "GetDescriptionForPile" && m.GetParameters().Length == 3);

    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, ref string __result)
    {
        if (!PackmasterCardModifiers.TryGet(__instance, out var state) || state is null)
            return;

        if (state.IsRipTextHalf && !string.IsNullOrEmpty(__result))
        {
            __result = __result
                .Replace("[gold]Rippable[/gold].\n", string.Empty, StringComparison.Ordinal)
                .Replace("[gold]Rippable[/gold].", string.Empty, StringComparison.Ordinal)
                .TrimStart('\n');
        }

        var extraLines = PackmasterCardModifiers.BuildModifierDescriptionLines(state);
        if (extraLines.Count == 0)
            return;

        string suffix = string.Join("\n", extraLines.Select(l => $"[purple]{l}[/purple]"));
        __result = string.IsNullOrEmpty(__result) ? suffix : $"{__result}\n{suffix}";
    }
}
