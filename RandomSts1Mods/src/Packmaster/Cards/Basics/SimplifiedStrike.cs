using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;

namespace Packmaster.Cards.Basics;

public sealed class SimplifiedStrike()
    : PackmasterCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override string PortraitKey => "simplified_strike";

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(0m),
        new ExtraDamageVar(3m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) => GetBasicCardsPlayedThisCombat(card.Owner))
    ];

    private static int GetBasicCardsPlayedThisCombat(Player? owner)
    {
        if (owner is null || !CombatManager.Instance.IsInProgress)
            return 0;

        return CombatManager.Instance.History.CardPlaysFinished
            .Count(e => e.CardPlay.Card.Owner == owner && PackmasterCardModifiers.IsBasicCard(e.CardPlay.Card));
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (IsUpgraded
            && player == Owner
            && combatState.RoundNumber == 1
            && Pile?.Type == PileType.Draw)
        {
            // Unnate: place at bottom of Draw Pile before Turn 1 hand draw.
            await CardPileCmd.Add(this, PileType.Draw, CardPilePosition.Bottom, skipVisuals: true);
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        // Upgraded version is Unnate (starts at the bottom of your Draw Pile).
    }
}
