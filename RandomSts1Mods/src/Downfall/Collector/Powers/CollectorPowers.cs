using BaseLib.Hooks;
using Downfall.Collector.Cards;
using Downfall.Core;
using Godot;
using MegaCrit.Sts2.Core.Hooks;

namespace Downfall.Collector.Powers;

/// <summary>
/// Gaining Card (AddCopyNextTurnPower): At the start of your next turn, add stored card copy/copies into your hand.
/// Supports multiple queued cards cleanly on a single PowerModel instance.
/// </summary>
public sealed class AddCopyNextTurnPower : CollectorPower
{
    private List<CardModel> _queuedCards = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("CardNames", "a card")
    ];

    public void QueueCard(CardModel card)
    {
        AssertMutable();
        _queuedCards.Add(card.CreateClone());
        UpdateCardNamesVar();
    }

    private void UpdateCardNamesVar()
    {
        if (DynamicVars["CardNames"] is StringVar sv)
        {
            sv.StringValue = _queuedCards.Count > 0
                ? string.Join(", ", _queuedCards.Select(c => c.Title))
                : "a card";
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _queuedCards = [.. _queuedCards.Select(c => c.CreateClone())];
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var toAdd = _queuedCards.ToList();
        _queuedCards.Clear();
        Flash();
        await PowerCmd.Remove(this);

        if (CombatState is null || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        foreach (var copy in toAdd)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, player);
        }
    }
}

/// <summary>
/// Can't Touch This (CantTouchThisPower): Whenever you fully block an attack, apply Amount Doom to the attacker.
/// </summary>
public sealed class CantTouchThisPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.DoomHoverTip
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner
            || !props.IsPoweredAttack()
            || result.UnblockedDamage > 0
            || result.BlockedDamage <= 0
            || dealer is not { IsAlive: true }
            || dealer.Side == Owner.Side
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CollectorMechanics.ApplyDoomAsync(choiceContext, dealer, Amount, Owner, null);
    }
}

/// <summary>
/// Demise (DemisePower): Prevents Doom from being removed the next Amount time(s) it triggers
/// while the creature is not Afflicted (decrements by 1 each time).
/// </summary>
public sealed class CollectorDemisePower : CollectorPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.DoomHoverTip,
        CollectorCard.AfflictedHoverTip
    ];
}

/// <summary>
/// Doom (DoomPower): At the start of its turn, the creature loses HP equal to Doom (+6 if Jade Ring is held),
/// removing Doom unless it is Afflicted (has both Weak and Vulnerable) or has DemisePower (which decrements by 1).
/// </summary>
public sealed class CollectorDoomPower : CollectorPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("EffectiveDamage", 0m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.AfflictedHoverTip
    ];

    public int EffectiveDamage =>
        Amount > 0 ? Amount + CollectorMechanics.GetDoomDamageBonus(Owner?.CombatState) : 0;

    private void RefreshEffectiveDamageVar()
    {
        if (IsMutable)
            DynamicVars["EffectiveDamage"].BaseValue = EffectiveDamage;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshEffectiveDamageVar();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power == this)
            RefreshEffectiveDamageVar();
        return Task.CompletedTask;
    }

    public override IEnumerable<HealthBarForecastSegment> GetHealthBarForecastSegments(HealthBarForecastContext context)
    {
        if (context.Creature != Owner || EffectiveDamage <= 0)
            return [];

        return
        [
            new HealthBarForecastSegment(
                EffectiveDamage,
                new Color(0.62f, 0.25f, 0.85f, 1.0f),
                HealthBarForecastDirection.FromRight)
        ];
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int damage = EffectiveDamage;
        if (damage <= 0)
            return;

        var target = Owner;
        var dealer = Applier ?? Owner;

        Flash();

        // Update/remove Doom or Demise BEFORE dealing damage to avoid death/revive re-entrancy.
        if (!CollectorMechanics.IsAfflicted(target))
        {
            var demise = target.GetPower<CollectorDemisePower>();
            if (demise is not null)
                await PowerCmd.Decrement(demise);
            else
                await PowerCmd.Remove(this);
        }

        if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.Damage(
                choiceContext,
                target,
                damage,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer);
        }
    }
}

