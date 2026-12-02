using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Powers;

public sealed class StrikeOfGeniusPower : PackmasterPower
{
    private CardModel? _ignoredSourceCard;

    protected override string IconKey => "strike_of_genius";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public void MarkIgnoredSourceCard(CardModel card)
    {
        _ignoredSourceCard = card;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignoredSourceCard = null;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer != Owner
            || !props.IsPoweredAttack()
            || result.UnblockedDamage <= 0
            || Amount <= 0
            || ReferenceEquals(cardSource, _ignoredSourceCard))
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, result.UnblockedDamage, ValueProp.Unpowered, null);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || Amount <= 0)
            return;

        if (ReferenceEquals(cardPlay.Card, _ignoredSourceCard))
        {
            _ignoredSourceCard = null;
            return;
        }

        if (cardPlay.Card.Type == CardType.Attack)
        {
            await PowerCmd.Decrement(this);
        }
    }
}
