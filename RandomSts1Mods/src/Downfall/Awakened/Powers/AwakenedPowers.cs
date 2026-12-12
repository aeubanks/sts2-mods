using Downfall.Awakened.Cards;
using Downfall.Awakened.Relics;
using StsCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Downfall.Awakened.Powers;

public sealed class AphoticFountPower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Cryostasis>(),
        HoverTipFactory.FromPower<PlatingPower>()
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card is not Cryostasis
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<PlatingPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class ArchmagusPower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner.Creature != Owner
            || card is not AwakenedSpellCard
            || CombatState is null)
        {
            return playCount;
        }

        int spellsStartedThisTurn = CombatManager.Instance.History.CardPlaysStarted.Count(e =>
            e.HappenedThisTurn(CombatState)
            && e.CardPlay.Card.Owner == Owner.Player
            && e.CardPlay.Card is AwakenedSpellCard
            && e.CardPlay.IsFirstInSeries);

        if (spellsStartedThisTurn >= Amount)
            return playCount;

        return playCount + 1;
    }

    public override Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (card.Owner.Creature == Owner && card is AwakenedSpellCard)
        {
            Flash();
        }
        return Task.CompletedTask;
    }
}

public sealed class AwakenDeathPower : AwakenedPower
{
    private bool _triggered;
    private bool _immuneRestOfTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggered = false;
        _immuneRestOfTurn = false;
    }

    public override bool ShouldDieLate(Creature creature)
    {
        if (creature == Owner && !_triggered && Amount > 0)
            return false;

        return true;
    }

    public override decimal ModifyHpLostAfterOstyLate(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        DamagePreviewTiming timing)
    {
        if (target == Owner && _immuneRestOfTurn && timing != DamagePreviewTiming.Poison)
            return 0m;

        return amount;
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (creature != Owner || _triggered || Amount <= 0)
            return;

        _triggered = true;
        Flash();

        foreach (var debuff in Owner.Powers.Where(p => p.Type == PowerType.Debuff).ToList())
        {
            await PowerCmd.Remove(debuff);
        }

        await CreatureCmd.Heal(Owner, Amount);

        if (CombatState is not null && Owner.Player is not null)
        {
            await AwakenedSpellbook.TryCheckAwakeningAsync(
                CombatState,
                Owner.Player,
                new ThrowingPlayerChoiceContext(),
                force: true);
        }

        if (CombatState is not null && CombatState.CurrentSide != Owner.Side)
        {
            _immuneRestOfTurn = true;
        }
        else
        {
            await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (_immuneRestOfTurn && side != Owner.Side && !CombatManager.Instance.IsOverOrEnding)
        {
            _immuneRestOfTurn = false;
            await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterCombatEnd(CombatRoom room)
    {
        if (_triggered
            || !Owner.IsAlive
            || Amount <= 0
            || (CombatState is not null && CombatState.HittableEnemies.Count > 0))
        {
            return;
        }

        _triggered = true;
        Flash();
        await CreatureCmd.Heal(Owner, Amount);
    }
}

public sealed class AwakenedCuriosityPower : AwakenedPower
{
    private CardPlay? _ignoredPlay;
    private int _ignoredAmount;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignoredPlay = null;
        _ignoredAmount = 0;
    }

    internal void IgnoreAmountForPlay(CardPlay cardPlay, int addedAmount)
    {
        _ignoredPlay = cardPlay;
        _ignoredAmount = addedAmount;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int effectiveAmount = Amount;
        if (ReferenceEquals(cardPlay, _ignoredPlay))
        {
            effectiveAmount = Amount - _ignoredAmount;
            _ignoredPlay = null;
            _ignoredAmount = 0;
        }

        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Power
            || effectiveAmount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, effectiveAmount, Owner, null);
    }
}

public sealed class ChosensVersePower : AwakenedPower
{
    private sealed class Entry(int remaining, decimal block, CardPlay? ignoredPlay)
    {
        public int Remaining { get; set; } = remaining;
        public decimal Block { get; } = block;
        public CardPlay? IgnoredPlay { get; set; } = ignoredPlay;
    }

    private List<Entry>? _entries;
    private List<Entry> Entries => _entries ??= [];

