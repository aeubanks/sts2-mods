using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using Packmaster.Character;

namespace Packmaster.Packs;

public static class PackHelper
{
    /// <summary>
    /// Matches vanilla AllForOne / Scrape filtering: true 0-cost playable cards only.
    /// Excludes X-cost cards, unplayable -1-cost Status/Curse cards (e.g. Infection, Dazed, Wound),
    /// and any non-Attack/Skill/Power cards.
    /// </summary>
    public static bool IsZeroCostPlayableCard(CardModel card) =>
        !card.EnergyCost.CostsX
        && card.EnergyCost.Canonical >= 0
        && card.EnergyCost.GetWithModifiers(CostModifiers.All) == 0
        && card.Type is CardType.Attack or CardType.Skill or CardType.Power;

    /// <summary>
    /// Permanently upgrades a card in the player's master Deck on Fatal, even when the Fatal hit
    /// killed the last enemy in combat (which sets <c>CombatManager.Instance.IsEnding = true</c>
    /// and would cause vanilla <c>CardCmd.Upgrade</c> to silently abort).
    /// </summary>
    public static void UpgradeDeckCardOnFatal(CardModel card)
    {
        if (!card.IsUpgradable)
            return;

        if (card.Pile?.Type == PileType.Deck)
        {
            card.Owner.RunState.CurrentMapPointHistoryEntry?
                .GetEntry(card.Owner.NetId)
                .UpgradedCards.Add(card.Id);
        }

        card.UpgradeInternal();
        card.FinalizeUpgradeInternal();

        if (LocalContext.IsMine(card) && card.Pile?.Type == PileType.Deck)
        {
            NRun.Instance?.GlobalUi.CardPreviewContainer?.AddChildSafely(NCardUpgradeVfx.Create(card));
        }
    }
    /// <summary>
    /// Returns all canonical Packmaster cards in a deterministic cross-platform order (ordinal by ModelId.Entry).
    /// Always use this instead of raw CardPool.AllCards before indexing with RNG in multiplayer.
    /// </summary>
    public static List<CardModel> GetSortedPackmasterCards() =>
        ModelDb.CardPool<PackmasterCardPool>().AllCards
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Returns all canonical cards in ModelDb in a deterministic cross-platform order (ordinal by ModelId.Entry).
    /// Always use this instead of raw ModelDb.AllCards before indexing with RNG in multiplayer.
    /// </summary>
    public static List<CardModel> GetSortedAllCards() =>
        ModelDb.AllCards
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal)
            .ToList();
    public static bool HasSynergy(CardModel card)
    {
        var hand = card.Owner?.PlayerCombatState?.Hand.Cards;
        if (hand is null)
            return false;

        var myPack = PackRegistry.GetForCard(card);
        PackDefinition? firstOtherPack = null;

        foreach (var other in hand)
        {
            if (ReferenceEquals(other, card))
                continue;

            var otherPack = PackRegistry.GetForCard(other);
            if (otherPack is null || ReferenceEquals(otherPack, myPack))
                continue;

            if (firstOtherPack is null)
                firstOtherPack = otherPack;
            else if (!ReferenceEquals(firstOtherPack, otherPack))
                return true;
        }

        return false;
    }

    public static async Task FetchDistinctFromDrawAsync<TKey>(
        Player owner,
        int count,
        Func<CardModel, TKey?> keySelector)
    {
        var drawPile = PileType.Draw.GetPile(owner);
        var candidates = drawPile.Cards
            .Where(c => keySelector(c) is not null)
            .ToList();

        var rng = owner.RunState.Rng.CombatCardSelection;
        var comparer = EqualityComparer<TKey?>.Default;

        for (int i = 0; i < count && candidates.Count > 0; i++)
        {
            candidates.RemoveAll(c => c.Pile != drawPile);
            if (candidates.Count == 0)
                break;

            var chosen = candidates[rng.NextInt(candidates.Count)];
            var chosenKey = keySelector(chosen);
            candidates.RemoveAll(c =>
            {
                var key = keySelector(c);
                return key is null || comparer.Equals(key, chosenKey);
            });

            await CardPileCmd.Add(chosen, PileType.Hand);
        }
    }
}
