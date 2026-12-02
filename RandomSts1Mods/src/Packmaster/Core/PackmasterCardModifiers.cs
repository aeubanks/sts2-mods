using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using Packmaster.Cards.Basics;
using Packmaster.Cards.Claw;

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
}

public static class PackmasterCardModifiers
{
    private static readonly ConditionalWeakTable<CardModel, CardModState> States = new();

    private static readonly FieldInfo? CurrentUpgradeLevelField =
        typeof(CardModel).GetField("_currentUpgradeLevel", BindingFlags.Instance | BindingFlags.NonPublic);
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

    /// <summary>
    /// Upgrades a card <paramref name="times"/> times, even beyond <see cref="CardModel.MaxUpgradeLevel"/>
    /// (for Simplify, BasicHit, BlacksmithsPack SuperUpgrade, etc.).
    /// </summary>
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
            else if (CurrentUpgradeLevelField is not null && OnUpgradeMethod is not null)
            {
                int current = (int)(CurrentUpgradeLevelField.GetValue(card) ?? 0);
                CurrentUpgradeLevelField.SetValue(card, current + 1);
                IsUpgradingField?.SetValue(card, true);
                try
                {
                    OnUpgradeMethod.Invoke(card, null);
                }
                finally
                {
                    IsUpgradingField?.SetValue(card, false);
                }

                card.DynamicVars.RecalculateForUpgradeOrEnchant();
                card.FinalizeUpgradeInternal();
            }
        }
    }

    public static void SharpenClaws(Player owner, int amount)
    {
        if (amount <= 0 || owner.PlayerCombatState is not { } pcs)
            return;

        // Matches StS 1 AbstractClawCard.ClawUp: buffs all Claw attacks in hand, draw, and discard.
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
        int extra = PackmasterCardModifiers.GetExtraPlayCount(card);
        if (extra > 0)
        {
            __result += extra;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardPlayed))]
    [HarmonyPostfix]
    private static void AfterCardPlayedPostfix(
        ICombatState combatState,
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        ref Task __result)
    {
        int ghostCount = PackmasterCardModifiers.GetMakeGhostClawCount(cardPlay.Card);
        int killerQueenDmg = PackmasterCardModifiers.GetKillerQueenDamage(cardPlay.Card);
        if (ghostCount > 0 || killerQueenDmg > 0)
        {
            __result = RunCardPlayModifiersAsync(__result, combatState, choiceContext, cardPlay.Card.Owner, ghostCount, killerQueenDmg);
        }
    }

    private static async Task RunCardPlayModifiersAsync(
        Task original,
        ICombatState combatState,
        PlayerChoiceContext choiceContext,
        Player? owner,
        int ghostCount,
        int killerQueenDmg)
    {
        await original;
        if (owner is null || !owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (killerQueenDmg > 0)
        {
            var enemies = combatState.HittableEnemies.ToList();
            if (enemies.Count > 0)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    enemies,
                    killerQueenDmg,
                    MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered,
                    dealer: owner.Creature,
                    cardSource: null,
                    cardPlay: null);
            }
        }

        for (int i = 0; i < ghostCount; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding || !owner.Creature.IsAlive)
                break;
            var ghost = combatState.CreateCard<GhostClaw>(owner);
            await CardPileCmd.AddGeneratedCardToCombat(ghost, PileType.Hand, owner);
        }
    }
}