/// <summary>
/// Crackle (CracklePower, applied by Pyromancy): At the start of your turn, gain Amount Reserve(s).
/// </summary>
public sealed class CracklePower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.ReservesHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CollectorMechanics.GainReservesAsync(choiceContext, player, Amount);
    }
}

/// <summary>
/// Dark Lord Form (DarkLordFormPower): At the start of your turn, play You Are Mine on a random enemy.
/// </summary>
public sealed class DarkLordFormPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<YouAreMine>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatState is null
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var target = CollectorCard.ResolveTarget(player, null);
            if (target is null)
                break;

            var copy = CombatState.CreateCard<YouAreMine>(player);
            await CardCmd.AutoPlay(choiceContext, copy, target);
            if (copy.Pile is not null && !CombatManager.Instance.IsOverOrEnding)
                await CardPileCmd.RemoveFromCombat(copy);
        }
    }
}

/// <summary>
/// Dark Lord Form+ (DarkLordFormPowerPlus): At the start of your turn, play You Are Mine+ on a random enemy.
/// </summary>
public sealed class DarkLordFormPowerPlus : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<YouAreMine>(upgrade: true)
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatState is null
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var target = CollectorCard.ResolveTarget(player, null);
            if (target is null)
                break;

            var copy = CombatState.CreateCard<YouAreMine>(player);
            CardCmd.Upgrade(copy);
            await CardCmd.AutoPlay(choiceContext, copy, target);
            if (copy.Pile is not null && !CombatManager.Instance.IsOverOrEnding)
                await CardPileCmd.RemoveFromCombat(copy);
        }
    }
}

/// <summary>
/// Feel My Pain (FeelMyPainPower): Whenever you Exhaust a card, a random enemy loses Amount HP.
/// </summary>
public sealed class FeelMyPainPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var target = CollectorCard.ResolveTarget(Owner.Player!, null);
        if (target is null)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            target,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            Owner);
    }
}

/// <summary>
/// Finalized (HealIfDieThisTurnPower): When this enemy dies, heal the Collector for Amount HP.
/// </summary>
public sealed class HealIfDieThisTurnPower : CollectorPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner || wasRemovalPrevented || Amount <= 0)
            return;

        var healer = Applier is { IsAlive: true }
            ? Applier
            : CombatState?.Players.FirstOrDefault(p => p.Creature.IsAlive)?.Creature;
        if (healer is null)
            return;

        Flash();
        await CreatureCmd.Heal(healer, Amount);
    }
}

/// <summary>
/// Karma (KarmaPower): At the end of your turn, gain Amount Block, plus Amount more for each Afflicted enemy.
/// Combines Karma.java's equal Metallicize + Afflicted Block into a single clean power (StS 2 has no MetallicizePower).
/// </summary>
public sealed class KarmaPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        CollectorCard.AfflictedHoverTip
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side
            || !participants.Contains(Owner)
            || Amount <= 0
            || !Owner.IsAlive
            || CombatState is null
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int afflictedEnemies = CombatState.HittableEnemies.Count(CollectorMechanics.IsAfflicted);
        int totalBlock = Amount * (1 + afflictedEnemies);
        Flash();
        await CreatureCmd.GainBlock(Owner, totalBlock, ValueProp.Unpowered, null);
    }
}

/// <summary>
/// Scorched (LanternFlarePower): At the end of its turn, gains Amount Doom.
/// </summary>
public sealed class LanternFlarePower : CollectorPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.DoomHoverTip
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side
            || !participants.Contains(Owner)
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CollectorMechanics.ApplyDoomAsync(choiceContext, Owner, Amount, Applier, null);
    }
}

/// <summary>
/// Deathmarked (LoseHpNextTurnPower): At the end of its turn, loses Amount HP and removes itself.
/// </summary>
public sealed class LoseHpNextTurnPower : CollectorPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side
            || !participants.Contains(Owner)
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int loss = Amount;
        var owner = Owner;
        Flash();
        await PowerCmd.Remove(this);

        if (owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.Damage(
                choiceContext,
                owner,
                loss,
                ValueProp.Unblockable | ValueProp.Unpowered,
                null,
                null);
        }
    }
}

