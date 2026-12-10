using MegaCrit.Sts2.Core.Models.Cards;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Bellord;

public sealed class Clang()
    : PackmasterCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(14m, ValueProp.Move)
    ];

    private bool HasCurseOrStatusInHand =>
        Owner?.PlayerCombatState?.Hand.Cards.Any(PackmasterCardModifiers.IsCurseOrStatus) == true;

    protected override bool IsPlayable => base.IsPlayable && HasCurseOrStatusInHand;

    protected override bool ShouldGlowGoldInternal => HasCurseOrStatusInHand;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class Cuckoo()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<CuckooPower>(13m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<CuckooPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["CuckooPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class Dong()
    : PackmasterCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private bool _pickupTriggered;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move),
        new PowerVar<WeakPower>(2m),
        new PowerVar<VulnerablePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromCard<CurseOfTheBell>()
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
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            var curse = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            await CardPileCmd.Add(curse, PileType.Deck);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars.Weak.UpgradeValueBy(1m);
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}

public sealed class LikeClockwork()
    : PackmasterCard(1, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<LikeClockworkPower>(4m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LikeClockworkPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["LikeClockworkPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class Midnight()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    private bool _pickupTriggered;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move),
        new DamageVar(10m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<CurseOfTheBell>()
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
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            var curse = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            await CardPileCmd.Add(curse, PileType.Deck);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class Reverberation()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player == Owner
            && Pile?.Type == PileType.Discard
            && Owner.PlayerCombatState is { } pcs
            && pcs.Hand.Cards.Count < 10)
        {
            await CardPileCmd.Add(this, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

public sealed class RingTheBell()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    private bool _pickupTriggered;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HpLoss", 13m),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<CurseOfTheBell>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            var enemies = CombatState.HittableEnemies.ToList();
            if (enemies.Count > 0)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    enemies,
                    DynamicVars["HpLoss"].BaseValue,
                    ValueProp.Unblockable | ValueProp.Unpowered,
                    dealer: Owner.Creature,
                    cardSource: this,
                    cardPlay: cardPlay);
            }
        }

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            var curse = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            await CardPileCmd.Add(curse, PileType.Deck);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HpLoss"].UpgradeValueBy(4m);
    }
}

public sealed class SavedByTheBell()
    : PackmasterCard(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    private bool _pickupTriggered;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<IntangiblePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<IntangiblePower>(),
        HoverTipFactory.FromCard<CurseOfTheBell>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<IntangiblePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["IntangiblePower"].BaseValue,
            Owner.Creature,
            this);
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            var curse1 = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            var curse2 = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            await CardPileCmd.Add([curse1, curse2], PileType.Deck);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class TimeOut()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move),
        new IntVar("StrengthLoss", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        var drawn = await CardPileCmd.Draw(choiceContext, 1m, Owner);
        if (drawn.Any(PackmasterCardModifiers.IsCurseOrStatus) && CombatState is not null)
        {
            decimal loss = -DynamicVars["StrengthLoss"].BaseValue;
            foreach (var enemy in CombatState.HittableEnemies.ToList())
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, loss, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["StrengthLoss"].UpgradeValueBy(1m);
    }
}

public sealed class VoDo()
    : PackmasterCard(1, CardType.Power, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private bool _pickupTriggered;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromCard<CurseOfTheBell>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, this);
        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, -2m, Owner.Creature, this);
        }
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card == this && !_pickupTriggered && Pile?.Type == PileType.Deck && oldPileType == PileType.None && clonedBy is null)
        {
            _pickupTriggered = true;
            var curse = Owner.RunState.CreateCard<CurseOfTheBell>(Owner);
            await CardPileCmd.Add(curse, PileType.Deck);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Strength.UpgradeValueBy(1m);
    }
}
