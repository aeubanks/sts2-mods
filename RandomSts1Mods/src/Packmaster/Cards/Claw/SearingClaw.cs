using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;

namespace Packmaster.Cards.Claw;

public sealed class SearingClaw()
    : PackmasterCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy), IClawCard
{
    protected override string PortraitKey => "searing_claw";

    public override int MaxUpgradeLevel => 99;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new IntVar("Sharpen", 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        PackmasterCardModifiers.SharpenClaws(Owner, DynamicVars["Sharpen"].IntValue);
    }

    protected override void OnUpgrade()
    {
        // CurrentUpgradeLevel has already been incremented to 1, 2, 3... when OnUpgrade runs.
        int prevUpgrades = Math.Max(0, CurrentUpgradeLevel - 1);
        DynamicVars.Damage.UpgradeValueBy(2 + prevUpgrades);
        DynamicVars["Sharpen"].UpgradeValueBy(1 + prevUpgrades / 2);
    }
}
