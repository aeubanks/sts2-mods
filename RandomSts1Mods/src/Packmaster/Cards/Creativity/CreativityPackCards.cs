using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Character;
using Packmaster.Core;
using Packmaster.Packs;
using Packmaster.Powers;

namespace Packmaster.Cards.Creativity;

// 1. Accumulative Strike — 2E Uncommon Attack: Deal 8 dmg. +2 (+3) dmg for ALL your created cards this combat.
public sealed class AccumulativeStrike : PackmasterCard
{
    public AccumulativeStrike() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(8m),
        new ExtraDamageVar(2m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) =>
            PackmasterCombatTrackers.CountCreatedCardsThisCombat(card.Owner)),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.ExtraDamage.UpgradeValueBy(1m);
}

// 2. Barrier Beacon — 1E Common Skill: Gain 7 (+2) Block. Create a Barrier Beacon (+) in hand. Exhaust.
public sealed class BarrierBeacon : PackmasterCard
{
    public BarrierBeacon() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is not null)
        {
            var copy = CombatState.CreateCard<BarrierBeacon>(Owner);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(copy);
            }
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

// 3. Crafty Move — 1E Uncommon Attack: Deal 6 (+3) dmg. If a card has been created this turn, gain 1E and draw 1 card.
public sealed class CraftyMove : PackmasterCard
{
    public CraftyMove() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override bool ShouldGlowGoldInternal => PackmasterCombatTrackers.HasCreatedCardThisTurn(Owner);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new EnergyVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool created = PackmasterCombatTrackers.HasCreatedCardThisTurn(Owner);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (created)
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 4. Firewall — 2E Rare Power: (Innate.) When a Status card is created, Exhaust it.
public sealed class Firewall : PackmasterCard
{
    public Firewall() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FirewallPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 5. Makeshift Shield — 1E Uncommon Power: Whenever a card is created during combat, gain 2 (+1) Block.
public sealed class MakeshiftShield : PackmasterCard
{
    public MakeshiftShield() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("BlockGain", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MakeshiftShieldPower>(choiceContext, Owner.Creature, DynamicVars["BlockGain"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["BlockGain"].UpgradeValueBy(1m);
}

// 6. Makeshift Sword — 1E Rare Power: Whenever a card is created during combat, gain 3 (+2) Vigor.
public sealed class MakeshiftSword : PackmasterCard
{
    public MakeshiftSword() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("VigorGain", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MakeshiftSwordPower>(choiceContext, Owner.Creature, DynamicVars["VigorGain"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["VigorGain"].UpgradeValueBy(2m);
}

// 7. Mimicry — 0E Common Skill: Discover a (Upgraded) Common card from other Packs you've selected.
public sealed class Mimicry : PackmasterCard
{
    public Mimicry() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var activePackIds = PackRunState.GetActivePackIds(Owner);
        var candidates = ModelDb.CardPool<PackmasterCardPool>().AllCards
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity == CardRarity.Common
                && PackRegistry.GetForCard(c) is { Id: not PackDefinitions.CreativityId } pack
                && (activePackIds is null || activePackIds.Count == 0 || activePackIds.Contains(pack.Id)))
            .ToList();

        if (candidates.Count == 0)
        {
            candidates = ModelDb.CardPool<PackmasterCardPool>().AllCards
                .Where(c => c.CanBeGeneratedInCombat
                    && c.Rarity == CardRarity.Common
                    && PackRegistry.GetForCard(c) is { Id: not PackDefinitions.CreativityId })
                .ToList();
        }

        if (candidates.Count == 0)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var choices = new List<CardModel>();
        var pool = new List<CardModel>(candidates);
        int count = Math.Min(3, pool.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.NextInt(pool.Count);
            var c = CombatState.CreateCard(pool[idx], Owner);
            pool.RemoveAt(idx);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(c);
            }
            choices.Add(c);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        if (chosen is not null)
        {
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() { }
}

// 8. Paint Brush — 1E Rare Skill: Discover a card of chosen type (Attack/Skill/Power). Exhaust (Exhaustive 2 when upgraded).
public sealed class PaintBrush : PackmasterCard
{
    private int _usesLeft = 1;

    public PaintBrush() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        if (card == this && IsUpgraded && _usesLeft > 1)
        {
            location.pileType = PileType.Discard;
        }
        return location;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var allPool = ModelDb.CardPool<PackmasterCardPool>().AllCards
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                && c.Type is CardType.Attack or CardType.Skill or CardType.Power)
            .ToList();

        // Step 1: Pick type via 1 Attack, 1 Skill, 1 Power representative card.
        var typeOptions = new List<CardModel>();
        foreach (var t in new[] { CardType.Attack, CardType.Skill, CardType.Power })
        {
            var ofType = allPool.Where(c => c.Type == t).ToList();
            if (ofType.Count > 0)
            {
                typeOptions.Add(CombatState.CreateCard(ofType[rng.NextInt(ofType.Count)], Owner));
            }
        }

        var typePick = typeOptions.Count > 0
            ? await CardSelectCmd.FromChooseACardScreen(choiceContext, typeOptions, Owner, canSkip: false)
            : null;
        var chosenType = typePick?.Type ?? CardType.Attack;

        // Step 2: Discover 1 of 3 cards of that type across varied costs (0, 1, 2+).
        var matching = allPool.Where(c => c.Type == chosenType).ToList();
        var choices = new List<CardModel>();
        foreach (int targetCost in new[] { 0, 1, 2 })
        {
            var bucket = matching.Where(c =>
                (targetCost == 2 ? c.EnergyCost.Canonical >= 2 : c.EnergyCost.Canonical == targetCost)
                && choices.All(ch => ch.Id != c.Id)).ToList();
            if (bucket.Count > 0)
            {
                choices.Add(CombatState.CreateCard(bucket[rng.NextInt(bucket.Count)], Owner));
            }
        }

        while (choices.Count < 3 && matching.Count > choices.Count)
        {
            var cand = matching[rng.NextInt(matching.Count)];
            if (choices.All(ch => ch.Id != cand.Id))
            {
                choices.Add(CombatState.CreateCard(cand, Owner));
            }
        }

        if (choices.Count > 0)
        {
            var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
            if (chosen is not null)
            {
                await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
            }
        }

        if (IsUpgraded)
        {
            _usesLeft = Math.Max(0, _usesLeft - 1);
            if (_usesLeft <= 0)
            {
                AddKeyword(CardKeyword.Exhaust);
            }
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
        _usesLeft = 2;
    }
}

// 9. Souvenirs — 1E Common Skill: Create a Smite(+) or Safety(+) in hand. It draws a card.
public sealed class Souvenirs : PackmasterCard
{
    public Souvenirs() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var smite = CombatState.CreateCard<PmSmite>(Owner);
        var safety = CombatState.CreateCard<PmSafety>(Owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(smite);
            CardCmd.Upgrade(safety);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, new CardModel[] { smite, safety }, Owner, canSkip: false);
        if (chosen is not null)
        {
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() { }
}

// 10. Striking Strike — 2E (1E) Uncommon Attack: Deal 6 dmg. Discover a Strike. It Exhausts and costs 0 this turn.
public sealed class StrikingStrike : PackmasterCard
{
    public StrikingStrike() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (CombatState is null)
            return;

        var strikes = ModelDb.AllCards
            .Where(c => c.Tags.Contains(CardTag.Strike)
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                && c.CanBeGeneratedInCombat)
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal)
            .ToList();

        if (strikes.Count == 0)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var pool = new List<CardModel>(strikes);
        var choices = new List<CardModel>();
        int count = Math.Min(3, pool.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.NextInt(pool.Count);
            choices.Add(CombatState.CreateCard(pool[idx], Owner));
            pool.RemoveAt(idx);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        if (chosen is not null)
        {
            chosen.AddKeyword(CardKeyword.Exhaust);
            chosen.EnergyCost.SetThisTurnOrUntilPlayed(0);
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// Token: PmSmite — 1E Token Attack: Retain. Deal 12 (+4) dmg. Draw 1 card. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class PmSmite : PackmasterCard
{
    public PmSmite() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// Token: PmSafety — 1E Token Skill: Retain. Gain 12 (+4) Block. Draw 1 card. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class PmSafety : PackmasterCard
{
    public PmSafety() : base(1, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(12m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}
