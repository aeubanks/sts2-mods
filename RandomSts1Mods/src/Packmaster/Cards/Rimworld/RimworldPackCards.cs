using BaseLib.Utils;
using Downfall.Core;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;

namespace Packmaster.Cards.Rimworld;

// 1. Burning Passion — 2E Rare Skill: Exhaust your hand (or any number on upgrade). Gain 1 Energy and draw 1 card per Exhausted card. Exhaust.
public sealed class BurningPassion : PackmasterCard
{
    public BurningPassion() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var hand = pcs.Hand.Cards.Where(c => c != this).ToList();
        if (hand.Count == 0)
            return;

        List<CardModel> toExhaust;
        if (IsUpgraded)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 0, hand.Count);
            toExhaust = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).ToList();
        }
        else
        {
            toExhaust = hand;
        }

        int count = 0;
        foreach (var c in toExhaust)
        {
            await CardCmd.Exhaust(choiceContext, c);
            count++;
        }

        if (count > 0)
        {
            await PlayerCmd.GainEnergy(count, Owner);
            await CardPileCmd.Draw(choiceContext, count, Owner);
        }
    }

    protected override void OnUpgrade() { }
}

// 2. Catharsis — 2 (-1) E Rare Skill: Shuffle a Despair into Draw pile. Next card costs 0 and plays twice. Exhaust.
public sealed class Catharsis : PackmasterCard
{
    public Catharsis() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            var despair = CombatState.CreateCard<Despair>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(despair, PileType.Draw, Owner, CardPilePosition.Random);
        }
        await PowerCmd.Apply<CatharsisPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 3. Chain Shotgun — 2E Common Attack: Deal 7 (+2) dmg to a random enemy 3 times.
public sealed class ChainShotgun : PackmasterCard
{
    public ChainShotgun() : base(2, CardType.Attack, CardRarity.Common, TargetType.RandomEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new DynamicVar("Hits", 3m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int hits = (int)DynamicVars["Hits"].BaseValue;
        for (int i = 0; i < hits; i++)
        {
            var enemies = CombatState.HittableEnemies.ToList();
            if (enemies.Count == 0)
                break;
            var target = enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// 4. Eat Without Table — 0E Common Skill: Gain 4 (+2) Block, 3 (+1) Temp HP. Add a Despair to hand.
public sealed class EatWithoutTable : PackmasterCard
{
    public EatWithoutTable() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move),
        new DynamicVar("TempHp", 3m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<DownfallTempHpPower>(choiceContext, Owner.Creature, DynamicVars["TempHp"].BaseValue, Owner.Creature, this);
        if (CombatState is not null)
        {
            var despair = CombatState.CreateCard<Despair>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(despair, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["TempHp"].UpgradeValueBy(1m);
    }
}

// 5. Kill Thirst — 1E Uncommon Attack: Deal 8 (+2) dmg. If non-fatal, double its damage and shuffle a Despair into Draw pile.
public sealed class KillThirst : PackmasterCard
{
    public KillThirst() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move)];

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
            DynamicVars.Damage.BaseValue *= 2m;
            if (CombatState is not null)
            {
                var despair = CombatState.CreateCard<Despair>(Owner);
                await CardPileCmd.AddGeneratedCardToCombat(despair, PileType.Draw, Owner, CardPilePosition.Random);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// 6. Luciferium — 0E Rare Skill: Gain 2 Energy, 5 Strength, 1 (+1) Addiction. Exhaust.
public sealed class Luciferium : PackmasterCard
{
    public Luciferium() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2),
        new DynamicVar("Addiction", 1m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 5m, Owner.Creature, this);
        await PowerCmd.Apply<LuciferiumAddictionPower>(choiceContext, Owner.Creature, DynamicVars["Addiction"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["Addiction"].UpgradeValueBy(1m);
}

// 7. Pyromaniac — 2E Rare Power: (Innate.) At start of turn, set a random card in hand On Fire.
public sealed class Pyromaniac : PackmasterCard
{
    public Pyromaniac() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PyromaniacPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 8. Spike Trap — 2E Uncommon Skill: Gain 12 (+4) Block. Deal that much damage to the next enemy that attacks you.
public sealed class SpikeTrap : PackmasterCard
{
    public SpikeTrap() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(12m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int blkBefore = Owner.Creature.Block;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        int gained = Math.Max((int)DynamicVars.Block.BaseValue, Owner.Creature.Block - blkBefore);
        await PowerCmd.Apply<SpikeTrapPower>(choiceContext, Owner.Creature, gained, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}

// 9. Tainted Weapon — 0E Common Attack: Deal 8 (+3) dmg. If non-fatal, put this card in the enemy (returned to hand on its death).
public sealed class TaintedWeapon : PackmasterCard
{
    private bool _lodgedInEnemy;

    public TaintedWeapon() : base(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        _lodgedInEnemy = false;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive && CombatState is not null)
        {
            var copy = CombatState.CloneCard(this);
            await PowerCmd.Apply<HoldCardPower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
            cardPlay.Target.GetPower<HoldCardPower>()?.HoldCard(Owner, copy);
            _lodgedInEnemy = true;
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this && _lodgedInEnemy)
        {
            _lodgedInEnemy = false;
            await CardPileCmd.RemoveFromCombat(this);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 10. Trade Beacon — 1 (-1) E Uncommon Power: First time you draw or discard during your turn, draw 2 cards.
public sealed class TradeBeacon : PackmasterCard
{
    public TradeBeacon() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<TradeBeaconPower>(choiceContext, Owner.Creature, DynamicVars.Cards.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// Token: Despair — 2E Status Token: Counts as a Curse/Status. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class Despair : PackmasterCard
{
    public Despair() : base(2, CardType.Status, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;

    protected override void OnUpgrade() { }
}
