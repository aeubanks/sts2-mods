using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Orbs;

// ============================================================================
// Content Creator Pack: Wanderbot Orb
// ============================================================================
public sealed class WanderbotOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.25f, 0.55f, 0.75f);
    public override decimal PassiveVal => ModifyOrbValue(4m);
    public override decimal EvokeVal => ModifyOrbValue(4m);

    public override async Task BeforeTurnEndOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        var front = target is { IsAlive: true } ? target : CombatState.HittableEnemies.FirstOrDefault();
        if (front is null)
            return;

        ActivatePassive();
        if (PassiveVal > 0m)
        {
            await CreatureCmd.Damage(
                choiceContext,
                [front],
                PassiveVal,
                ValueProp.Unpowered,
                dealer: Owner.Creature,
                cardSource: null,
                cardPlay: null);
        }
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var front = CombatState.HittableEnemies.FirstOrDefault();
        if (front is not null)
        {
            ActivateEvoke([front]);
            if (EvokeVal > 0m)
            {
                await CreatureCmd.Damage(
                    playerChoiceContext,
                    [front],
                    EvokeVal,
                    ValueProp.Unpowered,
                    dealer: Owner.Creature,
                    cardSource: null,
                    cardPlay: null);
            }
        }
        else
        {
            ActivateEvoke([]);
        }

        await CardPileCmd.Draw(playerChoiceContext, 1m, Owner);
        return front is not null ? [front] : Array.Empty<Creature>();
    }
}
