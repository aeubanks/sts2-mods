using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using Packmaster.Character;

namespace Packmaster.Packs;

public static class PackHelper
{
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
