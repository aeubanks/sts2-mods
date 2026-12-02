using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;

namespace Packmaster.Cards.Strikes;

public sealed class WorkersStrike()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "workers_strike";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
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

        var attacksInDraw = pcs.DrawPile.Cards.Where(c => c.Type == CardType.Attack).ToList();
        if (attacksInDraw.Count == 0)
            return;

        var picked = Owner.RunState.Rng.CombatCardSelection.NextItem(attacksInDraw);
        if (picked is null)
            return;

        bool isStrike = PackmasterCardModifiers.IsStrikeCard(picked);
        await CardPileCmd.Add(picked, PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);

        if (isStrike)
        {
            await PlayerCmd.GainEnergy(1m, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
