using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;

namespace Packmaster.Powers;

public sealed class OckhamsPower : PackmasterPower
{
    protected override string IconKey => "ockhams_razor";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || !PackmasterCardModifiers.IsBasicCard(cardPlay.Card))
            return;

        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count == 0)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            enemies,
            Amount,
            ValueProp.Unpowered,
            dealer: Owner,
            cardSource: null,
            cardPlay: null);
    }
}
