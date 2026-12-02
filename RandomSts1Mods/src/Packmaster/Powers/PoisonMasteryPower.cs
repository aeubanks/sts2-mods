using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Powers;

public sealed class PoisonMasteryPower : PackmasterPower
{
    protected override string IconKey => "poison_mastery";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        // PoisonPower ticks with dealer == null, cardSource == null, ValueProp.Unblockable | ValueProp.Unpowered.
        if (Amount > 0
            && target is { IsEnemy: true }
            && dealer is null
            && cardSource is null
            && props.HasFlag(ValueProp.Unblockable)
            && props.HasFlag(ValueProp.Unpowered)
            && target.HasPower<PoisonPower>())
        {
            return 1m + Amount;
        }
        return 1m;
    }
}
