using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;

namespace Packmaster.Cards.Claw;

public sealed class ClawForOne()
    : PackmasterCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy), IClawCard
{
    protected override string PortraitKey => "claw_for_one";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var clawsInDiscard = pcs.DiscardPile.Cards
            .Where(c => c != this && PackmasterCardModifiers.IsClawCard(c))
            .ToList();

        foreach (var claw in clawsInDiscard)
        {
            if (pcs.Hand.Cards.Count >= 10)
                break;
            await CardPileCmd.Add(claw, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
