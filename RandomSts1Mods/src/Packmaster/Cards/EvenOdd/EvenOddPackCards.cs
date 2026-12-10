using Packmaster.Powers;

namespace Packmaster.Cards.EvenOdd;

public sealed class Battlecry()
    : PackmasterCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
        new PowerVar<StrengthPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override bool ShouldGlowGoldInternal => EvenOddHelper.IsNextPlayFirst(Owner, CombatState);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool isFirst = EvenOddHelper.IsCurrentPlayFirst(Owner, CombatState);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (isFirst)
        {
            await PowerCmd.Apply<StrengthPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars["StrengthPower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class ElementOfSurprise()
    : PackmasterCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override bool ShouldGlowGoldInternal => EvenOddHelper.IsNextPlayFirst(Owner, CombatState);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (EvenOddHelper.IsCurrentPlayFirst(Owner, CombatState))
        {
            await PowerCmd.Apply<DuplicationPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

internal static class EvenOddHelper
{
    public static int CountPlayedThisTurn(Player? owner, ICombatState? combatState)
    {
        if (owner is null || combatState is null)
            return 0;

        int count = 0;
        foreach (var entry in CombatManager.Instance.History.CardPlaysStarted)
        {
            if (entry.HappenedThisTurn(combatState) && entry.CardPlay.Card.Owner == owner)
            {
                count++;
            }
        }
        return count;
    }

    // For hand/glow/targeting checks BEFORE this card starts playing (1-based next play index = count + 1).
    public static bool IsNextPlayFirst(Player? owner, ICombatState? combatState) =>
        owner is not null && combatState is not null && CountPlayedThisTurn(owner, combatState) == 0;

    public static bool IsNextPlayOdd(Player? owner, ICombatState? combatState) =>
        owner is not null && combatState is not null && CountPlayedThisTurn(owner, combatState) % 2 == 0;

    public static bool IsNextPlayEven(Player? owner, ICombatState? combatState) =>
        owner is not null && combatState is not null && CountPlayedThisTurn(owner, combatState) % 2 == 1;

    // For OnPlay / AfterCardPlayed checks AFTER CardPlayStarted has already been logged (1-based current play index = count).
    public static bool IsCurrentPlayFirst(Player? owner, ICombatState? combatState) =>
        owner is not null && combatState is not null && CountPlayedThisTurn(owner, combatState) == 1;

    public static bool IsCurrentPlayOdd(Player? owner, ICombatState? combatState) =>
        owner is not null && combatState is not null && CountPlayedThisTurn(owner, combatState) % 2 == 1;

    public static bool IsCurrentPlayEven(Player? owner, ICombatState? combatState)
    {
        if (owner is null || combatState is null)
            return false;

        int count = CountPlayedThisTurn(owner, combatState);
        return count > 0 && count % 2 == 0;
    }
}

public sealed class Flourish()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlatingPower>(3m),
        new HealVar(3m),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlatingPower>(),
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool isEven = EvenOddHelper.IsCurrentPlayEven(Owner, CombatState);
        await PowerCmd.Apply<PlatingPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["PlatingPower"].BaseValue,
            Owner.Creature,
            this);

        if (isEven)
        {
            await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        }
        else
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["PlatingPower"].UpgradeValueBy(1m);
        DynamicVars.Heal.UpgradeValueBy(1m);
    }
}

public sealed class GammaWard()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move),
        new PowerVar<GammaWardPower>(12m)
    ];

    protected override bool ShouldGlowGoldInternal => EvenOddHelper.IsNextPlayEven(Owner, CombatState);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool isEven = EvenOddHelper.IsCurrentPlayEven(Owner, CombatState);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (isEven)
        {
            await PowerCmd.Apply<GammaWardPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars["GammaWardPower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["GammaWardPower"].UpgradeValueBy(4m);
    }
}

