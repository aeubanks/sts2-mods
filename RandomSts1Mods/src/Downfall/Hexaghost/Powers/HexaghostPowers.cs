using Downfall.Core;
using Downfall.Hexaghost.Cards;
using Downfall.Hexaghost.Orbs;

namespace Downfall.Hexaghost.Powers;

/// <summary>
/// Doomsday (ApocalypticArmorPower): The next time at least Amount Ghostflames are Ignited,
/// consume this power and take an extra turn via HexaTimeStopPower.
/// </summary>
public sealed class ApocalypticArmorPower : HexaPower, IGhostflameIgniteListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IgniteHoverTip,
        HexaCard.GhostflameHoverTip
    ];

    public async Task OnGhostflameIgnitedAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        GhostflameOrb ghostflame,
        int ignitedCount)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || !Owner.Powers.Contains(this)
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (ignitedCount >= Amount)
        {
            Flash();
            await PowerCmd.Remove(this);
            if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await PowerCmd.Apply<HexaTimeStopPower>(choiceContext, Owner, 1m, Owner, null);
        }
    }
}

/// <summary>
/// Doom's Arrival (HexaTimeStopPower): At the end of your turn, immediately take another turn
/// via StS 2's native ShouldTakeExtraTurn / AfterTakingExtraTurn hooks.
/// </summary>
public sealed class HexaTimeStopPower : HexaPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldTakeExtraTurn(Player player)
    {
        return player == Owner.Player && Amount > 0;
    }

    public override async Task AfterTakingExtraTurn(Player player)
    {
        if (player != Owner.Player || Amount <= 0 || !Owner.Powers.Contains(this))
            return;

        Flash();
        await PowerCmd.Decrement(this);
    }
}

/// <summary>
/// Extra Crispy: Whenever Soulburn detonates on an enemy, apply Amount Soulburn to them after detonation.
/// </summary>
public sealed class CrispyPower : HexaPower, ISoulburnDetonatedListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.SoulburnHoverTip
    ];

    public async Task OnSoulburnDetonatedAsync(PlayerChoiceContext choiceContext, Creature target, int damage)
    {
        if (!Owner.IsAlive
            || !target.IsAlive
            || target.Side == Owner.Side
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await HexaMechanics.ApplySoulburnAsync(choiceContext, target, Amount, Owner);
    }
}

/// <summary>
/// Intensity: Increases (or decreases when negative) the damage, Soulburn, and Block
/// applied by Ghostflames when Ignited.
/// </summary>
public sealed class EnhancePower : HexaPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool AllowNegative => true;

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power == this && Owner.Player is { } player)
            HexaMechanics.RefreshGhostflameVisuals(player);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (oldOwner.Player is { } player)
            HexaMechanics.RefreshGhostflameVisuals(player);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Hexaburn (InfernoPotionPower): Ghostflame ignition effects affect ALL enemies
/// and trigger Amount times.
/// </summary>
public sealed class FlameAffectAllEnemiesPower : HexaPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}

/// <summary>
/// Into Shadow (FuturePower): Whenever you Retract, your next Amount card(s) cost 0 and Exhaust.
/// </summary>
public sealed class FuturePower : HexaPower, IGhostflameRetractListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.RetractHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public async Task OnGhostflameRetractedAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<PlayCardAndExhaustPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

/// <summary>
/// Shadowy Shift (PlayCardAndExhaustPower): Your next Amount non-autoplay card(s) cost 0 and Exhaust.
/// </summary>
public sealed class PlayCardAndExhaustPower : HexaPower
{
    private HashSet<CardModel>? _consumingCards;
    private HashSet<CardModel> ConsumingCards => _consumingCards ??= [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _consumingCards = null;
    }

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        int activeCount = _consumingCards?.Count ?? 0;
        if (card.Owner == Owner.Player
            && !card.EnergyCost.CostsX
            && Amount > activeCount)
        {
            modifiedCost = 0m;
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        bool alreadyConsuming = _consumingCards?.Contains(card) == true;
        int activeCount = _consumingCards?.Count ?? 0;
        if (card.Owner == Owner.Player
            && !isAutoPlay
            && !card.EnergyCost.CostsX
            && (alreadyConsuming || Amount > activeCount))
        {
            if (!alreadyConsuming)
                ConsumingCards.Add(card);
            if (card.Type != CardType.Power)
                location.pileType = PileType.Exhaust;
        }

        return location;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.IsAutoPlay
            || !cardPlay.IsLastInSeries
            || _consumingCards is null
            || !_consumingCards.Remove(cardPlay.Card))
        {
            return;
        }

        if (Owner.IsAlive && Owner.Powers.Contains(this) && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
    }
}

/// <summary>
/// Gifts from Beyond (GiftsFromTheDeadPower): At the start of your turn, add Amount random
/// Afterlife card(s) to your Hand.
/// </summary>
public sealed class GiftsFromTheDeadPower : HexaPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.AfterlifeHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || Owner.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var candidates = ModelDb.CardPool<HexaCardPool>()
            .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
            .Where(c => c is HexaCard { HasAfterlife: true }
                && c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .ToList();

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            CardModel canonical = candidates.Count > 0
                ? player.RunState.Rng.CombatCardGeneration.NextItem(candidates)!
                : ModelDb.Card<Sear>();

            var generated = combatState.CreateCard(canonical, player);
            await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Hand, player);
        }
    }
}