/// <summary>
/// Thimble Helm (MoreBlockWithTempHPPower): While you have Temp HP, cards grant Amount additional Block.
/// </summary>
public sealed class MoreBlockWithTempHPPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.TempHpHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override decimal ModifyBlockAdditive(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner
            && cardSource is not null
            && props.IsPoweredCardOrMonsterMoveBlock()
            && Amount > 0
            && Owner.GetPowerAmount<DownfallTempHpPower>() > 0)
        {
            return Amount;
        }
        return 0m;
    }
}

/// <summary>
/// Doomed Attack (NextAttackAppliesDoomPower): Your next Attack this turn also applies Amount Doom.
/// </summary>
public sealed class NextAttackAppliesDoomPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.DoomHoverTip
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Attack
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int doomAmount = Amount;
        Flash();
        await PowerCmd.Remove(this);

        if (CombatState is null || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        List<Creature> targets = cardPlay.Target is not null
            ? (cardPlay.Target.IsAlive ? [cardPlay.Target] : [])
            : CombatState.HittableEnemies.Where(e => e.IsAlive).ToList();

        foreach (var target in targets)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!target.IsAlive)
                continue;
            await CollectorMechanics.ApplyDoomAsync(choiceContext, target, doomAmount, Owner, cardPlay.Card);
        }
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == Owner.Side
            && participants.Contains(Owner)
            && Owner.IsAlive
            && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// Double Up (NextCollectedTwicePower): Your next Amount Collected card(s) played this turn are played twice.
/// </summary>
public sealed class NextCollectedTwicePower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.CollectedHoverTip
    ];

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner.Creature != Owner || card is not CollectibleCard || Amount <= 0)
            return playCount;

        return playCount + 1;
    }

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        Flash();
        await PowerCmd.Decrement(this);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == Owner.Side && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// Next Turn Reserve (NextTurnReservePower): At the start of your next turn, gain Amount Reserve(s).
/// </summary>
public sealed class NextTurnReservePower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.ReservesHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int amount = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await CollectorMechanics.GainReservesAsync(choiceContext, player, amount);
    }
}

/// <summary>
/// Omen (OmenPower): Whenever you play a Collected card, gain Amount Strength.
/// </summary>
public sealed class OmenPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.CollectedHoverTip,
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card is not CollectibleCard
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

/// <summary>
/// Marker interface for cards (e.g. Finger of Death) whose Energy cost must be paid strictly from Reserves.
/// </summary>
public interface IReservesOnlyCard;

/// <summary>
/// Reserves (ReservesPower): Persistent extra Energy stored across turns.
/// Uses the exact algebraic identity R_new = min(R, (E + R) - spent):
/// GainReservesAsync adds Amount to both ReservesPower and pcs.Energy so regular Energy is spent first
/// and Reserves automatically cover any shortfall (including X-cost cards).
/// </summary>
public sealed class ReservesPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private async Task ClampToCurrentEnergyAsync()
    {
        if (Owner?.Player?.PlayerCombatState is not { } pcs
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (pcs.Energy < Amount)
        {
            int deficit = Amount - Math.Max(0, pcs.Energy);
            if (deficit >= Amount)
                await PowerCmd.Remove(this);
            else if (deficit > 0)
                await PowerCmd.ModifyAmount(new ThrowingPlayerChoiceContext(), this, -deficit, null, null);
        }
    }

    public override async Task AfterEnergySpent(CardModel card, int amount)
    {
        if (card.Owner != Owner.Player)
            return;

        if (card is IReservesOnlyCard && amount > 0 && Amount > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            int deduct = Math.Min(amount, Amount);
            if (deduct >= Amount)
            {
                await PowerCmd.Remove(this);
                return;
            }
            await PowerCmd.ModifyAmount(new ThrowingPlayerChoiceContext(), this, -deduct, null, null);
        }

        await ClampToCurrentEnergyAsync();
    }

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player)
            return;

        await ClampToCurrentEnergyAsync();
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner))
            return;

        await ClampToCurrentEnergyAsync();
    }

    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || Owner.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        // Only add Reserves back onto reset turn Energy when Energy actually reset;
        // if Ice Cream / ShouldPlayerResetEnergy == false, AddMaxEnergyToCurrent() already preserved E + R.
        if (Hook.ShouldPlayerResetEnergy(combatState, player))
        {
            Flash();
            await PlayerCmd.GainEnergy(Amount, player);
        }
    }
}

