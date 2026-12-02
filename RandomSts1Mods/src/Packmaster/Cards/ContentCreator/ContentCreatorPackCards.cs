using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Orbs;
using Packmaster.Powers;

namespace Packmaster.Cards.ContentCreator;

// 1. Baalorlord's Bash — 1E Rare Attack: Deal 13 dmg. Add Comfy Blueprint to Discard pile. Exhaust.
public sealed class BaalorBash : PackmasterCard
{
    public BaalorBash() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(13m, ValueProp.Move)];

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
            var blueprint = CombatState.CreateCard<BaalorBlueprint>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(blueprint, PileType.Discard, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 2. Frost Prime — 2E Rare Power: Start of turn, Channel 1 Frost and apply 3 (+2) Frostbite to ALL enemies.
public sealed class Frostprime : PackmasterCard
{
    public Frostprime() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("FrostbiteAmt", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var existing = Owner.Creature.GetPower<FrostprimePower>();
        if (existing is not null)
        {
            existing.FrostOrbCount += 1;
        }
        await PowerCmd.Apply<FrostprimePower>(choiceContext, Owner.Creature, DynamicVars["FrostbiteAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["FrostbiteAmt"].UpgradeValueBy(2m);
}

// 3. Hutts' Gamble — 0E Common Skill: If you receive no unblocked attack dmg this turn, gain 1 (+1) Energy and draw 1 card next turn.
public sealed class HuttsGamble : PackmasterCard
{
    public HuttsGamble() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<HuttsGambleEnergyPower>(choiceContext, Owner.Creature, DynamicVars.Energy.IntValue, Owner.Creature, this);
        await PowerCmd.Apply<HuttsGambleDrawPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Energy.UpgradeValueBy(1m);
}

// 4. Odd One — 0E Uncommon Attack: Odd: Deal 6 (+4) dmg to a random enemy. Even: Draw 1 card.
public sealed class OddOne : PackmasterCard
{
    public OddOne() : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.RandomEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int playedBefore = CombatManager.Instance.History.CardPlaysFinished
            .Count(e => e.CardPlay.Card.Owner == Owner && e.HappenedThisTurn(CombatState));
        int thisPlayIndex = playedBefore + 1;

        if (thisPlayIndex % 2 != 0)
        {
            var enemies = CombatState.HittableEnemies.ToList();
            if (enemies.Count > 0)
            {
                var target = enemies[Owner.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
                await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                    .FromCard(this, cardPlay)
                    .Targeting(target)
                    .WithHitFx("vfx/vfx_attack_slash")
                    .Execute(choiceContext);
            }
        }
        else
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 5. Olexa's Cloak — 1E Common Skill: Retain. Persist 3. After 3 plays (Hoard 3), gain 18 (+6) Block.
public sealed class OlexasCloak : PackmasterCard, IPersistCard
{
    private int _hoardRemaining = 3;

    public OlexasCloak() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public int PersistMaxPlays => 3;
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(18m, ValueProp.Move),
        new DynamicVar("Hoard", 3m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _hoardRemaining--;
        if (_hoardRemaining <= 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
            _hoardRemaining = 3;
        }
        DynamicVars["Hoard"].BaseValue = _hoardRemaining;
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(6m);
}

// 6. Retromation — 1 (-1) E Uncommon Power: Start of turn, gain an Ethereal card from an unselected Pack.
public sealed class Retromation : PackmasterCard
{
    public Retromation() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<RetromationPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 7. Rhapsody — 2E Rare Skill: Gain 125 (+25) Inspiration. Draw 1 (+1) card.
public sealed class Rhapsody : PackmasterCard
{
    public Rhapsody() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("InspirationAmt", 125m),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<InspirationPower>(choiceContext, Owner.Creature, DynamicVars["InspirationAmt"].BaseValue, Owner.Creature, this);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["InspirationAmt"].UpgradeValueBy(25m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

// 8. Sneakyteak Strike — 1E Uncommon Attack: Deal 8 (+2) dmg. Put a Darkside Slap(+) on top of Draw pile.
public sealed class SneakyteakStrike : PackmasterCard
{
    public SneakyteakStrike() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move)];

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
            var slap = CombatState.CreateCard<DarksideSlap>(Owner);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(slap);
            }
            await CardPileCmd.AddGeneratedCardToCombat(slap, PileType.Draw, Owner, CardPilePosition.Top);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

// 9. Tricky — 1E Common Attack All: Deal 6 (+2) dmg to ALL. +2 (+1) dmg per card drawn this turn.
public sealed class Tricky : PackmasterCard
{
    public Tricky() : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar("BonusPerDraw", 2m),
    ];

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (cardSource == this)
        {
            return PackmasterCombatTrackers.GetCardsDrawnThisTurn(Owner) * DynamicVars["BonusPerDraw"].BaseValue;
        }
        return 0m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["BonusPerDraw"].UpgradeValueBy(1m);
    }
}

// 10. Wanderbots — 1E Uncommon Skill: (Innate on upgrade.) Gain 6 Block. Channel 1 Wanderbot orb.
public sealed class Wanderbots : PackmasterCard
{
    public Wanderbots() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await OrbCmd.Channel<WanderbotOrb>(choiceContext, Owner);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// Token: Comfy Blueprint — 2 (-1) E Token Skill: Shuffle Discard into Draw. Put The Cozy Chair on bottom of Draw. Exhaust.
[Pool(typeof(TokenCardPool))]
public sealed class BaalorBlueprint : PackmasterCard
{
    public BaalorBlueprint() : base(2, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || CombatState is null)
            return;

        if (pcs.DiscardPile.Cards.Count > 0)
        {
            await CardPileCmd.ShuffleIfNecessary(choiceContext, Owner);
            foreach (var c in pcs.DiscardPile.Cards.ToList())
            {
                await CardPileCmd.Add(c, PileType.Draw, CardPilePosition.Random);
            }
        }

        var chair = CombatState.CreateCard<TheCozyChair>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(chair, PileType.Draw, Owner, CardPilePosition.Bottom);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// Token: The Cozy Chair — 3 (-1) E Token Power: Your cards are played twice.
[Pool(typeof(TokenCardPool))]
public sealed class TheCozyChair : PackmasterCard
{
    public TheCozyChair() : base(3, CardType.Power, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<CozyChairPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// Token: Darkside Slap — 1E Token Attack: MEGAthereal. Deal 22 (+5) dmg.
[Pool(typeof(TokenCardPool))]
public sealed class DarksideSlap : PackmasterCard, IMegaEtherealCard
{
    public DarksideSlap() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(22m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5m);
}
