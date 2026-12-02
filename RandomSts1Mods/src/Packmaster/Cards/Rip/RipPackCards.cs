using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Rip;

// 1. Art Attack — 1 (-1) E Rare Attack: Rippable. Deal 12 dmg. Adds Art Card causing target to lose 12 HP.
public sealed class ArtAttack : PackmasterCard, IRipCard
{
    public ArtAttack() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            await RipHelper.RipCardAsync(choiceContext, CombatState, Owner, this, isArtAttack: true);
        }
    }

    public Task OnRippedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 2. Divided Fury — 1E Uncommon Power: (Innate.) Start of turn, make 1 card in hand Rippable.
public sealed class DividedFury : PackmasterCard
{
    public DividedFury() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DividedFuryPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 3. Flimsy Bash — 2E Common Attack: Rippable. Deal 8 (+2) dmg. Apply 2 (+1) Vulnerable.
public sealed class FlimsyBash : PackmasterCard, IRipCard
{
    public FlimsyBash() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new PowerVar<VulnerablePower>(2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }

        if (CombatState is not null)
        {
            await RipHelper.RipCardAsync(choiceContext, CombatState, Owner, this);
        }
    }

    public Task OnRippedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}

// 4. Fragile Shrug — 1E Common Skill: Rippable. Gain 6 (+3) Block. Draw 1 card. When ripped, draw 1 card.
public sealed class FragileShrug : PackmasterCard, IRipCard
{
    public FragileShrug() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (CombatState is not null)
        {
            await RipHelper.RipCardAsync(choiceContext, CombatState, Owner, this);
        }
    }

    public async Task OnRippedAsync(PlayerChoiceContext choiceContext)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 5. Hazardous Strike — 3E Uncommon Attack: Rippable. Deal 18 (+8) dmg. When ripped, Exhaust 2 random cards.
public sealed class HazardousStrike : PackmasterCard, IRipCard
{
    public HazardousStrike() : base(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(18m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            await RipHelper.RipCardAsync(choiceContext, CombatState, Owner, this);
        }
    }

    public async Task OnRippedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        for (int i = 0; i < 2; i++)
        {
            var hand = pcs.Hand.Cards.Where(c => c != this).ToList();
            if (hand.Count == 0)
                break;
            var pick = hand[Owner.RunState.Rng.CombatCardSelection.NextInt(hand.Count)];
            await CardCmd.Exhaust(choiceContext, pick);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(8m);
}

// 6. Inspiration (RipInspiration) — 1E Uncommon Skill: Draw cards equal to Art & Status cards in Exhaust pile. Exhaust (removed on upgrade).
public sealed class RipInspiration : PackmasterCard
{
    public RipInspiration() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        int count = pcs.ExhaustPile.Cards.Count(RipHelper.IsArtOrStatus);
        if (count > 0)
        {
            await CardPileCmd.Draw(choiceContext, count, Owner);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 7. Left Brain — 0E Rare Skill: Exhaust ALL your Art and Status cards (Hand/Draw/Discard). Gain 1 Strength for each.
public sealed class LeftBrain : PackmasterCard
{
    public LeftBrain() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var targets = pcs.Hand.Cards
            .Concat(pcs.DrawPile.Cards)
            .Concat(pcs.DiscardPile.Cards)
            .Where(RipHelper.IsArtOrStatus)
            .ToList();

        int exhausted = 0;
        foreach (var card in targets)
        {
            await CardCmd.Exhaust(choiceContext, card);
            exhausted++;
        }

        if (exhausted > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, exhausted, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 8. Surprise Pack — 1E Rare Skill: Rippable. Draw 3 cards. When ripped, gain 1 (+1) Energy.
public sealed class SurprisePack : PackmasterCard, IRipCard
{
    public SurprisePack() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3),
        new EnergyVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (CombatState is not null)
        {
            await RipHelper.RipCardAsync(choiceContext, CombatState, Owner, this);
        }
    }

    public async Task OnRippedAsync(PlayerChoiceContext choiceContext)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

// 9. Total Weakness — 2E Uncommon Skill: Rippable. Gain 6 (+2) Block. Apply 2 (+1) Weak to ALL enemies.
public sealed class TotalWeakness : PackmasterCard, IRipCard
{
    public TotalWeakness() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new PowerVar<WeakPower>(2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is not null)
        {
            foreach (var e in CombatState.HittableEnemies.ToList())
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, e, DynamicVars.Weak.BaseValue, Owner.Creature, this);
            }
            await RipHelper.RipCardAsync(choiceContext, CombatState, Owner, this);
        }
    }

    public Task OnRippedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Weak.UpgradeValueBy(1m);
    }
}

// 10. Vicious Cycle — 1E Uncommon Attack: Rippable. Deal 6 (+2) dmg, plus an extra hit per card ripped this turn.
public sealed class ViciousCycle : PackmasterCard, IRipCard
{
    public ViciousCycle() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hits = 1 + PackmasterCombatTrackers.GetCardsRippedThisTurn(Owner);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            await RipHelper.RipCardAsync(choiceContext, CombatState, Owner, this);
        }
    }

    public Task OnRippedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// Token 1: Rip Art Card — 0E Token Skill: Ethereal. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class RipArtCard : PackmasterCard, IRipArtCard
{
    public RipArtCard() : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
    protected override void OnUpgrade() { }
}

// Token 2: Art Attack Art Card — 0E Token Skill: Ethereal. Target loses 12 HP. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class ArtAttackArtCard : PackmasterCard, IRipArtCard
{
    public ArtAttackArtCard() : base(0, CardType.Skill, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("HpLoss", 12m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.Damage(
            choiceContext,
            [cardPlay.Target],
            DynamicVars["HpLoss"].BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: this,
            cardPlay: cardPlay);
    }

    protected override void OnUpgrade() { }
}
