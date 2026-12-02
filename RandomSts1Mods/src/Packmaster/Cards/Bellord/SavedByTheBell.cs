using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Packmaster.Cards.Bellord;

public sealed class SavedByTheBell()
    : PackmasterCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private bool _pickupTriggered;

    protected override string PortraitKey => "saved_by_the_bell";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<IntangiblePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<IntangiblePower>(),
        HoverTipFactory.FromCard<CurseOfTheBell>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<IntangiblePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["IntangiblePower"].BaseValue,
            Owner.Creature,
            this);
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            var curse1 = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            var curse2 = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            await CardPileCmd.Add([curse1, curse2], PileType.Deck);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
