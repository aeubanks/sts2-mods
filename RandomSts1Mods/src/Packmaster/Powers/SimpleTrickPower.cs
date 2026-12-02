using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using Packmaster.Cards;

namespace Packmaster.Powers;

public sealed class SimpleTrickPower : PackmasterPower
{
    protected override string IconKey => "simple_trick";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || cardPlay.Card is not Cardistry || Amount <= 0)
            return;

        Flash();
        await PlayerCmd.GainEnergy(1m, cardPlay.Card.Owner);
        await PowerCmd.Decrement(this);
    }
}
