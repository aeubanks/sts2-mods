using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Powers;

public sealed class RuinPower : PackmasterPower
{
    private bool _triggered;

    protected override string IconKey => "ruin";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggered = false;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (target != Owner
            || _triggered
            || Amount <= 0
            || !props.IsPoweredAttack()
            || result.TotalDamage <= 0)
        {
            return;
        }

        _triggered = true;
        int stacks = Amount;
        int powerCount = Owner.Powers.Count;
        int hpLoss = stacks * powerCount;

        Flash();
        await PowerCmd.Remove(this);
        if (hpLoss > 0 && Owner.IsAlive)
        {
            await CreatureCmd.Damage(
                choiceContext,
                Owner,
                hpLoss,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: dealer ?? Owner,
                cardSource: null,
                cardPlay: null);
        }
    }
}
