using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Cards.BardInspire;

public sealed class Shifting()
    : PackmasterCard(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "shifting";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        new BlockVar(12m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        for (int i = 0; i < 2; i++)
        {
            var attackChoice = CombatState.CreateCard<ShiftingAttack>(Owner);
            var blockChoice = CombatState.CreateCard<ShiftingBlock>(Owner);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(attackChoice);
                CardCmd.Upgrade(blockChoice);
            }

            var chosen = await CardSelectCmd.FromChooseACardScreen(
                choiceContext,
                [attackChoice, blockChoice],
                Owner,
                canSkip: false);

            if (chosen is ShiftingAttack)
            {
                if (cardPlay.Target is { IsAlive: true })
                {
                    await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                        .FromCard(this, cardPlay)
                        .Targeting(cardPlay.Target)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);
                }
            }
            else if (chosen is ShiftingBlock)
            {
                await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}

public sealed class ShiftingAttack()
    : PackmasterCard(0, CardType.Attack, CardRarity.Token, TargetType.None, showInCardLibrary: false)
{
    protected override string PortraitKey => "shifting";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move)
    ];

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class ShiftingBlock()
    : PackmasterCard(0, CardType.Skill, CardRarity.Token, TargetType.None, showInCardLibrary: false)
{
    protected override string PortraitKey => "shifting";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move)
    ];

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}
