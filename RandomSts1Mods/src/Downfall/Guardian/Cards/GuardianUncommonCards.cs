using Downfall.Guardian.Orbs;
using Downfall.Guardian.Powers;

namespace Downfall.Guardian.Cards;

public sealed class BronzeArmor() : GuardianCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ReduceAmount", 2m),
        new IntVar("Brace", 8m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BraceHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GuardianMechanics.ReduceDebuffsAsync(
            choiceContext,
            Owner.Creature,
            DynamicVars["ReduceAmount"].IntValue,
            this);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.BraceAsync(choiceContext, Owner, DynamicVars["Brace"].IntValue);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
    }
}

public sealed class BronzeOrb() : GuardianCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool IsBeam => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BraceHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt", null, "heavy_attack.mp3")
            .Execute(choiceContext);

        int unblocked = attack.Results.SelectMany(r => r).Sum(r => r.UnblockedDamage);
        if (unblocked > 0 && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.BraceAsync(choiceContext, Owner, unblocked);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class Clone() : GuardianCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsUpgraded
            ? [StasisHoverTip, AccelerateHoverTip]
            : [StasisHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var hand = PileType.Hand.GetPile(Owner);
        if (hand.Cards.Count > 0 && GuardianMechanics.CanPlaceInStasis(Owner))
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            var selected = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
            if (selected is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                var clone = selected.CreateClone();
                await GuardianMechanics.PlaceInStasisAsync(choiceContext, Owner, clone);
            }
        }

        if (IsUpgraded && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.AccelerateAsync(choiceContext, Owner);
        }
    }
}

public sealed class DonusPower() : GuardianCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
        new IntVar("ReduceAmount", 1m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.ReduceDebuffsAsync(
                choiceContext,
                Owner.Creature,
                DynamicVars["ReduceAmount"].IntValue,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class Emergency() : GuardianCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AccelerateHoverTip,
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GuardianMechanics.AccelerateAllAsync(choiceContext, Owner, IsUpgraded ? 2 : 1);
    }
}

public sealed class EvasiveProtocol() : GuardianCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<EvasiveProtocolPower>(1m),
        new IntVar("Brace", 6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DefensiveModeHoverTip,
        BraceHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool wasInDefensiveMode = Owner.Creature.HasPower<DefensiveModePower>();
        int defensiveBefore = Owner.Creature.GetPowerAmount<DefensiveModePower>();
        int reduceAmt = DynamicVars[nameof(EvasiveProtocolPower)].IntValue;

        await PowerCmd.Apply<EvasiveProtocolPower>(choiceContext, Owner.Creature, reduceAmt, Owner.Creature, this);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.BraceAsync(choiceContext, Owner, DynamicVars["Brace"].IntValue);
        }

        bool modeShiftTriggered = Owner.Creature.GetPowerAmount<DefensiveModePower>() > defensiveBefore;
        if (wasInDefensiveMode && !modeShiftTriggered && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.ReduceDebuffsAsync(choiceContext, Owner.Creature, reduceAmt, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(EvasiveProtocolPower)].UpgradeValueBy(1m);
        DynamicVars["Brace"].UpgradeValueBy(3m);
    }
}

public sealed class FloatingOrbs() : GuardianCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<FloatingOrbsPower>(3m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FloatingOrbsPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(FloatingOrbsPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(FloatingOrbsPower)].UpgradeValueBy(1m);
    }
}

public abstract class GuardianGemCard(CardRarity rarity, GemType gemType)
    : GuardianCard(0, CardType.Skill, rarity, TargetType.Self)
{
    public override bool IsGem => true;
    public override GemType? ThisGemType => gemType;
    public override bool CanBeGeneratedInCombat => false;
    public override int MaxUpgradeLevel => 0;

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [GemHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GuardianGems.TriggerGemAsync(gemType, choiceContext, Owner, cardPlay);
    }
}

public sealed class GemRed() : GuardianGemCard(CardRarity.Common, GemType.Red)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        HoverTipFactory.FromPower<StrengthPower>()
    ];
}

public sealed class GemGreen() : GuardianGemCard(CardRarity.Uncommon, GemType.Green)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        HoverTipFactory.FromPower<DexterityPower>()
    ];
}

public sealed class GemLightblue() : GuardianGemCard(CardRarity.Common, GemType.Lightblue)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        HoverTipFactory.FromPower<ThornsPower>()
    ];
}

public sealed class GemBlue() : GuardianGemCard(CardRarity.Common, GemType.Blue)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        BraceHoverTip
    ];
}

public sealed class GemFragmented() : GuardianGemCard(CardRarity.Common, GemType.Fragmented)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        HoverTipFactory.FromCard<CrystalShiv>()
    ];
}

