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

namespace Packmaster.Core;

public interface IMegaEtherealCard
{
}

public interface IPersistCard
{
    int PersistMaxPlays { get; }
}

public interface IGatedPlayCard
{
    bool IsPlayAllowed();
}

public sealed class PackmasterCombatTrackerState
{
    public readonly HashSet<CardModel> CreatedCardsThisCombat = new();
    public int CreatedCountThisCombat;
    public int CreatedTurnRound = -1;
    public int CreatedCountThisTurn;
    public int AmplifiedTurnRound = -1;
    public int DrawnTurnRound = -1;
    public int DrawnCountThisTurn;
    public int DiscardedTurnRound = -1;
    public int DiscardedCountThisTurn;
    public int RippedTurnRound = -1;
    public int RippedCountThisTurn;
    public CardModel? LastForeignCardPlayed;
    public CardType? LastCardPlayedType;
    public int LastCardPlayedCost = -1;
}

public static class PackmasterCombatTrackers
{
    private static readonly ConditionalWeakTable<PlayerCombatState, PackmasterCombatTrackerState> States = new();

    private static PackmasterCombatTrackerState? GetState(Player? player) =>
        player?.PlayerCombatState is { } pcs ? States.GetOrCreateValue(pcs) : null;

    public static void RecordCardCreated(Player? player, CardModel card, ICombatState? combatState = null)
    {
        var state = GetState(player);
        if (state is null)
            return;

        if (state.CreatedCardsThisCombat.Add(card))
        {
            state.CreatedCountThisCombat++;
        }

        int round = combatState?.RoundNumber ?? player?.Creature.CombatState?.RoundNumber ?? 0;
        if (state.CreatedTurnRound != round)
        {
            state.CreatedTurnRound = round;
            state.CreatedCountThisTurn = 0;
        }
        state.CreatedCountThisTurn++;
    }

    public static void RecordCardDrawn(Player? player, ICombatState? combatState = null)
    {
        var state = GetState(player);
        if (state is null)
            return;
        int round = combatState?.RoundNumber ?? player?.Creature.CombatState?.RoundNumber ?? 0;
        if (state.DrawnTurnRound != round)
        {
            state.DrawnTurnRound = round;
            state.DrawnCountThisTurn = 0;
        }
        state.DrawnCountThisTurn++;
    }

    public static int GetCardsDrawnThisTurn(Player? player)
    {
        var state = GetState(player);
        if (state is null)
            return 0;
        int round = player?.Creature.CombatState?.RoundNumber ?? 0;
        return state.DrawnTurnRound == round ? state.DrawnCountThisTurn : 0;
    }

    public static void RecordCardDiscarded(Player? player, ICombatState? combatState = null)
    {
        var state = GetState(player);
        if (state is null)
            return;
        int round = combatState?.RoundNumber ?? player?.Creature.CombatState?.RoundNumber ?? 0;
        if (state.DiscardedTurnRound != round)
        {
            state.DiscardedTurnRound = round;
            state.DiscardedCountThisTurn = 0;
        }
        state.DiscardedCountThisTurn++;
    }

    public static bool HasDiscardedThisTurn(Player? player)
    {
        var state = GetState(player);
        if (state is null)
            return false;
        int round = player?.Creature.CombatState?.RoundNumber ?? 0;
        return state.DiscardedTurnRound == round && state.DiscardedCountThisTurn > 0;
    }

    public static void RecordCardRipped(Player? player, ICombatState? combatState = null)
    {
        var state = GetState(player);
        if (state is null)
            return;
        int round = combatState?.RoundNumber ?? player?.Creature.CombatState?.RoundNumber ?? 0;
        if (state.RippedTurnRound != round)
        {
            state.RippedTurnRound = round;
            state.RippedCountThisTurn = 0;
        }
        state.RippedCountThisTurn++;
    }

    public static int GetCardsRippedThisTurn(Player? player)
    {
        var state = GetState(player);
        if (state is null)
            return 0;
        int round = player?.Creature.CombatState?.RoundNumber ?? 0;
        return state.RippedTurnRound == round ? state.RippedCountThisTurn : 0;
    }

    public static void RecordCardPlayed(Player? player, CardModel card, bool isForeign)
    {
        var state = GetState(player);
        if (state is null)
            return;
        state.LastCardPlayedType = card.Type;
        state.LastCardPlayedCost = card.EnergyCost.CostsX ? -1 : card.EnergyCost.Canonical;
        if (isForeign)
        {
            state.LastForeignCardPlayed = card;
        }
    }

    public static CardModel? GetLastForeignCardPlayed(Player? player) =>
        GetState(player)?.LastForeignCardPlayed;

    public static (CardType? Type, int Cost) GetLastCardPlayedInfo(Player? player) =>
        GetState(player) is { } s ? (s.LastCardPlayedType, s.LastCardPlayedCost) : (null, -1);

    public static bool IsCreatedCard(Player? player, CardModel card) =>
        GetState(player)?.CreatedCardsThisCombat.Contains(card) == true;

