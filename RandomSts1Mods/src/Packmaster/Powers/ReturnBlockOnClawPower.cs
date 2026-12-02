using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;

namespace Packmaster.Powers;

public sealed class ReturnBlockOnClawPower : PackmasterPower
{
    protected override string IconKey => "return_block_on_claw";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (target != Owner
            || dealer is not { IsPlayer: true }
            || !props.IsPoweredAttack()
            || cardSource is null
            || !PackmasterCardModifiers.IsClawCard(cardSource)
            || Amount <= 0)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(dealer, Amount, ValueProp.Unpowered, null);
    }
}
