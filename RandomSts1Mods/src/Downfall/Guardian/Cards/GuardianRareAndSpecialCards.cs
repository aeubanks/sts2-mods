using Downfall.Guardian.Orbs;
using Downfall.Guardian.Potions;
using Downfall.Guardian.Powers;
using MegaCrit.Sts2.Core.Hooks;

namespace Downfall.Guardian.Cards;

public sealed class AncientConstruct() : GuardianCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ConstructPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ArtifactPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ArtifactPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ConstructPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(ConstructPower)].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class BaubleBeam() : GuardianCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override int MaxSockets => IsUpgraded ? 2 : 1;
    public override bool IsBeam => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new IntVar("Activations", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt", null, "heavy_attack.mp3")
            .Execute(choiceContext);

        await TriggerSocketedGemsAsync(choiceContext, cardPlay, DynamicVars["Activations"].IntValue);
    }
}

public sealed class BodyCrash() : GuardianCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new CalculationBaseVar(0m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, target) =>
        {
            if (card.CombatState is null || card.Owner is null)
                return 0m;
            decimal gainedBlock = Hook.ModifyBlock(
                card.CombatState,
                card.Owner.Creature,
                card.DynamicVars.Block.BaseValue,
                ValueProp.Move,
                card,
                null,
                out _);
            return card.Owner.Creature.Block + Math.Floor(Math.Max(0m, gainedBlock));
        })
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await DamageCmd.Attack(Owner.Creature.Block)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_blunt", null, "heavy_attack.mp3")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

public sealed class CompilePackage() : GuardianCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override bool IsPlayable =>
        CombatState is not null && GuardianMechanics.CanPlaceInStasis(Owner);

    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null || !GuardianMechanics.CanPlaceInStasis(Owner))
            return;

        Func<CardModel>[] factories =
        [
            () => CombatState.CreateCard<PackageAutomaton>(Owner),
            () => CombatState.CreateCard<PackageDonuDeca>(Owner),
            () => CombatState.CreateCard<PackageSentry>(Owner),
            () => CombatState.CreateCard<PackageShapes>(Owner),
            () => CombatState.CreateCard<PackageSphere>(Owner),
            () => CombatState.CreateCard<PackageWalker>(Owner),
            () => CombatState.CreateCard<PackageDefect>(Owner)
        ];

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var pool = factories.ToList();
        var choices = new List<CardModel>(3);
        for (int i = 0; i < 3 && pool.Count > 0; i++)
        {
            int idx = rng.NextInt(pool.Count);
            var pkg = pool[idx]();
            pool.RemoveAt(idx);
            if (IsUpgraded)
                CardCmd.Upgrade(pkg);
            choices.Add(pkg);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner);
        if (chosen is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.PlaceInStasisAsync(choiceContext, Owner, chosen);
        }
    }
}

public sealed class ConstructionForm() : GuardianCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BufferPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BufferPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BufferPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(BufferPower)].BaseValue,
            Owner.Creature,
            this);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<ConstructModePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class CrystalShiv() : GuardianCard(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false)
{
    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class CrystalWard() : GuardianCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    public override bool CanBeGeneratedInCombat => false;
    public override bool GainsBlock => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

public sealed class ExploitGems() : GuardianCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override int MaxSockets => IsUpgraded ? 3 : 2;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        await TriggerSocketedGemsAsync(choiceContext, cardPlay);
    }
}

