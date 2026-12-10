using Downfall.Guardian.Powers;

namespace Downfall.Guardian.Potions;

public sealed class AcceleratePotion : GuardianPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("AccelerateCount", 2m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.AccelerateHoverTip,
        GuardianCard.StasisHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await GuardianMechanics.AccelerateAllAsync(choiceContext, Owner, DynamicVars["AccelerateCount"].IntValue);
    }
}

public sealed class BlockOnCardUsePotion : GuardianPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BlockOnCardUsePower>(4m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Apply<BlockOnCardUsePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(BlockOnCardUsePower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class DefensiveModePotion : GuardianPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(16m, ValueProp.Unpowered)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        GuardianCard.DefensiveModeHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        int block = DynamicVars.Block.IntValue;
        await GuardianMechanics.EnterDefensiveModeAsync(
            choiceContext,
            Owner,
            turns: 1,
            baseBlock: block,
            triggerModeShiftListeners: true);
    }
}

public sealed class StasisDiscoveryPotion : GuardianPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Count", 3m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GuardianCard.StasisHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        int count = DynamicVars["Count"].IntValue;
        int currentSlots = Owner.PlayerCombatState?.OrbQueue.Capacity ?? 0;
        if (currentSlots < count)
        {
            await OrbCmd.AddSlots(Owner, count - currentSlots);
        }

        for (int i = 0; i < count; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding || !GuardianMechanics.CanPlaceInStasis(Owner))
                break;

            await GuardianMechanics.ChooseAndPlaceRandomCardInStasisAsync(choiceContext, Owner, choiceCount: 3, canSkip: true);
        }
    }
}
