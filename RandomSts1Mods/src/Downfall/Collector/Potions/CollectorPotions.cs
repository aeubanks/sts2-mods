using Downfall.Collector.Powers;

namespace Downfall.Collector.Potions;

/// <summary>
/// Embalming Oils (DebuffDoublePotion, Rare):
/// Double (Sacred Bark: Triple) the target's stackable debuffs.
/// </summary>
public sealed class DebuffDoublePotion : CollectorPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ExtraCopies", 1m)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        var resolved = CollectorCard.ResolveTarget(Owner, target);
        if (resolved is null || CombatManager.Instance.IsOverOrEnding)
            return;

        int extraCopies = Math.Max(1, DynamicVars["ExtraCopies"].IntValue);
        var debuffs = resolved.Powers
            .Where(p => p.TypeForCurrentAmount == PowerType.Debuff
                        && p.StackType == PowerStackType.Counter
                        && p.Amount != 0)
            .ToList();

        foreach (var debuff in debuffs)
        {
            if (!resolved.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            decimal delta = debuff.Amount * extraCopies;
            if (delta != 0m)
            {
                await PowerCmd.ModifyAmount(choiceContext, debuff, delta, null, null);
            }
        }
    }
}

/// <summary>
/// Soul Extract (MiniCursePotion, Common):
/// Apply 1 Weak, 1 Vulnerable, and 6 Doom.
/// </summary>
public sealed class MiniCursePotion : CollectorPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(1m),
        new PowerVar<VulnerablePower>(1m),
        new PowerVar<CollectorDoomPower>(6m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        CollectorCard.DoomHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        var resolved = CollectorCard.ResolveTarget(Owner, target);
        if (resolved is null || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<WeakPower>(choiceContext, resolved, DynamicVars.Weak.BaseValue, Owner.Creature, null);
        if (resolved.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<VulnerablePower>(choiceContext, resolved, DynamicVars.Vulnerable.BaseValue, Owner.Creature, null);
        if (resolved.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CollectorMechanics.ApplyDoomAsync(choiceContext, resolved, DynamicVars["CollectorDoomPower"].BaseValue, Owner.Creature, null);
    }
}

/// <summary>
/// Reserve Potion (Uncommon):
/// Gain 2 Reserves.
/// </summary>
public sealed class ReservePotion : CollectorPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Reserves", 2m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.ReservesHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CollectorMechanics.GainReservesAsync(choiceContext, Owner, DynamicVars["Reserves"].IntValue);
    }
}

/// <summary>
/// Felwater (TempHPPotion, Common):
/// Gain 8 Temp HP.
/// </summary>
public sealed class TempHPPotion : CollectorPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempHp", 8m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.TempHpHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CollectorMechanics.GainTempHpAsync(choiceContext, Owner.Creature, DynamicVars["TempHp"].BaseValue, null);
    }
}
