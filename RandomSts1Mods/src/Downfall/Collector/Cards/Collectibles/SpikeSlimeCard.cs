namespace Downfall.Collector.Cards.Collectibles;

/// <summary>
/// Spike Slime (Collectible, 1 cost, Skill, Exhaust): Gain 8 (10) Block and 3 (5) Flame Barrier.
/// </summary>
public sealed class SpikeSlimeCard() : CollectibleCard(1, CardType.Skill, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new PowerVar<FlameBarrierPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FlameBarrierPower>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<FlameBarrierPower>(choiceContext, Owner.Creature, DynamicVars[nameof(FlameBarrierPower)].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars[nameof(FlameBarrierPower)].UpgradeValueBy(2m);
    }
}
