using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;

namespace Packmaster.Cards.Pinnacle;

// 1. Arrow Storm — 3E Rare Attack All: Exhaust all Attacks in hand. If any exhausted, deal 12 (+4) dmg to ALL 3 times.
public sealed class ArrowStorm : PackmasterCard
{
    public ArrowStorm() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || CombatState is null)
            return;

        var attacks = pcs.Hand.Cards.Where(c => c != this && c.Type == CardType.Attack).ToList();
        foreach (var atk in attacks)
        {
            await CardCmd.Exhaust(choiceContext, atk);
        }

        if (attacks.Count > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(3)
                .FromCard(this, cardPlay)
                .TargetingAllOpponents(CombatState)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 2. Bucket of Dregs — Unplayable Uncommon Skill: Retain. When Retained, heal ALL enemies for 6 (+4) and gain 3 (+2) Block.
public sealed class BucketOfDregs : PackmasterCard
{
    public BucketOfDregs() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.None) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable, CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("HealAmt", 6m),
        new BlockVar(3m, ValueProp.Move),
    ];

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && Pile?.Type == PileType.Hand && CombatState is not null)
        {
            foreach (var enemy in CombatState.HittableEnemies.ToList())
            {
                await CreatureCmd.Heal(enemy, DynamicVars["HealAmt"].BaseValue);
            }
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HealAmt"].UpgradeValueBy(4m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

// 3. Drone Swarm — 1E Rare Skill: Draw 3 (+1) cards (and draw 1 extra next turn).
public sealed class DroneSwarm : PackmasterCard
{
    public DroneSwarm() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 4. Electromagnetic Burst — 3E Rare Power: Whenever you gain Block, deal 8 (+3) dmg to a random enemy (Juggernaut).
public sealed class ElectromagneticBurst : PackmasterCard
{
    public ElectromagneticBurst() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("JuggAmt", 8m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<JuggernautPower>(choiceContext, Owner.Creature, DynamicVars["JuggAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["JuggAmt"].UpgradeValueBy(3m);
}

// 5. Marvelous Feast — 2E Uncommon Power: Innate. At end of turn, add Croquettes(+) in order to hand.
public sealed class MarvelousFeast : PackmasterCard
{
    public MarvelousFeast() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsUpgraded)
        {
            await PowerCmd.Apply<CookingPlusPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
        else
        {
            await PowerCmd.Apply<CookingPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 6. Pocket Tournament — X-cost Uncommon Skill: Next turn, randomly 2X (+2) times: Draw 1, +1E, +5 Vigor, or +3 Block. Exhaust.
public sealed class PocketTournament : PackmasterCard
{
    public PocketTournament() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override bool HasEnergyCostX => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int x = ResolveEnergyXValue();
        int rolls = (x * 2) + (IsUpgraded ? 2 : 0);
        if (rolls > 0)
        {
            await PowerCmd.Apply<PocketTournamentPower>(choiceContext, Owner.Creature, rolls, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 7. Rea--dy! (PinnacleReady) — 0E Common Skill: Gain 3 Vigor, 2 Temp Dexterity (, Draw 1). Exhaustive 2.
public sealed class PinnacleReady : PackmasterCard
{
    private int _usesRemaining = 2;

    public PinnacleReady() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("VigorAmt", 3m),
        new DynamicVar("TempDex", 2m),
        new DynamicVar("UsesLeft", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature, DynamicVars["VigorAmt"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<SpeedPotionPower>(choiceContext, Owner.Creature, DynamicVars["TempDex"].BaseValue, Owner.Creature, this);
        if (IsUpgraded)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
        _usesRemaining--;
        DynamicVars["UsesLeft"].BaseValue = Math.Max(0, _usesRemaining);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this && _usesRemaining <= 0 && Pile?.Type != PileType.Exhaust)
        {
            await CardCmd.Exhaust(choiceContext, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 8. Stone Sword — 3E Common Attack: Deal 9 (+3) dmg. Gain 2 (+1) Dexterity. Exhaust.
public sealed class StoneSword : PackmasterCard
{
    public StoneSword() : base(3, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new PowerVar<DexterityPower>(2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars.Dexterity.UpgradeValueBy(1m);
    }
}

// 9. The Suckamid — 2E Rare Skill: Heal 8 (+4) HP. Retain your hand for 2 (+1) turns. Exhaust.
public sealed class TheSuckamid : PackmasterCard
{
    public TheSuckamid() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("HealAmt", 8m),
        new DynamicVar("RetainTurns", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.Heal(Owner.Creature, DynamicVars["HealAmt"].BaseValue);
        await PowerCmd.Apply<RetainHandPower>(choiceContext, Owner.Creature, DynamicVars["RetainTurns"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HealAmt"].UpgradeValueBy(4m);
        DynamicVars["RetainTurns"].UpgradeValueBy(1m);
    }
}

// 10. Top of the Sky — 0E Uncommon Attack: Retain. Deal 2 dmg. Gain 2 Block. Returns to hand on play. Exhaustive 2 (+1).
public sealed class TopOfTheSky : PackmasterCard
{
    private int _usesRemaining = 2;

    public TopOfTheSky() : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move),
        new BlockVar(2m, ValueProp.Move),
        new DynamicVar("UsesLeft", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        _usesRemaining--;
        DynamicVars["UsesLeft"].BaseValue = Math.Max(0, _usesRemaining);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card != this)
            return;

        if (_usesRemaining <= 0)
        {
            if (Pile?.Type != PileType.Exhaust)
                await CardCmd.Exhaust(choiceContext, this);
        }
        else if (Pile?.Type != PileType.Hand)
        {
            await CardPileCmd.Add(this, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        _usesRemaining += 1;
        DynamicVars["UsesLeft"].UpgradeValueBy(1m);
    }
}

// ============================================================================
// Croquette Tokens (4 tokens)
// ============================================================================

[Pool(typeof(TokenCardPool))]
public sealed class FriendshipCroquettes : PackmasterCard
{
    public FriendshipCroquettes() : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move), new DynamicVar("BonusBlk", 2m)];

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && Pile?.Type == PileType.Hand)
        {
            DynamicVars.Block.BaseValue += DynamicVars["BonusBlk"].BaseValue;
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["BonusBlk"].UpgradeValueBy(1m);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class FishyCroquettes : PackmasterCard
{
    public FishyCroquettes() : base(0, CardType.Skill, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<WeakPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Weak.UpgradeValueBy(1m);
}

[Pool(typeof(TokenCardPool))]
public sealed class MeatyCroquettes : PackmasterCard
{
    public MeatyCroquettes() : base(0, CardType.Power, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Strength.UpgradeValueBy(2m);
}

[Pool(typeof(TokenCardPool))]
public sealed class MysteryCroquettes : PackmasterCard
{
    public MysteryCroquettes() : base(0, CardType.Skill, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<VulnerablePower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Vulnerable.UpgradeValueBy(98m);
}
