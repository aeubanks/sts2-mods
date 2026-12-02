using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace Packmaster.Core;

public sealed class PackmasterCombatTrackerState
{
    public readonly HashSet<CardModel> CreatedCardsThisCombat = new();
    public int CreatedCountThisCombat;
    public int CreatedTurnRound = -1;
    public int CreatedCountThisTurn;
    public int AmplifiedTurnRound = -1;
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
}
