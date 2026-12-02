using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Packmaster.Cards.Bellord;

public sealed class VoDo()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private bool _pickupTriggered;

    protected override string PortraitKey => "vo_do";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromCard<CurseOfTheBell>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, this);
        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, -2m, Owner.Creature, this);
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            var curse = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            await CardPileCmd.Add(curse, PileType.Deck);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Strength.UpgradeValueBy(1m);
    }
}
