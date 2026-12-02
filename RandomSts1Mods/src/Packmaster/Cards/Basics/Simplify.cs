using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using Packmaster.Core;

namespace Packmaster.Cards.Basics;

public sealed class Simplify()
    : PackmasterCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "simplify";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Upgrades", 1m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        CardModel? found = pcs.DrawPile.Cards.FirstOrDefault(PackmasterCardModifiers.IsBasicCard)
            ?? pcs.DiscardPile.Cards.FirstOrDefault(PackmasterCardModifiers.IsBasicCard);

        if (found is null)
            return;

        await CardPileCmd.Add(found, PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);

        int times = DynamicVars["Upgrades"].IntValue;
        PackmasterCardModifiers.ForceUpgrade(found, times);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Upgrades"].UpgradeValueBy(1m);
    }
}