    protected override string IconKey => "chosens_verse_power";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Unpowered)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _entries = null;
    }

    internal void RecordEntry(int triggers, decimal blockAmount, CardPlay? sourcePlay)
    {
        Entries.Add(new Entry(triggers, blockAmount, sourcePlay));
        SyncDisplayedBlock();
    }

    private void SyncDisplayedBlock()
    {
        DynamicVars.Block.BaseValue = _entries is { Count: > 0 } ? _entries[^1].Block : 4m;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type == CardType.Attack
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        if (_entries is not { Count: > 0 })
        {
            if (Amount <= 0)
                return;

            Flash();
            await CardPileCmd.Draw(choiceContext, 1m, Owner.Player);
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                return;

            await CreatureCmd.GainBlock(Owner, DynamicVars.Block.BaseValue, ValueProp.Unpowered, null);
            await PowerCmd.Decrement(this);
            return;
        }

        int triggersFired = 0;
        decimal totalBlock = 0m;
        foreach (var entry in _entries)
        {
            if (ReferenceEquals(entry.IgnoredPlay, cardPlay))
            {
                entry.IgnoredPlay = null;
                continue;
            }

            if (entry.Remaining <= 0)
                continue;

            entry.Remaining--;
            triggersFired++;
            totalBlock += entry.Block;
        }

        _entries.RemoveAll(e => e.Remaining <= 0);
        SyncDisplayedBlock();

        if (triggersFired <= 0)
            return;

        Flash();
        await CardPileCmd.Draw(choiceContext, triggersFired, Owner.Player);
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CreatureCmd.GainBlock(Owner, totalBlock, ValueProp.Unpowered, null);
        await PowerCmd.ModifyAmount(choiceContext, this, -triggersFired, null, null);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == Owner.Side && participants.Contains(Owner) && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            _entries?.Clear();
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class CursedStrengthPower : AwakenedPower, IEnergyDrainListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public async Task OnEnergyDrainedAsync(PlayerChoiceContext choiceContext, int energyLost)
    {
        if (energyLost <= 0 || Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount * energyLost, Owner, null);
    }
}

public sealed class DarkEchoPower : AwakenedPower
{
    public const decimal BaseDamage = 4m;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(BaseDamage, ValueProp.Unpowered)
    ];

    private decimal ComputeDamage() =>
        Math.Max(0m, BaseDamage + Owner.GetPowerAmount<StrengthPower>());

    private void SyncDisplayedDamage()
    {
        DynamicVars.Damage.BaseValue = ComputeDamage();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncDisplayedDamage();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power.Owner == Owner && power is StrengthPower)
        {
            SyncDisplayedDamage();
        }
        return Task.CompletedTask;
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side
            || !participants.Contains(Owner)
            || !Owner.IsAlive
            || CombatState is null
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        decimal damage = ComputeDamage();
        SyncDisplayedDamage();
        if (damage <= 0m || Amount <= 0)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding || CombatState.HittableEnemies.Count == 0)
                break;

            foreach (var enemy in CombatState.HittableEnemies.ToList())
            {
                if (CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!enemy.IsAlive)
                    continue;

                await CreatureCmd.Damage(
                    choiceContext,
                    enemy,
                    damage,
                    ValueProp.Unpowered,
                    dealer: Owner,
                    cardSource: null,
                    cardPlay: null);
            }
        }
    }
}

public sealed class DarknessFallsPower : AwakenedPower, IEnergyDrainListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public async Task OnEnergyDrainedAsync(PlayerChoiceContext choiceContext, int energyLost)
    {
        if (energyLost <= 0 || Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount * energyLost, ValueProp.Unpowered, null);
    }
}

public sealed class DemonGlyphPower : AwakenedPower, IAwakenListener
{
    private bool _activated;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _activated = false;
    }

    public async Task OnAwakenedAsync(PlayerChoiceContext choiceContext)
    {
        if (_activated || Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        _activated = true;
        int amount = Amount;
        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, amount, Owner, null);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, amount, Owner, null);
        await PowerCmd.Remove(this);
    }
}

public sealed class EclipseEmbracePower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<StsCards.Void>()
    ];

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner != Owner.Player
            || card is not StsCards.Void
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner, Amount, Owner, null);
        await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class EnsorcelatePower : AwakenedPower
{
    private HashSet<CardPlay>? _consumingPlays;
    private HashSet<CardPlay> ConsumingPlays => _consumingPlays ??= [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _consumingPlays = null;
    }

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        int activeCount = _consumingPlays?.Count ?? 0;
        if (card.Owner == Owner.Player
            && card.Type == CardType.Power
            && Amount > activeCount)
        {
            modifiedCost = 0m;
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        int activeCount = _consumingPlays?.Count ?? 0;
        if (cardPlay.Card.Owner == Owner.Player
            && cardPlay.Card.Type == CardType.Power
            && cardPlay.PlayIndex == 0
            && !cardPlay.IsAutoPlay
            && Amount > activeCount)
        {
            ConsumingPlays.Add(cardPlay);
        }

        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_consumingPlays is not null
            && _consumingPlays.Remove(cardPlay)
            && Owner.IsAlive
            && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class GrimoirePower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Thunderbolt>()
    ];

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack() || cardSource is not Thunderbolt || Amount <= 0)
            return 0m;

        return Amount;
    }
}