public sealed class LeftHook()
    : PackmasterCard(0, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new IntVar("UsesLeft", 7m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override bool ShouldGlowGoldInternal => EvenOddHelper.IsNextPlayOdd(Owner, CombatState);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (cardPlay.PlayIndex == 0)
        {
            DynamicVars["UsesLeft"].BaseValue = Math.Max(0m, DynamicVars["UsesLeft"].BaseValue - 1m);
        }

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        if (card != this)
            return location;

        if (DynamicVars["UsesLeft"].IntValue <= 1)
        {
            location.pileType = PileType.Exhaust;
        }
        else if (EvenOddHelper.IsNextPlayOdd(Owner, CombatState) && location.pileType == PileType.Discard)
        {
            location.pileType = PileType.Hand;
        }

        return location;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class PrimeDirective()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PrimeDirectivePower>(4m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PrimeDirectivePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["PrimeDirectivePower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["PrimeDirectivePower"].UpgradeValueBy(1m);
    }
}

public sealed class QuickReflex()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move)
    ];

    protected override bool ShouldGlowGoldInternal => EvenOddHelper.IsNextPlayFirst(Owner, CombatState);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool isFirst = EvenOddHelper.IsCurrentPlayFirst(Owner, CombatState);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (isFirst)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

public sealed class SwordAndBoard()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    private CardPlay? _activeCardPlay;
    private bool _activeIsAttack;

    private bool IsAttackMode =>
        _activeCardPlay is not null
            ? _activeIsAttack
            : EvenOddHelper.IsNextPlayEven(Owner, CombatState);

    public override CardType Type =>
        CombatState is null ? base.Type : (IsAttackMode ? CardType.Attack : CardType.Skill);

    public override TargetType TargetType =>
        CombatState is null ? base.TargetType : (IsAttackMode ? TargetType.AnyEnemy : TargetType.Self);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new BlockVar(8m, ValueProp.Move)
    ];

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card == this)
        {
            _activeIsAttack = EvenOddHelper.IsNextPlayEven(Owner, CombatState);
            _activeCardPlay = cardPlay;
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsAttackMode)
        {
            var target = cardPlay.Target ?? Owner.RunState.Rng.CombatTargets.NextItem(CombatState!.HittableEnemies);
            if (target is not null)
            {
                await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                    .FromCard(this, cardPlay)
                    .Targeting(target)
                    .WithHitFx("vfx/vfx_attack_slash")
                    .Execute(choiceContext);
            }
        }
        else
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ReferenceEquals(cardPlay, _activeCardPlay))
        {
            _activeCardPlay = null;
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

public sealed class WindUpBomb()
    : PackmasterCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private CardPlay? _activeCardPlay;
    private bool _activeIsAttack;

    private bool IsAttackMode =>
        _activeCardPlay is not null
            ? _activeIsAttack
            : EvenOddHelper.IsNextPlayOdd(Owner, CombatState);

    public override CardType Type =>
        CombatState is null ? base.Type : (IsAttackMode ? CardType.Attack : CardType.Skill);

    public override TargetType TargetType =>
        CombatState is null ? base.TargetType : (IsAttackMode ? TargetType.AnyEnemy : TargetType.Self);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new IntVar("DamageGain", 15m)
    ];

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card == this)
        {
            _activeIsAttack = EvenOddHelper.IsNextPlayOdd(Owner, CombatState);
            _activeCardPlay = cardPlay;
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsAttackMode)
        {
            var target = cardPlay.Target ?? Owner.RunState.Rng.CombatTargets.NextItem(CombatState!.HittableEnemies);
            if (target is not null)
            {
                await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                    .FromCard(this, cardPlay)
                    .Targeting(target)
                    .WithHitFx("vfx/vfx_attack_blunt")
                    .Execute(choiceContext);
            }
        }
        else
        {
            DynamicVars.Damage.BaseValue += DynamicVars["DamageGain"].BaseValue;
        }
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (ReferenceEquals(cardPlay, _activeCardPlay))
        {
            _activeCardPlay = null;
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["DamageGain"].UpgradeValueBy(5m);
    }
}

public sealed class WitzBolt()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new PowerVar<WeakPower>(1m),
        new PowerVar<VulnerablePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override bool ShouldGlowGoldInternal => EvenOddHelper.IsNextPlayOdd(Owner, CombatState);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool isOdd = EvenOddHelper.IsCurrentPlayOdd(Owner, CombatState);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (isOdd && cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<WeakPower>(
                choiceContext,
                cardPlay.Target,
                DynamicVars["WeakPower"].BaseValue,
                Owner.Creature,
                this);
            await PowerCmd.Apply<VulnerablePower>(
                choiceContext,
                cardPlay.Target,
                DynamicVars["VulnerablePower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