/// <summary>
/// Shooting Star (ShootingStarPower): The first Amount time(s) you Pyre an Attack each turn,
/// add a copy of it into your hand. It costs 0 until played.
/// </summary>
public sealed class ShootingStarPower : CollectorPower, IOnPyreListener
{
    private int _pyresThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.PyreHoverTip
    ];

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == Owner.Player)
            _pyresThisTurn = 0;
        return Task.CompletedTask;
    }

    public async Task OnPyreAsync(PlayerChoiceContext choiceContext, Player player, CardModel pyredCard)
    {
        if (player != Owner.Player
            || pyredCard.Type != CardType.Attack
            || _pyresThisTurn >= Amount
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _pyresThisTurn++;
        Flash();
        var copy = pyredCard.CreateClone();
        if (!copy.EnergyCost.CostsX)
            copy.EnergyCost.SetUntilPlayed(0);
        await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, player);
    }
}

/// <summary>
/// Empower (StrengthOverTurnsPower): At the start of your next Amount turn(s), gain Strength.
/// Tracks an exact per-turn gain queue so overlapping Empower / Cultist stacks resolve accurately.
/// </summary>
public sealed class StrengthOverTurnsPower : CollectorPower
{
    private List<int> _turnGains = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("StrengthPerTurn", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public static async Task<StrengthOverTurnsPower?> ApplyAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        int turns,
        int strengthPerTurn,
        CardModel? cardSource)
    {
        if (turns <= 0 || strengthPerTurn <= 0 || !target.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return null;

        var existing = target.GetPower<StrengthOverTurnsPower>();
        if (existing is null)
        {
            var created = await PowerCmd.Apply<StrengthOverTurnsPower>(choiceContext, target, turns, target, cardSource);
            created?.AddSchedule(turns, strengthPerTurn);
            return created;
        }

        int delta = Math.Max(0, turns - existing.Amount);
        if (delta > 0)
        {
            await PowerCmd.Apply<StrengthOverTurnsPower>(choiceContext, target, delta, target, cardSource);
        }
        else
        {
            existing.Flash();
        }
        existing.AddSchedule(turns, strengthPerTurn);
        return existing;
    }

    private void AddSchedule(int turns, int strengthPerTurn)
    {
        AssertMutable();
        while (_turnGains.Count < turns)
            _turnGains.Add(0);
        for (int i = 0; i < turns; i++)
            _turnGains[i] += strengthPerTurn;

        RefreshDisplayVar();
    }

    private void RefreshDisplayVar()
    {
        DynamicVars["StrengthPerTurn"].BaseValue = _turnGains.Count > 0 ? _turnGains[0] : 1;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _turnGains = [.. _turnGains];
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int gain;
        if (_turnGains.Count > 0)
        {
            gain = _turnGains[0];
            _turnGains.RemoveAt(0);
        }
        else
        {
            gain = Math.Max(1, DynamicVars["StrengthPerTurn"].IntValue);
        }

        RefreshDisplayVar();
        Flash();
        if (gain > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, gain, Owner, null);
        }

        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

/// <summary>
/// Suffering (SufferingPower): Whenever you apply Weak or Vulnerable to an enemy, also apply Amount Doom to them.
/// </summary>
public sealed class SufferingPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        CollectorCard.DoomHoverTip
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (amount <= 0m
            || power is not (WeakPower or VulnerablePower)
            || applier != Owner
            || !power.Owner.IsEnemy
            || !power.Owner.IsAlive
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CollectorMechanics.ApplyDoomAsync(choiceContext, power.Owner, Amount, Owner, null);
    }
}

public enum TorchHeadChannel
{
    RandomDoom,
    AoeDamage,
    Block,
    Poison,
    Draw
}

/// <summary>
/// Torch Head (TorchHeadPower): Whenever you play an Attack while you have Temp HP,
/// triggers all accumulated Torch Head channels (Random Doom, AoE Damage, Block, Random Poison, Draw).
/// </summary>
public sealed class TorchHeadPower : CollectorPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("RandomDoom", 0m),
        new IntVar("AoeDamage", 0m),
        new IntVar("BlockAmt", 0m),
        new IntVar("PoisonAmt", 0m),
        new IntVar("DrawAmt", 0m),
        new StringVar("EffectsText", "No active effects.")
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectorCard.TempHpHoverTip,
        CollectorCard.DoomHoverTip
    ];

    public static async Task<TorchHeadPower?> AddChannelAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        TorchHeadChannel channel,
        int amount,
        CardModel? cardSource)
    {
        if (amount <= 0 || !target.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return null;

        var existing = target.GetPower<TorchHeadPower>();
        if (existing is null)
        {
            existing = await PowerCmd.Apply<TorchHeadPower>(choiceContext, target, 1m, target, cardSource);
        }
        else
        {
            existing.Flash();
        }
        existing?.AddChannel(channel, amount);
        return existing;
    }

    public void AddChannel(TorchHeadChannel channel, int amount)
    {
        AssertMutable();
        if (amount <= 0)
            return;

        string key = channel switch
        {
            TorchHeadChannel.RandomDoom => "RandomDoom",
            TorchHeadChannel.AoeDamage => "AoeDamage",
            TorchHeadChannel.Block => "BlockAmt",
            TorchHeadChannel.Poison => "PoisonAmt",
            TorchHeadChannel.Draw => "DrawAmt",
            _ => "RandomDoom"
        };

        DynamicVars[key].BaseValue += amount;
        RefreshEffectsText();
    }

    private void RefreshEffectsText()
    {
        var lines = new List<string>();
        int doom = DynamicVars["RandomDoom"].IntValue;
        int aoe = DynamicVars["AoeDamage"].IntValue;
        int block = DynamicVars["BlockAmt"].IntValue;
        int poison = DynamicVars["PoisonAmt"].IntValue;
        int draw = DynamicVars["DrawAmt"].IntValue;

        if (doom > 0)
            lines.Add($"Apply [blue]{doom}[/blue] [gold]Doom[/gold] to a random enemy.");
        if (poison > 0)
            lines.Add($"Apply [blue]{poison}[/blue] [gold]Poison[/gold] to a random enemy.");
        if (aoe > 0)
            lines.Add($"Deal [blue]{aoe}[/blue] damage to ALL enemies.");
        if (block > 0)
            lines.Add($"Gain [blue]{block}[/blue] [gold]Block[/gold].");
        if (draw > 0)
            lines.Add($"Draw [blue]{draw}[/blue] {(draw == 1 ? "card" : "cards")}.");

        if (DynamicVars["EffectsText"] is StringVar sv)
            sv.StringValue = lines.Count > 0 ? string.Join("\n", lines) : "No active effects.";
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Attack
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || CombatState is null
            || Owner.GetPowerAmount<DownfallTempHpPower>() <= 0)
        {
            return;
        }

        int doom = DynamicVars["RandomDoom"].IntValue;
        int aoe = DynamicVars["AoeDamage"].IntValue;
        int block = DynamicVars["BlockAmt"].IntValue;
        int poison = DynamicVars["PoisonAmt"].IntValue;
        int draw = DynamicVars["DrawAmt"].IntValue;

        if (doom <= 0 && aoe <= 0 && block <= 0 && poison <= 0 && draw <= 0)
            return;

        Flash();

        if (doom > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var tar = CollectorCard.ResolveTarget(Owner.Player!, null);
            if (tar is not null)
                await CollectorMechanics.ApplyDoomAsync(choiceContext, tar, doom, Owner, null);
        }

        if (aoe > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var enemies = CombatState.HittableEnemies.Where(e => e.IsAlive).ToList();
            if (enemies.Count > 0)
            {
                await CreatureCmd.Damage(choiceContext, enemies, aoe, ValueProp.Unpowered, Owner);
            }
        }

        if (block > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Owner, block, ValueProp.Unpowered, null);
        }

        if (poison > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var tar = CollectorCard.ResolveTarget(Owner.Player!, null);
            if (tar is not null)
                await PowerCmd.Apply<PoisonPower>(choiceContext, tar, poison, Owner, null);
        }

        if (draw > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, draw, Owner.Player!);
        }
    }
}