public sealed class IntensifyDebuffPower : AwakenedPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AwakenedCard.ConjureHoverTip
    ];

    internal void TriggerFlash() => Flash();

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == Owner.Side && participants.Contains(Owner) && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class IntensifyPower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (card.Owner == Owner.Player && card is AwakenedSpellCard && Amount > 0)
        {
            modifiedCost = 0m;
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == Owner.Side && participants.Contains(Owner) && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class ManaburnPower : AwakenedPower, IEnergyDrainListener
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public async Task OnEnergyDrainedAsync(PlayerChoiceContext choiceContext, int energyLost)
    {
        if (!Owner.IsAlive || Amount <= 0 || energyLost <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        int damage = Amount * energyLost;
        var paperCrow = CombatState?.Players
            .SelectMany(p => p.Relics.OfType<StrengthBooster>())
            .FirstOrDefault();
        if (paperCrow is not null)
        {
            paperCrow.TriggerFlash();
            damage += damage / 4;
        }

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            damage,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: null,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class MoonlitVisionPower : AwakenedPower
{
    private int _triggeredThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisTurn = 0;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _triggeredThisTurn = Math.Min(Amount, Carrionmaker.CountSpellsPlayedThisTurn(Owner.Player, CombatState));
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && participants.Contains(Owner))
        {
            _triggeredThisTurn = 0;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card is not AwakenedSpellCard
            || _triggeredThisTurn >= Amount
            || Owner.Player is null
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisTurn++;
        Flash();
        await PlayerCmd.GainEnergy(1m, Owner.Player);
    }
}

public sealed class PrimacyPower : AwakenedPower
{
    private int _triggeredThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisTurn = 0;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && participants.Contains(Owner))
        {
            _triggeredThisTurn = 0;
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
        if (power.Owner != Owner
            || power is not StrengthPower
            || amount <= 0m
            || _triggeredThisTurn >= Amount
            || Owner.Player is null
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisTurn++;
        Flash();
        await CardPileCmd.Draw(choiceContext, 1m, Owner.Player);
    }
}

public sealed class RisingChantPower : AwakenedPower
{
    private int _triggeredThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AwakenedCard.ChantHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisTurn = 0;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side && participants.Contains(Owner))
        {
            _triggeredThisTurn = 0;
        }
        return Task.CompletedTask;
    }

    internal bool TryConsumeDoubleChant()
    {
        if (!Owner.IsAlive || _triggeredThisTurn >= Amount || CombatManager.Instance.IsOverOrEnding)
            return false;

        _triggeredThisTurn++;
        Flash();
        return true;
    }
}

public sealed class SacramentPower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player
            || cardPlay.Card.Type != CardType.Power
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class SongOfSorrowPower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<StsCards.Void>()
    ];

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (card is not StsCards.Void
            || creator != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatState is null
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        var ctx = new ThrowingPlayerChoiceContext();
        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!enemy.IsAlive)
                continue;

            await CreatureCmd.Damage(
                ctx,
                enemy,
                Amount,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: Owner,
                cardSource: null,
                cardPlay: null);
        }
    }
}

public sealed class SpellbinderPower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AwakenedCard.ConjureHoverTip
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

            var conjured = await AwakenedSpellbook.ConjureAsync(player, CombatState);
            if (conjured is null)
                break;
        }
    }
}

public sealed class SpellshieldPower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    public override async Task AfterFlush(
        PlayerChoiceContext choiceContext,
        Player player,
        IReadOnlyCollection<CardModel> flushedCards,
        IReadOnlyCollection<CardModel> retainedCards)
    {
        if (player != Owner.Player
            || retainedCards.Count == 0
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        for (int i = 0; i < retainedCards.Count; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class StrengthReturnPower : AwakenedPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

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
            || dealer is not { IsPlayer: true, IsAlive: true }
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<FlexPotionPower>(choiceContext, dealer, Amount, dealer, null);
    }
}

public sealed class ThaumaturgyPower : AwakenedPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Ceremony>()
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
        var ceremony = CombatState.CreateCard<Ceremony>(player);
        await CardPileCmd.AddGeneratedCardToCombat(ceremony, PileType.Hand, player);
        await PowerCmd.Decrement(this);
    }
}

public sealed class VoidRefundPower : AwakenedPower, IEnergyDrainListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    public async Task OnEnergyDrainedAsync(PlayerChoiceContext choiceContext, int energyLost)
    {
        if (Owner.Player is null || !Owner.IsAlive || Amount <= 0 || energyLost <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        int refund = Amount;
        Flash();
        await PowerCmd.Remove(this);

        if (CombatState?.CurrentSide == CombatSide.Player)
        {
            await PlayerCmd.GainEnergy(refund, Owner.Player);
        }
        else
        {
            await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner, refund, Owner, null);
        }
    }
}