public sealed class FastForward() : GuardianCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("AccelerateCount", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AccelerateHoverTip,
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GuardianMechanics.AccelerateAsync(choiceContext, Owner, DynamicVars["AccelerateCount"].IntValue);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class FierceBash() : GuardianCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy), IInStasisCard
{
    public override bool IsSelfStasis => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(18m, ValueProp.Move),
        new IntVar("TickBonus", 2m)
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
            .WithHitFx("vfx/vfx_attack_blunt", null, "heavy_attack.mp3")
            .Execute(choiceContext);
    }

    public Task OnTurnStartInStasisAsync(PlayerChoiceContext choiceContext, StasisOrb orb)
    {
        DynamicVars.Damage.BaseValue += DynamicVars["TickBonus"].BaseValue;
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class FuturePlans() : GuardianCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<FuturePlansPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FuturePlansPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(FuturePlansPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class GatlingBeam() : GuardianCard(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy), IInStasisCard
{
    public override bool IsBeam => true;
    public override bool IsSelfStasis => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new IntVar("StasisTurns", 4m)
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
    }

    public Task OnEnteredStasisAsync(PlayerChoiceContext choiceContext, StasisOrb orb)
    {
        orb.TurnsRemaining = DynamicVars["StasisTurns"].IntValue;
        return Task.CompletedTask;
    }

    public async Task OnTurnStartInStasisAsync(PlayerChoiceContext choiceContext, StasisOrb orb)
    {
        if (Owner.Creature.CombatState is not { } combatState || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var enemies = combatState.HittableEnemies;
        if (enemies.Count == 0)
            return;

        var target = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
        if (target is null)
            return;

        decimal damage = Hook.ModifyDamage(
            Owner.RunState,
            combatState,
            target,
            Owner.Creature,
            DynamicVars.Damage.BaseValue,
            ValueProp.Move,
            this,
            null,
            ModifyDamageHookType.All,
            CardPreviewMode.None,
            out _);

        await CreatureCmd.Damage(
            choiceContext,
            target,
            Math.Max(0m, damage),
            ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: this,
            cardPlay: null);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class GearUp() : GuardianCard(1, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Retain,
        CardKeyword.Exhaust
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Brace", 10m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [BraceHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await GuardianMechanics.BraceAsync(choiceContext, Owner, DynamicVars["Brace"].IntValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Brace"].UpgradeValueBy(5m);
    }
}

public sealed class GemFinder() : GuardianCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<GemFinderPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<GemFinderPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(GemFinderPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class GemFire() : GuardianCard(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        var collected = new List<GemType>();
        CollectGemsFromCards(PileType.Hand.GetPile(Owner).Cards, collected);
        CollectGemsFromCards(PileType.Draw.GetPile(Owner).Cards, collected);
        CollectGemsFromCards(PileType.Discard.GetPile(Owner).Cards, collected);
        foreach (var orb in GuardianMechanics.GetStasisOrbs(Owner))
        {
            if (orb.StasisCard is not null)
                CollectGemsFromCard(orb.StasisCard, collected);
        }

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt", null, "heavy_attack.mp3")
            .Execute(choiceContext);

        // Execute non-Synthetic gems first, then Synthetic (Onyx) so debuff removal cleans up after all other effects
        var ordered = collected.Where(g => g != GemType.Synthetic)
            .Concat(collected.Where(g => g == GemType.Synthetic))
            .ToList();

        foreach (var gem in ordered)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            await GuardianGems.TriggerGemAsync(gem, choiceContext, Owner, cardPlay);
        }
    }

    private static void CollectGemsFromCards(IEnumerable<CardModel> cards, List<GemType> target)
    {
        foreach (var card in cards)
            CollectGemsFromCard(card, target);
    }

    private static void CollectGemsFromCard(CardModel card, List<GemType> target)
    {
        if (card is not GuardianCard gc)
            return;

        if (gc.IsGem)
        {
            if (gc.ThisGemType is { } gemType)
                target.Add(gemType);
        }
        else
        {
            target.AddRange(gc.GetSocketedGems());
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class GemstoneGunCard()
    : GuardianCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    public override int MaxSockets => 3;
    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GemHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await TriggerSocketedGemsAsync(choiceContext, cardPlay);
    }
}

public sealed class GigaBeam() : GuardianCard(3, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
{
    public override bool IsBeam => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(36m, ValueProp.Move),
        new IntVar("StrengthMultiplier", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (!ReferenceEquals(cardSource, this)
            || Owner?.Creature is not Creature ownerCreature
            || dealer != ownerCreature
            || !props.IsPoweredAttack())
        {
            return 0m;
        }

        int str = ownerCreature.GetPowerAmount<StrengthPower>();
        return (DynamicVars["StrengthMultiplier"].IntValue - 1) * str;
    }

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
            await PowerCmd.Apply<GuardianStunnedPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars["StrengthMultiplier"].UpgradeValueBy(2m);
    }
}

[Pool(typeof(TokenCardPool))]
public abstract class GuardianPackageCard(int cost)
    : GuardianCard(cost, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected abstract IEnumerable<CardModel> CreatePackageCards();

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        foreach (var card in CreatePackageCards())
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            if (IsUpgraded && card.IsUpgradable)
                CardCmd.Upgrade(card);

            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
        }
    }
}

public sealed class PackageAutomaton() : GuardianPackageCard(1)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GigaBeam>(IsUpgraded),
        HoverTipFactory.FromCard<BronzeOrb>(IsUpgraded),
        HoverTipFactory.FromCard<BronzeArmor>(IsUpgraded)
    ];

    protected override IEnumerable<CardModel> CreatePackageCards() =>
    [
        CombatState!.CreateCard<GigaBeam>(Owner),
        CombatState.CreateCard<BronzeOrb>(Owner),
        CombatState.CreateCard<BronzeArmor>(Owner)
    ];
}

public sealed class PackageDonuDeca() : GuardianPackageCard(2)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<DonusPower>(IsUpgraded),
        HoverTipFactory.FromCard<DecasProtection>(IsUpgraded),
        HoverTipFactory.FromCard<AncientConstruct>(IsUpgraded)
    ];

    protected override IEnumerable<CardModel> CreatePackageCards() =>
    [
        CombatState!.CreateCard<DonusPower>(Owner),
        CombatState.CreateCard<DecasProtection>(Owner),
        CombatState.CreateCard<AncientConstruct>(Owner)
    ];
}

public sealed class PackageSentry() : GuardianPackageCard(1)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SentryBeam>(IsUpgraded),
        HoverTipFactory.FromCard<SentryWave>(IsUpgraded)
    ];

    protected override IEnumerable<CardModel> CreatePackageCards() =>
    [
        CombatState!.CreateCard<SentryBeam>(Owner),
        CombatState.CreateCard<SentryWave>(Owner),
        CombatState.CreateCard<SentryWave>(Owner)
    ];
}

