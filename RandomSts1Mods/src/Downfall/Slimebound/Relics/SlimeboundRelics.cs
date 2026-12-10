using Downfall.Slimebound.Cards;
using Downfall.Slimebound.Orbs;
using Downfall.Slimebound.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Slimebound.Relics;

public abstract class HeartOfGooRelic : SlimeRelic, IGoopConsumedListener
{
    private bool _inCombat;
    private int _remainingHeal;

    protected abstract int HealPerConsumeAmount { get; }
    protected abstract int MaxHealPerCombatAmount { get; }

    public override RelicRarity Rarity => RelicRarity.Starter;
    public override bool ShowCounter => _inCombat;
    public override int DisplayAmount => _remainingHeal;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(HealPerConsumeAmount),
        new IntVar("Cap", MaxHealPerCombatAmount)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _inCombat = false;
        _remainingHeal = 0;
    }

    public override Task BeforeCombatStart()
    {
        _inCombat = true;
        _remainingHeal = MaxHealPerCombatAmount;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _inCombat = false;
        _remainingHeal = 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public async Task OnGoopConsumedAsync(PlayerChoiceContext choiceContext, Creature target, int consumedAmount)
    {
        if (!_inCombat || _remainingHeal <= 0 || !Owner.Creature.IsAlive)
            return;

        int heal = Math.Min(HealPerConsumeAmount, _remainingHeal);
        _remainingHeal -= heal;
        if (_remainingHeal <= 0)
        {
            Status = RelicStatus.Disabled;
        }
        InvokeDisplayAmountChanged();
        Flash();
        await CreatureCmd.Heal(Owner.Creature, heal);
    }
}

/// <summary>
/// Heart of Goo (Starter): Whenever you consume Goop, heal 2 HP (up to 8 HP per combat).
/// Upgrades via Touch of Orobas into Black Heart of Goo (AbsorbEndCombatUpgraded).
/// </summary>
public sealed class AbsorbEndCombat : HeartOfGooRelic
{
    protected override int HealPerConsumeAmount => 2;
    protected override int MaxHealPerCombatAmount => 8;

    public override RelicModel GetUpgradeReplacement() =>
        ModelDb.Relic<AbsorbEndCombatUpgraded>();
}

/// <summary>
/// Black Heart of Goo (Touch of Orobas upgrade of Heart of Goo):
/// Whenever you consume Goop, heal 3 HP (up to 15 HP per combat).
/// Uses RelicRarity.Starter so it is automatically excluded from normal relic pools.
/// </summary>
public sealed class AbsorbEndCombatUpgraded : HeartOfGooRelic
{
    protected override int HealPerConsumeAmount => 3;
    protected override int MaxHealPerCombatAmount => 15;
}

public sealed class AggressiveSlimeRelic : SlimeRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.SplitHoverTip,
        HoverTipFactory.FromOrb<AttackSlime>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState?.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await SlimeMechanics.SplitSlimeAsync<AttackSlime>(choiceContext, Owner);
    }
}

public sealed class MaxSlimesRelic : SlimeRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Slots", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.SplitHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState?.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await OrbCmd.AddSlots(Owner, DynamicVars["Slots"].IntValue);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await SlimeMechanics.SpawnNormalSlimeAsync(choiceContext, Owner);
        }
    }
}

public sealed class PotencyRelic : SlimeRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PotencyPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.PotencyHoverTip
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Creature.Side
            || combatState.RoundNumber != 1
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<PotencyPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["PotencyPower"].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class PreparedRelic : SlimeRelic
{
    private bool _isArmed;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    [SavedProperty]
    public bool IsArmed
    {
        get => _isArmed;
        set
        {
            AssertMutable();
            _isArmed = value;
            Status = _isArmed ? RelicStatus.Active : RelicStatus.Normal;
        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Prepare>()
    ];

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is RestSiteRoom)
        {
            Flash();
            IsArmed = true;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || Owner.Creature.CombatState is not { RoundNumber: 1 } combatState
            || !IsArmed
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        IsArmed = false;
        Flash();
        var prepare = combatState.CreateCard<Prepare>(Owner);
        prepare.EnergyCost.SetThisTurn(0, reduceOnly: true);
        await CardPileCmd.AddGeneratedCardToCombat(prepare, PileType.Hand, Owner);
    }
}

public sealed class SelfDamagePreventRelic : SlimeRelic, ITackleSelfDamageModifier
{
    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Reduction", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.TackleHoverTip
    ];

    public int ModifyTackleSelfDamage(int currentDamage) =>
        Math.Max(0, currentDamage - DynamicVars["Reduction"].IntValue);
}

public sealed class SlimedSkullRelic : SlimeRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<AcidTonguePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip
    ];

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Creature.Side
            || combatState.RoundNumber != 1
            || !participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<AcidTonguePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["AcidTonguePower"].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class SlimedTailRelic : SlimeRelic, ISlimeSplitListener
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(3m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.SplitHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public async Task OnSlimeSplitAsync(PlayerChoiceContext choiceContext, SlimeOrb slime)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }
}

public sealed class StickyStick : SlimeRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(3m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner != Owner
            || card.Type is not (CardType.Status or CardType.Curse)
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }
}
