using BaseLib.Cards.Variables;
using BaseLib.Commands;
using BaseLib.Utils;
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
using Packmaster.Core;
using Packmaster.Packs;
using Packmaster.Powers;

namespace Packmaster.Cards.DimensionGate;

// 1. Anemia — 1E Uncommon Skill: Gain 9 (+2) Block. Apply 1 (+1) Weak to ALL Poisoned enemies.
public sealed class Anemia : PackmasterCard
{
    public Anemia() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(9m, ValueProp.Move),
        new PowerVar<WeakPower>(1m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is null)
            return;

        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            if (enemy.GetPowerAmount<PoisonPower>() > 0)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, DynamicVars.Weak.BaseValue, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Weak.UpgradeValueBy(1m);
    }
}

// 2. Bleed It Out — 1E Rare Attack: Deal 6 (+2) dmg. Apply 4 (+1) Poison. Trigger the enemy's Poison.
public sealed class BleedItOut : PackmasterCard
{
    public BleedItOut() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new PowerVar<PoisonPower>(4m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!cardPlay.Target.IsAlive)
            return;

        await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, DynamicVars.Poison.BaseValue, Owner.Creature, this);

        if (cardPlay.Target.IsAlive && cardPlay.Target.GetPower<PoisonPower>() is { Amount: > 0 } poison)
        {
            int dmg = poison.Amount;
            await CreatureCmd.Damage(
                choiceContext,
                [cardPlay.Target],
                dmg,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: Owner.Creature,
                cardSource: this,
                cardPlay: cardPlay);
            if (cardPlay.Target.IsAlive && poison.Amount > 0)
            {
                await PowerCmd.Decrement(poison);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Poison.UpgradeValueBy(1m);
    }
}

// 3. Booster Shot — 0E Uncommon Attack: Deal 1 dmg. Apply 8 (+2) Poison. Enemy heals 10 (-2) HP.
public sealed class BoosterShot : PackmasterCard
{
    public BoosterShot() : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(1m, ValueProp.Move),
        new PowerVar<PoisonPower>(8m),
        new DynamicVar("HealAmt", 10m),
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
            await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
            await CreatureCmd.Heal(cardPlay.Target, DynamicVars["HealAmt"].BaseValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Poison.UpgradeValueBy(2m);
        DynamicVars["HealAmt"].UpgradeValueBy(-2m);
    }
}

// 4. Lethal Shot — 2E Common Attack: Deal 12 dmg. Apply 5 (+3) Poison and 1 (+1) Vulnerable.
public sealed class LethalShot : PackmasterCard
{
    public LethalShot() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        new PowerVar<PoisonPower>(5m),
        new PowerVar<VulnerablePower>(1m),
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
            await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Poison.UpgradeValueBy(3m);
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}

// 5. Ranger's Setup — 1E Uncommon Skill: Draw 3 (+1) cards. Put 2 cards from hand onto top of Draw pile.
public sealed class RangersSetup : PackmasterCard
{
    public RangersSetup() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        int count = Math.Min(2, pcs.Hand.Cards.Count);
        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), count);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).ToList();
        foreach (var card in chosen)
        {
            await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 6. Scheme — 1E Uncommon Skill: Next turn, the first card costing <=1 is played twice. Exhaustive 2 (+1).
public sealed class Scheme : PackmasterCard
{
    private int _usesRemaining = 2;

    public Scheme() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("UsesLeft", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<SchemeNextTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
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

    protected override void OnUpgrade()
    {
        _usesRemaining += 1;
        DynamicVars["UsesLeft"].UpgradeValueBy(1m);
    }
}

// 7. Sustenance — 1E Common Skill: Gain 5 (+2) Block. Apply 2 (+1) Poison to a random enemy. Persist 2.
public sealed class Sustenance : PackmasterCard, IPersistCard
{
    public Sustenance() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public int PersistMaxPlays => 2;
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new PowerVar<PoisonPower>(2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is null)
            return;

        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count > 0)
        {
            var target = enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
            await PowerCmd.Apply<PoisonPower>(choiceContext, target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Poison.UpgradeValueBy(1m);
    }
}

// 8. The Encyclopedia — 1E Rare Skill: Choose 2 of 6 (+2) random cards to shuffle into Draw pile. They cost 2 less. Exhaust.
public sealed class TheEncyclopedia : PackmasterCard
{
    public TheEncyclopedia() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Choices", 6m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int count = (int)DynamicVars["Choices"].BaseValue;
        var allTypes = PackRegistry.AllPacks.SelectMany(p => p.CardTypes).Distinct().ToList();
        var options = new List<CardModel>();
        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var pickedTypes = new HashSet<Type>();

        for (int attempt = 0; attempt < count * 5 && options.Count < count && allTypes.Count > 0; attempt++)
        {
            var t = allTypes[rng.NextInt(allTypes.Count)];
            if (!pickedTypes.Add(t))
                continue;
            var template = ModelDb.AllCards.FirstOrDefault(c => c.GetType() == t);
            if (template is not null && template.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            {
                options.Add(CombatState.CreateCard(template, Owner));
            }
        }

        if (options.Count == 0)
            return;

        int pickCount = Math.Min(2, options.Count);
        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), pickCount);
        var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, options, Owner, prefs)).ToList();
        foreach (var card in chosen)
        {
            int newCost = Math.Max(0, card.EnergyCost.Canonical - 2);
            card.EnergyCost.SetThisCombat(newCost);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade() => DynamicVars["Choices"].UpgradeValueBy(2m);
}

// 9. Tome of Intellect — 2E Rare Power: Shuffle 3 (+2) Scrolls of Intellect into Draw pile. Start of turn: shuffle 1 more.
public sealed class TomeOfIntellect : PackmasterCard
{
    public TomeOfIntellect() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Scrolls", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            int count = (int)DynamicVars["Scrolls"].BaseValue;
            for (int i = 0; i < count; i++)
            {
                var scroll = CombatState.CreateCard<ScrollOfIntellect>(Owner);
                await CardPileCmd.AddGeneratedCardToCombat(scroll, PileType.Draw, Owner, CardPilePosition.Random);
            }
        }
        await PowerCmd.Apply<TomeOfIntellectPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["Scrolls"].UpgradeValueBy(2m);
}

// 10. Trace — 0E Common Skill: Scry 4 (+2).
public sealed class Trace : PackmasterCard
{
    public Trace() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new ScryVar(4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await ScryCmd.Execute(choiceContext, this);
    }

    protected override void OnUpgrade() => DynamicVars["Scry"].UpgradeValueBy(2m);
}

// Token: Scroll of Intellect — 0E Token Skill: Draw 1 (+1) card. Gain 1 Energy. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class ScrollOfIntellect : PackmasterCard
{
    public ScrollOfIntellect() : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1),
        new EnergyVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}
