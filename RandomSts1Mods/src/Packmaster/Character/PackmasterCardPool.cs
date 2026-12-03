using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using Packmaster.Packs;

namespace Packmaster.Character;

public class PackmasterCardPool : CustomCardPoolModel
{
    private CardModel[]? _sortedAllCards;

    public override string Title => ThePackmaster.CharacterId;

    public override string BigEnergyIconPath => "res://Packmaster/images/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Packmaster/images/charui/text_energy.png";

    public override Color ShaderColor => ThePackmaster.CharacterColor;
    public override Color DeckEntryCardColor => ThePackmaster.CharacterColor;

    public override bool IsColorless => false;

    public override IEnumerable<CardModel> AllCards =>
        _sortedAllCards ??= base.AllCards
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal)
            .ToArray();

    protected override IEnumerable<CardModel> FilterThroughEpochs(UnlockState unlockState, IEnumerable<CardModel> cards)
    {
        var baseFiltered = base.FilterThroughEpochs(unlockState, cards)
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal);
        var activePacks = ResolveActivePackIds(unlockState);
        if (activePacks is null)
            return baseFiltered.ToList();

        return baseFiltered.Where(card =>
            PackRegistry.GetForCard(card) is { } pack
                ? activePacks.Contains(pack.Id)
                : card.Rarity is not (CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
        ).ToList();
    }

    private static IReadOnlySet<string>? ResolveActivePackIds(UnlockState unlockState)
    {
        var scoped = PackRunState.CurrentScopedPlayer;
        if (scoped is not null && scoped.Character is ThePackmaster)
            return PackRunState.GetActivePackIds(scoped);

        var runState = RunManager.Instance.DebugOnlyGetState();
        if (runState is not null)
        {
            Player? matched = null;
            int matches = 0;
            foreach (var p in runState.Players)
            {
                if (p.Character is ThePackmaster && ReferenceEquals(p.UnlockState, unlockState))
                {
                    matched = p;
                    matches++;
                }
            }
            if (matches == 1 && matched is not null)
                return PackRunState.GetActivePackIds(matched);
        }

        return PackRunState.GetActivePackIds(runState);
    }
}
