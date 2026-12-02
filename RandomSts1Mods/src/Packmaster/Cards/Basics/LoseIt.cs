using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Packmaster.Cards.Basics;

public sealed class LoseIt()
    : PackmasterCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override string PortraitKey => "lose_it";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ExtraDraw", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Rummage>(IsUpgraded)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null || Owner.PlayerCombatState is not { } pcs)
            return;

        int bonus = DynamicVars["ExtraDraw"].IntValue;
        foreach (var existing in pcs.Hand.Cards.Concat(pcs.DrawPile.Cards).Concat(pcs.DiscardPile.Cards).OfType<Rummage>())
        {
            existing.DynamicVars.Cards.BaseValue += bonus;
        }

        var rummage = CombatState.CreateCard<Rummage>(Owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(rummage);
        }
        rummage.DynamicVars.Cards.BaseValue += bonus;
        await CardPileCmd.AddGeneratedCardToCombat(rummage, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        // Upgraded version generates an upgraded Rummage+.
    }
}