    public static int CountCreatedCardsThisCombat(Player? player) =>
        GetState(player)?.CreatedCountThisCombat ?? 0;

    public static bool HasCreatedCardThisTurn(Player? player)
    {
        var state = GetState(player);
        if (state is null)
            return false;
        int round = player?.Creature.CombatState?.RoundNumber ?? 0;
        return state.CreatedTurnRound == round && state.CreatedCountThisTurn > 0;
    }

    public static void RecordAmplified(Player? player)
    {
        var state = GetState(player);
        if (state is null)
            return;
        int round = player?.Creature.CombatState?.RoundNumber ?? 0;
        state.AmplifiedTurnRound = round;
    }

    public static bool HasAmplifiedThisTurn(Player? player)
    {
        var state = GetState(player);
        if (state is null)
            return false;
        int round = player?.Creature.CombatState?.RoundNumber ?? 0;
        return state.AmplifiedTurnRound == round;
    }
}

[HarmonyPatch]
internal static class PackmasterCombatTrackerPatches
{
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardGeneratedForCombat))]
    [HarmonyPostfix]
    private static void AfterCardGeneratedForCombatPostfix(
        ICombatState combatState,
        CardModel card,
        Player? creator)
    {
        var owner = creator ?? card.Owner;
        if (owner is not null)
        {
            PackmasterCombatTrackers.RecordCardCreated(owner, card, combatState);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardDrawn))]
    [HarmonyPostfix]
    private static void AfterCardDrawnPostfix(
        ICombatState combatState,
        CardModel card)
    {
        if (card.Owner is not null)
        {
            PackmasterCombatTrackers.RecordCardDrawn(card.Owner, combatState);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardDiscarded))]
    [HarmonyPostfix]
    private static void AfterCardDiscardedPostfix(
        ICombatState combatState,
        CardModel card)
    {
        if (card.Owner is not null)
        {
            PackmasterCombatTrackers.RecordCardDiscarded(card.Owner, combatState);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardPlayed))]
    [HarmonyPostfix]
    private static void AfterCardPlayedTrackerPostfix(
        ICombatState combatState,
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        ref Task __result)
    {
        var owner = cardPlay.Card.Owner;
        if (owner is null)
            return;

        bool isForeign = Packmaster.Powers.PixieHelper.IsForeign(cardPlay.Card, owner);
        PackmasterCombatTrackers.RecordCardPlayed(owner, cardPlay.Card, isForeign);

        if (PackmasterCardModifiers.IsRippable(cardPlay.Card) && cardPlay.Card is not Packmaster.Powers.IRipCard)
        {
            __result = RipAfterPlayAsync(__result, combatState, choiceContext, owner, cardPlay.Card);
        }
    }

    private static async Task RipAfterPlayAsync(
        Task original,
        ICombatState combatState,
        PlayerChoiceContext choiceContext,
        Player owner,
        CardModel card)
    {
        await original;
        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await Packmaster.Powers.RipHelper.RipCardAsync(choiceContext, combatState, owner, card);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterPlayerTurnStart))]
    [HarmonyPostfix]
    private static void AfterPlayerTurnStartPostfix(
        Player player,
        ref Task __result)
    {
        if (player.PlayerCombatState is { } pcs)
        {
            int oilCount = pcs.ExhaustPile.Cards.Count(c => c is Packmaster.Cards.Anomaly.MidnightOil);
            if (oilCount > 0)
            {
                __result = GrantMidnightOilEnergyAsync(__result, player, oilCount);
            }
        }
    }

    private static async Task GrantMidnightOilEnergyAsync(Task original, Player player, int count)
    {
        await original;
        if (player.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PlayerCmd.GainEnergy(count, player);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterSideTurnEnd))]
    [HarmonyPostfix]
    private static void AfterSideTurnEndPostfix(
        ICombatState combatState,
        CombatSide side,
        ref Task __result)
    {
        if (side != CombatSide.Player)
            return;

        __result = ExhaustMegaEtherealCardsAsync(__result, combatState);
    }

    private static async Task ExhaustMegaEtherealCardsAsync(Task original, ICombatState combatState)
    {
        await original;
        if (CombatManager.Instance.IsOverOrEnding)
            return;

        foreach (var player in combatState.Players)
        {
            if (player.PlayerCombatState is not { } pcs)
                continue;

            var megaCards = pcs.Hand.Cards
                .Concat(pcs.DrawPile.Cards)
                .Concat(pcs.DiscardPile.Cards)
                .Where(c => c is IMegaEtherealCard)
                .ToList();

            foreach (var card in megaCards)
            {
                await CardCmd.Exhaust(new BlockingPlayerChoiceContext(), card, causedByEthereal: true);
            }

            foreach (var handCard in pcs.Hand.Cards)
            {
                if (PackmasterCardModifiers.TryGet(handCard, out var mod) && mod is { OnFireCount: > 0 })
                {
                    mod.OnFireCount++;
                }
            }
        }
    }
}
