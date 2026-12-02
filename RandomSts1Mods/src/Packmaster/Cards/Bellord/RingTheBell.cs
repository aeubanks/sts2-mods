using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Cards.Bellord;

public sealed class RingTheBell()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    private bool _pickupTriggered;

    protected override string PortraitKey => "ring_the_bell";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HpLoss", 13m),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<CurseOfTheBell>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            var enemies = CombatState.HittableEnemies.ToList();
            if (enemies.Count > 0)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    enemies,
                    DynamicVars["HpLoss"].BaseValue,
                    ValueProp.Unblockable | ValueProp.Unpowered,
                    dealer: Owner.Creature,
                    cardSource: this,
                    cardPlay: cardPlay);
            }
        }

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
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
        DynamicVars["HpLoss"].UpgradeValueBy(4m);
    }
}