public sealed class GemCyan() : GuardianGemCard(CardRarity.Uncommon, GemType.Cyan)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        HoverTipFactory.FromCard<CrystalWard>()
    ];
}

public sealed class GemCrimson() : GuardianGemCard(CardRarity.Uncommon, GemType.Crimson)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        HoverTipFactory.FromPower<VulnerablePower>()
    ];
}

public sealed class GemWhite() : GuardianGemCard(CardRarity.Uncommon, GemType.White);

public sealed class GemYellow() : GuardianGemCard(CardRarity.Uncommon, GemType.Yellow)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        AccelerateHoverTip
    ];
}

public sealed class GemPurple() : GuardianGemCard(CardRarity.Uncommon, GemType.Purple)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        HoverTipFactory.FromPower<StrengthPower>()
    ];
}

public sealed class GemOrange() : GuardianGemCard(CardRarity.Rare, GemType.Orange)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip,
        HoverTipFactory.ForEnergy(this)
    ];
}

public sealed class GemSynthetic() : GuardianGemCard(CardRarity.Rare, GemType.Synthetic);

public sealed class GuardianHarden() : GuardianCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlatingPower>(4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlatingPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(PlatingPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(PlatingPower)].UpgradeValueBy(2m);
    }
}

public sealed class GuardianWhirl() : GuardianCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    private const int BlockThreshold = 16;

    protected override bool ShouldGlowGoldInternal =>
        CombatState is not null && Owner?.Creature.Block >= BlockThreshold;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        new IntVar("ExtraHits", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int hits = 2 + (Owner.Creature.Block >= BlockThreshold ? DynamicVars["ExtraHits"].IntValue : 0);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash", null, "heavy_attack.mp3")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class MultiBeam() : GuardianCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies), IInStasisCard
{
    protected override bool HasEnergyCostX => true;
    public override bool IsBeam => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new IntVar("TickBonus", 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int hits = ResolveEnergyXValue();
        if (hits <= 0)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash", null, "heavy_attack.mp3")
            .Execute(choiceContext);
    }

    public Task OnTurnStartInStasisAsync(PlayerChoiceContext choiceContext, StasisOrb orb)
    {
        DynamicVars.Damage.BaseValue += DynamicVars["TickBonus"].BaseValue;
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["TickBonus"].UpgradeValueBy(1m);
    }
}

public sealed class Orbwalk() : GuardianCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self), IInStasisCard
{
    public override bool IsVolatile => !IsUpgraded;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsVolatile
            ? [HoverTipFactory.FromPower<StrengthPower>(), VolatileHoverTip]
            : [HoverTipFactory.FromPower<StrengthPower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrengthPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Strength.BaseValue,
            Owner.Creature,
            this);
    }

    public async Task OnTurnStartInStasisAsync(PlayerChoiceContext choiceContext, StasisOrb orb)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}

public sealed class Preprogram() : GuardianCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int MaxSockets => 1;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(5)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawPile = PileType.Draw.GetPile(Owner);
        var discardPile = PileType.Discard.GetPile(Owner);
        if (drawPile.Cards.Count == 0 && discardPile.Cards.Count > 0)
        {
            await CardPileCmd.ShuffleIfNecessary(choiceContext, Owner);
        }

        if (drawPile.Cards.Count > 0 && GuardianMechanics.CanPlaceInStasis(Owner))
        {
            var topCards = drawPile.Cards.Take(DynamicVars.Cards.IntValue).ToList();
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 0, 1);
            var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, topCards, Owner, prefs)).FirstOrDefault();
            if (chosen is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await GuardianMechanics.PlaceInStasisAsync(choiceContext, Owner, chosen);
            }
        }

        await TriggerSocketedGemsAsync(choiceContext, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(3m);
    }
}

public sealed class PrismaticBarrier() : GuardianCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override int MaxSockets => 3;
    public override bool GainsBlock => true;
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(2m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int gemCount = GetSocketedGems().Count;
        for (int i = 0; i < gemCount; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }

        await TriggerSocketedGemsAsync(choiceContext, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}

public sealed class PrismaticBeam() : GuardianCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override int MaxSockets => 3;
    public override bool IsBeam => true;
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        int gemCount = GetSocketedGems().Count;
        if (gemCount > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(gemCount)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash", null, "heavy_attack.mp3")
                .Execute(choiceContext);
        }

        await TriggerSocketedGemsAsync(choiceContext, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}

public sealed class Recover() : GuardianCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new IntVar("Brace", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        BraceHoverTip,
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.BraceAsync(choiceContext, Owner, DynamicVars["Brace"].IntValue);
        }

        var discard = PileType.Discard.GetPile(Owner).Cards.ToList();
        if (discard.Count > 0
            && Owner.Creature.IsAlive
            && !CombatManager.Instance.IsOverOrEnding
            && GuardianMechanics.CanPlaceInStasis(Owner))
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, discard, Owner, prefs)).FirstOrDefault();
            if (chosen is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await GuardianMechanics.PlaceInStasisAsync(choiceContext, Owner, chosen);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["Brace"].UpgradeValueBy(1m);
    }
}

