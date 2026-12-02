using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;

namespace Packmaster.Cards.RingOfPain;

public abstract class RingOfPainEvolveCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : PackmasterCard(cost, type, rarity, target)
{
    public const int MaxEvolveLevel = 3;
    public override int MaxUpgradeLevel => MaxEvolveLevel;
    protected bool IsFullyEvolved => CurrentUpgradeLevel >= MaxEvolveLevel;

    protected void TryEvolveInHand()
    {
        if (Pile?.Type == PileType.Hand && CurrentUpgradeLevel < MaxEvolveLevel)
        {
            CardCmd.Upgrade(this);
        }
    }
}

// 1. Hound (Rot Hound) — 0E Common Attack All: Deal 4 (+1/lvl) dmg to ALL. Evolves on Attack play; at +3 applies 1 Weak to ALL.
public sealed class Hound : RingOfPainEvolveCard
{
    public Hound() : base(0, CardType.Attack, CardRarity.Common, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        new PowerVar<WeakPower>(1m),
    ];

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card != this && cardPlay.Card.Owner == Owner && cardPlay.Card.Type == CardType.Attack)
        {
            TryEvolveInHand();
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (IsFullyEvolved)
        {
            foreach (var e in CombatState.HittableEnemies.ToList())
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, e, DynamicVars.Weak.BaseValue, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1m);
}

// 2. RingSlime (Viscid One) — 1E Common Skill: Apply 4 (+1/lvl) Poison. Evolves when you apply a debuff; at +3 enemy loses HP equal to Poison.
public sealed class RingSlime : RingOfPainEvolveCard
{
    public RingSlime() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<PoisonPower>(4m)];

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (applier == Owner.Creature && power.Type == PowerType.Debuff && amount > 0m && cardSource != this)
        {
            TryEvolveInHand();
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
        if (IsFullyEvolved && cardPlay.Target.IsAlive)
        {
            int poison = cardPlay.Target.GetPowerAmount<PoisonPower>();
            if (poison > 0)
            {
                await CreatureCmd.Damage(choiceContext, [cardPlay.Target], poison, ValueProp.Unblockable | ValueProp.Unpowered, dealer: Owner.Creature, cardSource: this, cardPlay: cardPlay);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Poison.UpgradeValueBy(1m);
}

// 3. Fright (Skittering Fright) — 1E Common Attack: Deal 9 (+2) dmg. If enemy intends to attack, draw 2 (+1) cards.
public sealed class Fright : PackmasterCard
{
    public Fright() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new CardsVar(2),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool intendsAttack = cardPlay.Target.Monster?.NextMove?.Intents
            .Any(i => i is MegaCrit.Sts2.Core.MonsterMoves.Intents.AttackIntent) == true;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (intendsAttack)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

// 4. Shackles — 2E Uncommon Skill: Retain. Gain 10 (+3/+3/+4) Block. Evolves on playing a 2+ cost card; at +3 gains 1 Blur.
public sealed class Shackles : RingOfPainEvolveCard
{
    public Shackles() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(10m, ValueProp.Move)];

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card != this && cardPlay.Card.Owner == Owner && cardPlay.Card.EnergyCost.GetResolved() >= 2)
        {
            TryEvolveInHand();
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (IsFullyEvolved)
        {
            await PowerCmd.Apply<BlurPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() =>
        DynamicVars.Block.UpgradeValueBy(CurrentUpgradeLevel >= MaxEvolveLevel ? 4m : 3m);
}

// 5. Ice Beast — 3E Uncommon Attack: Gain 14 (+3/+3) Block, Deal 10 (+10 at +3) dmg. Evolves on gaining Block; at +3 Channels 1 Frost.
public sealed class IceBeast : RingOfPainEvolveCard
{
    public IceBeast() : base(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(14m, ValueProp.Move),
        new DamageVar(10m, ValueProp.Move),
    ];

    public override Task AfterBlockGained(Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (creature == Owner.Creature && amount > 0m && cardSource != this)
        {
            TryEvolveInHand();
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (IsFullyEvolved)
        {
            await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        if (CurrentUpgradeLevel >= MaxEvolveLevel)
        {
            DynamicVars.Damage.UpgradeValueBy(10m);
        }
        else
        {
            DynamicVars.Block.UpgradeValueBy(3m);
        }
    }
}

// 6. Loombird (Crooked Loombird) — 1E Uncommon Attack: Deal 8 (+1) dmg. Apply 3 (+1) Rend.
public sealed class Loombird : PackmasterCard
{
    public Loombird() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar("RendAmt", 3m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<RendPower>(choiceContext, cardPlay.Target, DynamicVars["RendAmt"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars["RendAmt"].UpgradeValueBy(1m);
    }
}

// 7. Hollower — 0E Uncommon Skill: Exhaust 1 random (chosen if+) card in hand. If you do, put 1 card from Discard into Hand.
public sealed class Hollower : PackmasterCard
{
    public Hollower() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        CardModel? toExhaust;
        if (IsUpgraded)
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1);
            toExhaust = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        }
        else
        {
            toExhaust = pcs.Hand.Cards[Owner.RunState.Rng.CombatCardSelection.NextInt(pcs.Hand.Cards.Count)];
        }

        if (toExhaust is null)
            return;

        await CardCmd.Exhaust(choiceContext, toExhaust);

        if (pcs.DiscardPile.Cards.Count > 0)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
            var picked = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DiscardPile.Cards.ToList(), Owner, prefs)).FirstOrDefault();
            if (picked is not null)
            {
                await CardPileCmd.Add(picked, PileType.Hand);
            }
        }
    }

    protected override void OnUpgrade() { }
}

// 8. Owl — 3E Rare Attack: Deal 24 (+4/lvl) dmg. Apply 2 Vulnerable. Evolves on Exhaust; at +3 applies Rend equal to half unblocked dmg dealt.
public sealed class Owl : RingOfPainEvolveCard
{
    public Owl() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(24m, ValueProp.Move),
        new PowerVar<VulnerablePower>(2m),
    ];

    public override Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner == Owner && card != this)
        {
            TryEvolveInHand();
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            if (IsFullyEvolved)
            {
                int unblocked = attack.Results.SelectMany(r => r).Sum(r => r.UnblockedDamage);
                int rend = unblocked / 2;
                if (rend > 0)
                {
                    await PowerCmd.Apply<RendPower>(choiceContext, cardPlay.Target, rend, Owner.Creature, this);
                }
            }
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 9. Vision — 1E Rare Skill: Put 1 (+1) card from Draw into Hand. Retain your hand this turn. Exhaust.
public sealed class Vision : PackmasterCard
{
    public Vision() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is { } pcs && pcs.DrawPile.Cards.Count > 0)
        {
            int count = Math.Min(DynamicVars.Cards.IntValue, pcs.DrawPile.Cards.Count);
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), count);
            var picked = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DrawPile.Cards.ToList(), Owner, prefs)).ToList();
            foreach (var c in picked)
            {
                await CardPileCmd.Add(c, PileType.Hand);
            }
        }
        await PowerCmd.Apply<RetainHandPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 10. Connection — 0E Rare Power: (Innate.) Whenever you play a card, Upgrade it and ALL copies of it.
public sealed class Connection : PackmasterCard
{
    public Connection() : base(0, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ConnectionPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}
