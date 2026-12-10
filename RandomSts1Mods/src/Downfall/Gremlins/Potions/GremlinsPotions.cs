namespace Downfall.Gremlins.Potions;

public sealed class EauDeGremPotion : GremlinPotion
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new RepeatVar(2)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState)
            return;

        int times = DynamicVars.Repeat.IntValue;
        foreach (var kind in GremlinMob.AllKinds)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await GremlinMob.TriggerBonusAsync(Owner, combatState, choiceContext, kind, times);
        }
    }
}

public sealed class NecromancyPotion : GremlinPotion
{
    public override PotionRarity Rarity => PotionRarity.Rare;
    public override PotionUsage Usage => PotionUsage.AnyTime;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("HealPercent", 50m)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive)
            return;

        int healAmt = Math.Max(1, (int)(Owner.Creature.MaxHp * DynamicVars["HealPercent"].BaseValue / 100m));
        if (Owner.Character is TheGremlins && GremlinMob.CanResurrect(Owner))
        {
            GremlinMob.ResurrectRandom(Owner, healAmt, preferCombatRng: Owner.Creature.CombatState is not null);
            return;
        }

        await CreatureCmd.Heal(Owner.Creature, healAmt);
        if (Owner.Character is TheGremlins)
        {
            GremlinMob.SyncFrontHpFromCreature(Owner);
        }
    }
}

public sealed class SwapPotion : GremlinPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GremlinCard.SwapHoverTip
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is { } combatState)
        {
            await GremlinMob.SwapRandomAsync(Owner, combatState, choiceContext);
        }
    }
}

public sealed class WizPotion : GremlinPotion
{
    public override PotionRarity Rarity => PotionRarity.Common;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VigorPower>(10m)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        await PowerCmd.Apply<VigorPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(VigorPower)].BaseValue,
            Owner.Creature,
            null);
    }
}