/// <summary>
/// Here and Now (Energy portion): At the start of your turn, gain Amount Energy.
/// </summary>
public sealed class HexaEnergyPerTurnPower : HexaPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PlayerCmd.GainEnergy(Amount, player);
    }
}

/// <summary>
/// Here and Now (Extinguish portion): At the end of your turn, Extinguish the active Ghostflame
/// instead of Advancing.
/// </summary>
public sealed class StopFromAdvancingPower : HexaPower, IStopAdvanceProvider
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.ExtinguishHoverTip,
        HexaCard.GhostflameHoverTip
    ];

    public bool PreventsEndTurnAdvance(Player player) => player == Owner.Player;
}

/// <summary>
/// Infernal Form (HexalevelPower): At the start of your turn, gain Amount Intensity.
/// </summary>
public sealed class HexalevelPower : HexaPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IntensityHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<EnhancePower>(choiceContext, Owner, Amount, Owner, null);
    }
}

/// <summary>
/// Living Bomb: The next time this creature's Soulburn detonates, it affects ALL enemies.
/// Consumed on detonation.
/// </summary>
public sealed class LivingBombPower : HexaPower, ISoulburnAoeModifier
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.SoulburnHoverTip
    ];

    public async Task OnSoulburnAoeDetonatedAsync(PlayerChoiceContext choiceContext, Creature primaryTarget)
    {
        if (primaryTarget == Owner
            && Owner.IsAlive
            && Owner.Powers.Contains(this)
            && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// Intensity Down (LoseIntensityPower): At the end of your turn, lose Amount Intensity.
/// </summary>
public sealed class LoseIntensityPower : HexaPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IntensityHoverTip
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side
            || !participants.Contains(Owner)
            || !Owner.IsAlive
            || !Owner.Powers.Contains(this)
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int loss = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (loss > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Apply<EnhancePower>(choiceContext, Owner, -loss, Owner, null);
    }
}

/// <summary>
/// Poltergeist (ParanormalFormPower): Whenever you play an Ethereal card,
/// a random enemy loses Amount HP.
/// </summary>
public sealed class ParanormalFormPower : HexaPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || !cardPlay.Card.Keywords.Contains(CardKeyword.Ethereal)
            || !Owner.IsAlive
            || Amount <= 0
            || Owner.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        var target = Owner.Player?.RunState.Rng.CombatTargets.NextItem(enemies);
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
/// Devil's Dance (PastPower): The first Amount times you Advance or Retract each turn
/// (excluding end-of-turn auto-Advance), draw 1 card.
/// </summary>
public sealed class PastPower : HexaPower, IGhostflameAdvanceListener, IGhostflameRetractListener
{
    private int _activationsThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.AdvanceHoverTip,
        HexaCard.RetractHoverTip
    ];

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && participants.Contains(Owner))
            _activationsThisTurn = 0;
        return Task.CompletedTask;
    }

    public async Task OnGhostflameAdvancedAsync(PlayerChoiceContext choiceContext, Player player, bool isEndTurn)
    {
        if (isEndTurn)
            return;
        await TryTriggerAsync(choiceContext, player);
    }

    public async Task OnGhostflameRetractedAsync(PlayerChoiceContext choiceContext, Player player)
    {
        await TryTriggerAsync(choiceContext, player);
    }

    private async Task TryTriggerAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (_activationsThisTurn < Amount)
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, 1m, player);
        }
        _activationsThisTurn++;
    }
}

/// <summary>
/// Soulburn Infestation (SoulburnOnExhaustPower): Whenever a card is Exhausted this turn,
/// apply Amount Soulburn to this enemy. Expires after the player's turn ends (after Ethereal exhausts).
/// </summary>
public sealed class SoulburnOnExhaustPower : HexaPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.SoulburnHoverTip
    ];

    public override async Task AfterCardExhausted(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool causedByEthereal)
    {
        if (!Owner.IsAlive
            || Amount <= 0
            || card.Owner is null
            || card.Owner.Creature.Side == Owner.Side
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await HexaMechanics.ApplySoulburnAsync(choiceContext, Owner, Amount, card.Owner.Creature);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            await PowerCmd.Remove(this);
    }
}

/// <summary>
/// Volcanic Visage (VolcanoVisagePower): Whenever you Ignite a Ghostflame,
/// apply Amount Soulburn to ALL enemies.
/// </summary>
public sealed class VolcanoVisagePower : HexaPower, IGhostflameIgniteListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HexaCard.IgniteHoverTip,
        HexaCard.SoulburnHoverTip
    ];

    public async Task OnGhostflameIgnitedAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        GhostflameOrb ghostflame,
        int ignitedCount)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Amount <= 0
            || Owner.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        foreach (var enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!enemy.IsAlive)
                continue;
            await HexaMechanics.ApplySoulburnAsync(choiceContext, enemy, Amount, Owner);
        }
    }
}