public sealed class RefractedBeam() : GuardianCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override int MaxSockets => 1;
    public override bool IsBeam => true;
    public override int MaxUpgradeLevel => 99;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        new RepeatVar(4)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(DynamicVars.Repeat.IntValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash", null, "heavy_attack.mp3")
            .Execute(choiceContext);

        await TriggerSocketedGemsAsync(choiceContext, cardPlay, CurrentUpgradeLevel + 1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Repeat.UpgradeValueBy(1m);
    }
}

public sealed class Repulse() : GuardianCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ExhaustStatusesPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ExhaustStatusesPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(ExhaustStatusesPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class SentryBeam() : GuardianCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool IsBeam => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SentryWave>(IsUpgraded),
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash", null, "heavy_attack.mp3")
            .Execute(choiceContext);

        if (CombatState is not null
            && Owner.Creature.IsAlive
            && !CombatManager.Instance.IsOverOrEnding
            && GuardianMechanics.CanPlaceInStasis(Owner))
        {
            var wave = CombatState.CreateCard<SentryWave>(Owner);
            if (IsUpgraded)
                CardCmd.Upgrade(wave);
            await GuardianMechanics.PlaceInStasisAsync(choiceContext, Owner, wave);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class ShieldSpikes() : GuardianCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    public override bool UsesDefensiveModeGlow => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move),
        new PowerVar<ThornsPower>(3m),
        new IntVar("Brace", 8m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThornsPower>(),
        DefensiveModeHoverTip,
        BraceHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.HasPower<DefensiveModePower>()
            && Owner.Creature.IsAlive
            && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThornsPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(ThornsPower)].BaseValue,
                Owner.Creature,
                this);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.BraceAsync(choiceContext, Owner, DynamicVars["Brace"].IntValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
        DynamicVars[nameof(ThornsPower)].UpgradeValueBy(1m);
    }
}

public sealed class SpikerProtocol() : GuardianCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SpikerProtocolPower>(2m),
        new IntVar("Brace", 6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DefensiveModeHoverTip,
        HoverTipFactory.FromPower<ThornsPower>(),
        BraceHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool wasInDefensiveMode = Owner.Creature.HasPower<DefensiveModePower>();
        int defensiveBefore = Owner.Creature.GetPowerAmount<DefensiveModePower>();
        decimal thornsAmt = DynamicVars[nameof(SpikerProtocolPower)].BaseValue;

        await PowerCmd.Apply<SpikerProtocolPower>(choiceContext, Owner.Creature, thornsAmt, Owner.Creature, this);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.BraceAsync(choiceContext, Owner, DynamicVars["Brace"].IntValue);
        }

        bool modeShiftTriggered = Owner.Creature.GetPowerAmount<DefensiveModePower>() > defensiveBefore;
        if (wasInDefensiveMode && !modeShiftTriggered && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ThornsPower>(choiceContext, Owner.Creature, thornsAmt, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(SpikerProtocolPower)].UpgradeValueBy(1m);
        DynamicVars["Brace"].UpgradeValueBy(3m);
    }
}

public sealed class StasisStrike() : GuardianCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(16m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash", null, "heavy_attack.mp3")
            .Execute(choiceContext);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await OrbCmd.AddSlots(Owner, 1);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class TimeBomb() : GuardianCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(14m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AccelerateHoverTip,
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .TargetingAllOpponents(CombatState)
                .WithHitFx("vfx/vfx_attack_blunt", null, "heavy_attack.mp3")
                .Execute(choiceContext);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.AccelerateAllAsync(choiceContext, Owner, 1);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class TimeCapacitor() : GuardianCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Slots", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await OrbCmd.AddSlots(Owner, DynamicVars["Slots"].IntValue);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class TimeSifter() : GuardianCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<AutomayhemPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AccelerateHoverTip,
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<AutomayhemPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(AutomayhemPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class VentSteam() : GuardianCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override int MaxSockets => 2;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VulnerablePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            foreach (var enemy in CombatState.HittableEnemies.ToList())
            {
                if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    return;
                if (enemy.IsAlive)
                {
                    await PowerCmd.Apply<VulnerablePower>(
                        choiceContext,
                        enemy,
                        DynamicVars.Vulnerable.BaseValue,
                        Owner.Creature,
                        this);
                }
            }
        }

        await TriggerSocketedGemsAsync(choiceContext, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}
