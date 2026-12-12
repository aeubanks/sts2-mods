using Downfall.Hermit.Cards;
using Downfall.Hermit.Powers;
using StsCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Hermit.Relics;

public sealed class BlackPowder : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Unpowered | ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HermitCard.DeadOnHoverTip
    ];

    internal async Task OnDeadOnTriggeredAsync(int triggers)
    {
        var combatState = Owner.Creature.CombatState;
        if (combatState is null || triggers <= 0 || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        decimal damage = DynamicVars.Damage.BaseValue;
        var ctx = new ThrowingPlayerChoiceContext();
        for (int i = 0; i < triggers; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding || combatState.HittableEnemies.Count == 0)
                break;

            Flash();
            foreach (var enemy in combatState.HittableEnemies.ToList())
            {
                if (!enemy.IsAlive)
                    continue;

                await CreatureCmd.Damage(
                    ctx,
                    enemy,
                    damage,
                    ValueProp.Unpowered | ValueProp.Move,
                    dealer: Owner.Creature,
                    cardSource: null,
                    cardPlay: null);
            }
        }
    }
}

public sealed class BloodyTooth : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(7m),
        new GoldVar(35)
    ];

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (room.RoomType != RoomType.Elite || !Owner.Creature.IsAlive)
            return;

        Flash();
        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        await PlayerCmd.GainGold(DynamicVars.Gold.IntValue, Owner);
    }
}

public sealed class BrassTacks : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(2m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner.Creature) || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
    }
}

public sealed class CharredGlove : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VigorPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>()
    ];

    public override async Task AfterCardDrawn(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool fromHandDraw)
    {
        if (card.Owner != Owner
            || card.Type != CardType.Curse
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature, DynamicVars[nameof(VigorPower)].BaseValue, Owner.Creature, null);
    }
}

public sealed class ClaspedLocket : HermitRelic
{
    private bool _triggeredThisTurn;

    public override RelicRarity Rarity => RelicRarity.Starter;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
        new IntVar("Injuries", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromCard<StsCards.Injury>()
    ];

    public override async Task AfterObtained()
    {
        var oldLocket = Owner.Relics.OfType<OldLocket>().FirstOrDefault();
        if (oldLocket is not null)
        {
            await RelicCmd.Remove(oldLocket);
        }

        int injuries = DynamicVars["Injuries"].IntValue;
        for (int i = 0; i < injuries; i++)
        {
            var injury = Owner.RunState.CreateCard<StsCards.Injury>(Owner);
            await CardPileCmd.Add(injury, PileType.Deck);
        }
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Creature.Side)
        {
            _triggeredThisTurn = false;
            Status = RelicStatus.Active;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisTurn = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override async Task AfterCardDrawn(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool fromHandDraw)
    {
        if (_triggeredThisTurn
            || card.Owner != Owner
            || card.Type != CardType.Curse
            || card.Pile?.Type != PileType.Hand
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisTurn = true;
        Status = RelicStatus.Normal;
        Flash();
        await CardCmd.Exhaust(choiceContext, card);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
    }
}

public sealed class Horseshoe : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<FrailPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public override bool TryModifyPowerAmountReceived(
        PowerModel canonicalPower,
        Creature target,
        decimal amount,
        Creature? applier,
        out decimal modifiedAmount)
    {
        if (target == Owner.Creature
            && amount > 0m
            && canonicalPower is WeakPower or FrailPower or VulnerablePower)
        {
            modifiedAmount = Math.Max(0m, amount - 1m);
            return true;
        }

        modifiedAmount = amount;
        return false;
    }

    public override Task AfterModifyingPowerAmountReceived(PowerModel power)
    {
        if (power.Owner == Owner.Creature)
        {
            Flash();
        }
        return Task.CompletedTask;
    }
}

public sealed class OldLocket : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<ClaspedLocket>();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<MementoCard>()
    ];

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player != Owner || combatState.RoundNumber != 1)
            return;

        Flash();
        var memento = combatState.CreateCard<MementoCard>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(memento, PileType.Hand, Owner, CardPilePosition.Top);
    }
}

public sealed class PetGhost : HermitRelic
{
    private bool _usedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Shop;

    public override Task BeforeCombatStart()
    {
        _usedThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _usedThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override decimal ModifyHpLostAfterOstyLate(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        DamagePreviewTiming timing)
    {
        if (CombatManager.Instance.IsInProgress
            && target == Owner.Creature
            && !_usedThisCombat
            && target.CurrentHp > 0
            && amount >= target.CurrentHp)
        {
            return 0m;
        }

        return amount;
    }

    public override Task AfterModifyingHpLostAfterOsty()
    {
        if (!_usedThisCombat)
        {
            _usedThisCombat = true;
            Status = RelicStatus.Disabled;
            Flash();
        }
        return Task.CompletedTask;
    }
}

public sealed class RedScarf : HermitRelic
{
    private HashSet<(Creature Target, ModelId PowerId)>? _pendingNewDebuffs;
    private HashSet<(Creature Target, ModelId PowerId)> PendingNewDebuffs => _pendingNewDebuffs ??= [];

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(3m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _pendingNewDebuffs = null;
    }

    public override Task BeforeCombatStart()
    {
        _pendingNewDebuffs?.Clear();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _pendingNewDebuffs?.Clear();
        return Task.CompletedTask;
    }

    public override Task BeforePowerAmountChanged(
        PowerModel power,
        decimal amount,
        Creature target,
        Creature? applier,
        CardModel? cardSource)
    {
        if (applier == Owner.Creature
            && target != Owner.Creature
            && target.Side != Owner.Creature.Side
            && ((power.Type == PowerType.Debuff && amount > 0m)
                || (power.Type == PowerType.Buff && power.AllowNegative && amount < 0m))
            && !target.HasPower(power.Id)
            && !target.HasPower<ArtifactPower>())
        {
            PendingNewDebuffs.Add((target, power.Id));
        }

        return Task.CompletedTask;
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (applier != Owner.Creature || _pendingNewDebuffs is null || !_pendingNewDebuffs.Remove((power.Owner, power.Id)))
            return;

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (power.Owner.HasPower(power.Id))
        {
            Flash();
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
        }
    }
}

public sealed class RyeStalk : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(1)
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner.Creature
            || result.UnblockedDamage <= 0
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState?.CurrentSide != CombatSide.Enemy
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
    }
}

public sealed class Spyglass : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ConcentratedPower>(),
        HoverTipFactory.ForEnergy(this)
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner.Creature)
            || !Owner.Creature.IsAlive
            || !Owner.Creature.HasPower<ConcentratedPower>()
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature, DynamicVars.Energy.IntValue, Owner.Creature, null);
    }
}

public sealed class StraightRazor : HermitRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(15m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Transform)
    ];

    public override async Task BeforeCardRemoved(CardModel card)
    {
        if (card.Owner != Owner || card.Pile?.Type != PileType.Deck || !Owner.Creature.IsAlive)
            return;

        Flash();
        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner
            || oldPileType != PileType.Deck
            || card.Pile?.Type != PileType.Deck
            || !Owner.Creature.IsAlive)
        {
            return;
        }

        Flash();
        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
    }
}