public sealed class PackageShapes() : GuardianPackageCard(0)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<TimeBomb>(IsUpgraded),
        HoverTipFactory.FromCard<SpikerProtocol>(IsUpgraded),
        HoverTipFactory.FromCard<Repulse>(IsUpgraded)
    ];

    protected override IEnumerable<CardModel> CreatePackageCards() =>
    [
        CombatState!.CreateCard<TimeBomb>(Owner),
        CombatState.CreateCard<SpikerProtocol>(Owner),
        CombatState.CreateCard<Repulse>(Owner)
    ];
}

public sealed class PackageSphere() : GuardianPackageCard(2)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SphericShield>(IsUpgraded),
        HoverTipFactory.FromCard<FloatingOrbs>(IsUpgraded),
        HoverTipFactory.FromCard<GuardianHarden>(IsUpgraded)
    ];

    protected override IEnumerable<CardModel> CreatePackageCards() =>
    [
        CombatState!.CreateCard<SphericShield>(Owner),
        CombatState.CreateCard<FloatingOrbs>(Owner),
        CombatState.CreateCard<GuardianHarden>(Owner)
    ];
}

public sealed class PackageWalker() : GuardianPackageCard(0)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Orbwalk>(IsUpgraded),
        HoverTipFactory.FromCard<WalkerClaw>(IsUpgraded),
        HoverTipFactory.FromCard<Incinerate>(IsUpgraded)
    ];

    protected override IEnumerable<CardModel> CreatePackageCards() =>
    [
        CombatState!.CreateCard<Orbwalk>(Owner),
        CombatState.CreateCard<WalkerClaw>(Owner),
        CombatState.CreateCard<Incinerate>(Owner)
    ];
}

public sealed class PackageDefect() : GuardianPackageCard(1)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Reroute>(IsUpgraded),
        HoverTipFactory.FromCard<Preprogram>(IsUpgraded),
        HoverTipFactory.FromCard<TimeCapacitor>(IsUpgraded)
    ];

    protected override IEnumerable<CardModel> CreatePackageCards() =>
    [
        CombatState!.CreateCard<Reroute>(Owner),
        CombatState.CreateCard<Preprogram>(Owner),
        CombatState.CreateCard<TimeCapacitor>(Owner)
    ];
}

public sealed class RevengeProtocol() : GuardianCard(2, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RevengePower>(2m),
        new PowerVar<BracePerTurnPower>(4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DefensiveModeHoverTip,
        HoverTipFactory.FromPower<StrengthPower>(),
        BraceHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal strAmt = DynamicVars[nameof(RevengePower)].BaseValue;
        await PowerCmd.Apply<RevengePower>(choiceContext, Owner.Creature, strAmt, Owner.Creature, this);

        if (Owner.Creature.HasPower<DefensiveModePower>()
            && Owner.Creature.IsAlive
            && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, strAmt, Owner.Creature, this);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<BracePerTurnPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars[nameof(BracePerTurnPower)].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(RevengePower)].UpgradeValueBy(1m);
        DynamicVars[nameof(BracePerTurnPower)].UpgradeValueBy(2m);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class SecondStrike() : GuardianCard(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false)
{
    public override bool CanBeGeneratedInCombat => false;
    public override int MaxSockets => IsUpgraded ? 2 : 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Ethereal,
        CardKeyword.Exhaust
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await TriggerSocketedGemsAsync(choiceContext, cardPlay);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class SentryWave() : GuardianCard(0, CardType.Skill, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false)
{
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(1m),
        new IntVar("Brace", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsUpgraded
            ? [HoverTipFactory.FromPower<WeakPower>(), BraceHoverTip, HoverTipFactory.FromCard<SentryBeam>(true), StasisHoverTip]
            : [HoverTipFactory.FromPower<WeakPower>(), HoverTipFactory.FromCard<SentryBeam>(false), StasisHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await PowerCmd.Apply<WeakPower>(
            choiceContext,
            cardPlay.Target,
            DynamicVars.Weak.BaseValue,
            Owner.Creature,
            this);

        if (IsUpgraded && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GuardianMechanics.BraceAsync(choiceContext, Owner, DynamicVars["Brace"].IntValue);
        }

        if (CombatState is not null
            && Owner.Creature.IsAlive
            && !CombatManager.Instance.IsOverOrEnding
            && GuardianMechanics.CanPlaceInStasis(Owner))
        {
            var beam = CombatState.CreateCard<SentryBeam>(Owner);
            if (IsUpgraded)
                CardCmd.Upgrade(beam);
            await GuardianMechanics.PlaceInStasisAsync(choiceContext, Owner, beam);
        }
    }
}

public sealed class SphericShield() : GuardianCard(3, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPotion<DefensiveModePotion>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PotionCmd.TryToProcure(ModelDb.Potion<DefensiveModePotion>().ToMutable(), Owner);
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}

public sealed class StasisEngine() : GuardianCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StasisEnginePower>(1m),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StasisEnginePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(StasisEnginePower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class StasisField() : GuardianCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override bool GainsBlock => true;
    public override bool IsSelfStasis => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        StasisHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
