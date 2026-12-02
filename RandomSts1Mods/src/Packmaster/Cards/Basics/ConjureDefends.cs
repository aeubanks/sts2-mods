using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using Packmaster.Core;

namespace Packmaster.Cards.Basics;

public sealed class ConjureDefends()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "conjure_defends";

    protected override bool HasEnergyCostX => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<PackmasterDefend>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int x = ResolveEnergyXValue();
        var defend = CombatState.CreateCard<PackmasterDefend>(Owner);
        if (x > 1)
        {
            PackmasterCardModifiers.SetExtraPlayCount(defend, x - 1);
        }
        await CardPileCmd.AddGeneratedCardToCombat(defend, PileType.Hand, Owner);

        int refund = Math.Min(1, cardPlay.Resources.EnergySpent);
        if (refund > 0)
        {
            await PlayerCmd.GainEnergy(refund, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}
