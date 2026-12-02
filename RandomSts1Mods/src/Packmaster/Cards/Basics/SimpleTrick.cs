using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using Packmaster.Powers;

namespace Packmaster.Cards.Basics;

public sealed class SimpleTrick()
    : PackmasterCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "simple_trick";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SimpleTrickPower>(2m),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Cardistry>(IsUpgraded),
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var cardistry = CombatState.CreateCard<Cardistry>(Owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(cardistry);
        }
        await CardPileCmd.AddGeneratedCardToCombat(cardistry, PileType.Hand, Owner);

        await PowerCmd.Apply<SimpleTrickPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["SimpleTrickPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["SimpleTrickPower"].UpgradeValueBy(1m);
    }
}
