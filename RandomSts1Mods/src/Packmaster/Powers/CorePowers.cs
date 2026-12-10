using MegaCrit.Sts2.Core.Models.Orbs;
using Packmaster.Cards.BardInspire;
using Packmaster.Cards.Claw;
using Packmaster.Cards.EvenOdd;
using Packmaster.Cards.Farmer;
using Packmaster.Cards.Shaman;
using Packmaster.Cards.Warlock;
using Packmaster.Cards;
using Packmaster.Core;

namespace Packmaster.Powers;

public sealed class AvatarBeatPower : PackmasterPower
{
    private bool _initialized;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", 10m),
        new IntVar("Draws", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power == this && amount > 0)
        {
            if (_initialized)
            {
                DynamicVars["Draws"].BaseValue += 1m;
            }
            else
            {
                _initialized = true;
            }
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (dealer != Owner
            || target == Owner
            || !Owner.IsAlive
            || !props.IsPoweredAttack()
            || result.UnblockedDamage < DynamicVars["Threshold"].IntValue)
        {
            return;
        }

        Flash();
        DynamicVars["Threshold"].BaseValue += 5m;
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
        if (Owner.Player is not null && Owner.IsAlive)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars["Draws"].BaseValue, Owner.Player);
        }
    }
}

public sealed class CuckooPower : PackmasterPower
{
    protected override string IconKey => "cuckoo";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner.Creature != Owner || card.Type != CardType.Curse || Amount <= 0)
            return;

        var target = card.Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies);
        if (target is null)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            target,
            Amount,
            ValueProp.Unpowered,
            dealer: Owner,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class DeteriorationPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)
            || Owner.Player is not { } player
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding)
            return;

        var discardPile = PileType.Discard.GetPile(player);
        if (discardPile.Cards.Count == 0)
            return;

        var chosen = discardPile.Cards[player.RunState.Rng.CombatCardSelection.NextInt(discardPile.Cards.Count)];
        Flash();
        await CardCmd.Exhaust(choiceContext, chosen);

        if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class DeterminationPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power.Owner != Owner
            || ReferenceEquals(power, this)
            || !Owner.IsAlive
            || Amount <= 0
            || amount == 0m
            || CombatManager.Instance.IsOverOrEnding)
            return;

        if (power.GetTypeForAmount(amount) == PowerType.Debuff)
        {
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}

public sealed class DistortionPower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public override async Task AfterCardExhausted(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool causedByEthereal)
    {
        if (!Owner.IsAlive || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        int damage = Amount;
        Flash();
        await PowerCmd.Decrement(this);

        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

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

public sealed class DivineMightPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];
}

public sealed class DrawLessNextTurnPower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner.Player || AmountOnTurnStart == 0)
            return count;

        return count - Amount;
    }

    public override async Task AfterModifyingHandDraw()
    {
        if (AmountOnTurnStart > 0)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class EnigmancyPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterEnergyReset(Player player)
    {
        if (player.Creature != Owner || !Owner.IsAlive || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        int energy = Amount;
        Flash();
        await PlayerCmd.GainEnergy(energy, player);
        await PowerCmd.Decrement(this);
    }
}

public sealed class FieryMantlePower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<IgnitePower>()
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Owner
            && dealer is not null
            && dealer != Owner
            && dealer.IsAlive
            && props.IsPoweredAttack()
            && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await PowerCmd.Apply<IgnitePower>(choiceContext, dealer, Amount, Owner, null);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (Owner.Side != side)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class FreezeAndBurnPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Owner.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
            return;

        int damage = Amount;
        Flash();
        await PowerCmd.Remove(this);

        if (damage > 0)
        {
            await CreatureCmd.Damage(
                choiceContext,
                combatState.HittableEnemies,
                damage,
                ValueProp.Move,
                dealer: Owner,
                cardSource: null,
                cardPlay: null);
        }
    }
}

public sealed class FrigidBodyPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FrostbitePower>()
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Owner && dealer is not null && dealer != Owner && dealer.IsAlive && props.IsPoweredAttack() && result.BlockedDamage > 0)
        {
            Flash();
            await PowerCmd.Apply<FrostbitePower>(choiceContext, dealer, result.BlockedDamage, Owner, null);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class FrostbitePower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (participants.Contains(Owner) && Owner.IsAlive && Amount > 0)
        {
            await TriggerDamageAsync(new ThrowingPlayerChoiceContext(), reduce: true);
        }
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target == Owner && Owner.IsAlive && dealer is not null && dealer != Owner && props.IsPoweredAttack())
        {
            await PowerCmd.Apply<FrostbitePower>(choiceContext, Owner, 1m, dealer, cardSource);
        }
    }

    public async Task TriggerDamageAsync(PlayerChoiceContext choiceContext, bool reduce)
    {
        if (!Owner.IsAlive || Amount <= 0)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: null,
            cardSource: null,
            cardPlay: null);

        if (!Owner.IsAlive || !reduce)
            return;

        var snowedIn = Owner.GetPower<SnowedInPower>();
        if (snowedIn is not null)
        {
            snowedIn.TriggerFlash();
            return;
        }

        int reduction = (Amount + 1) / 2;
        await PowerCmd.ModifyAmount(choiceContext, this, -reduction, null, null);
    }
}

public sealed class FrostedEdgePower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FrostbitePower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power is FrostbitePower && amount > 0 && applier == Owner && Owner.IsAlive)
        {
            Flash();
            await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}

public sealed class FueledByEmbersPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<FadingEmber>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Owner.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
            return;

        int count = Amount;
        if (count <= 0)
            return;

        Flash();
        await CardPileCmd.Draw(choiceContext, count, player);

        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var handEmbers = Enumerable.Range(0, count)
            .Select(_ => combatState.CreateCard<FadingEmber>(player))
            .ToList();
        await CardPileCmd.AddGeneratedCardsToCombat(handEmbers, PileType.Hand, player);

        var drawEmbers = Enumerable.Range(0, count)
            .Select(_ => combatState.CreateCard<FadingEmber>(player))
            .ToList();
        await CardPileCmd.AddGeneratedCardsToCombat(drawEmbers, PileType.Draw, player, CardPilePosition.Random);
    }
}

public sealed class GammaWardPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner
            || cardPlay.Card.Type != CardType.Skill
            || !Owner.IsAlive)
        {
            return;
        }

        decimal blockAmount = Amount;
        bool triggerBlock = EvenOddHelper.IsNextPlayEven(Owner.Player, Owner.CombatState);
        if (triggerBlock)
        {
            Flash();
        }

        await PowerCmd.Remove(this);

        if (triggerBlock && Owner.IsAlive)
        {
            await CreatureCmd.GainBlock(Owner, blockAmount, ValueProp.Move, cardPlay);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class HammerThrowPower : PackmasterPower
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
        if (player != Owner.Player || retainedCards.Count == 0)
            return;

        Flash();
        for (int i = 0; i < retainedCards.Count; i++)
        {
            if (Owner.IsDead)
                break;

            var targets = CombatState.HittableEnemies.ToList();
            if (targets.Count == 0)
                break;

            await CreatureCmd.Damage(choiceContext, targets, Amount, ValueProp.Unpowered, Owner);
        }
    }
}

public sealed class HardCaramelPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (dealer == Owner
            && target != Owner
            && target.IsAlive
            && Owner.IsAlive
            && props.IsPoweredAttack()
            && !target.HasPower<VulnerablePower>())
        {
            Flash();
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target, Amount, Owner, null);
        }
    }
}

public sealed class IceShatterPower : PackmasterPower
{
    private bool _isTriggering;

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
        if (_isTriggering || target != Owner || !Owner.IsAlive || result.UnblockedDamage <= 0 || Owner.CombatState?.CurrentSide != Owner.Side)
            return;

        _isTriggering = true;
        try
        {
            Flash();
            await CreatureCmd.Damage(
                choiceContext,
                Owner,
                Amount,
                ValueProp.Unpowered,
                dealer: null,
                cardSource: null,
                cardPlay: null);
        }
        finally
        {
            _isTriggering = false;
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class IgnitePower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!Owner.IsPlayer && participants.Contains(Owner))
        {
            await TriggerDamageAsync(new ThrowingPlayerChoiceContext());
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (Owner.IsPlayer && participants.Contains(Owner))
        {
            await TriggerDamageAsync(choiceContext);
        }
    }

    private async Task TriggerDamageAsync(PlayerChoiceContext choiceContext)
    {
        if (!Owner.IsAlive || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: null,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class InfiniteClawsPower : PackmasterPower
{
    protected override string IconKey => "infinite_claws";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var ghost = CombatState.CreateCard<GhostClaw>(player);
            await CardPileCmd.AddGeneratedCardToCombat(ghost, PileType.Hand, player);
        }
    }
}

public sealed class InspirationPower : PackmasterPower
{
    private sealed class StackEntry(int cards, int percent)
    {
        public int Cards = cards;
        public int Percent = percent;
    }

    private List<StackEntry> _entries = [];

    protected override string IconKey => "inspiration";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public int ActiveStackCount => _entries.Count;
    public int MaxCardsRemaining => _entries.Count == 0 ? 0 : _entries.Max(e => e.Cards);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _entries = _entries.Select(e => new StackEntry(e.Cards, e.Percent)).ToList();
    }

    public static async Task ApplyAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        int cards,
        int percent,
        Creature? applier,
        CardModel? cardSource)
    {
        if (cards <= 0 || percent <= 0)
            return;

        var existing = target.GetPower<InspirationPower>();
        if (existing is null)
        {
            var created = await PowerCmd.Apply<InspirationPower>(choiceContext, target, percent, applier, cardSource);
            if (created is not null)
            {
                created._entries.Clear();
                created._entries.Add(new StackEntry(cards, percent));
            }
            return;
        }

        var match = existing._entries.FirstOrDefault(e => e.Percent == percent);
        if (match is not null)
        {
            match.Cards += cards;
        }
        else
        {
            existing._entries.Add(new StackEntry(cards, percent));
        }

        int newTotal = existing._entries.Sum(e => e.Percent);
        int delta = newTotal - existing.Amount;
        if (delta != 0)
        {
            await PowerCmd.ModifyAmount(choiceContext, existing, delta, applier, cardSource);
        }
        else
        {
            existing.Flash();
        }
    }

    private int GetEffectivePercent(CardModel? cardSource)
    {
        int total = _entries.Count > 0 ? _entries.Sum(e => e.Percent) : Amount;
        if (total <= 0)
            return 0;

        if (cardSource is EnGarde enGarde)
        {
            return total * enGarde.InspirationTimes;
        }

        return total;
    }

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack())
            return 1m;

        int pct = GetEffectivePercent(cardSource);
        return pct > 0 ? 1m + pct / 100m : 1m;
    }

    public override decimal ModifyBlockMultiplicative(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target != Owner || !props.IsPoweredCardOrMonsterMoveBlock())
            return 1m;

        int pct = GetEffectivePercent(cardSource);
        return pct > 0 ? 1m + pct / 100m : 1m;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || Amount <= 0)
            return;

        var card = cardPlay.Card;
        bool affected = card.Type == CardType.Attack
            || card.DynamicVars.ContainsKey("Damage")
            || card.DynamicVars.ContainsKey("CalculatedDamage")
            || card.DynamicVars.ContainsKey("Block")
            || card is Shifting;
        if (!affected)
            return;

        if (_entries.Count == 0)
        {
            await PowerCmd.Remove(this);
            return;
        }

        foreach (var entry in _entries)
        {
            entry.Cards--;
        }
        _entries.RemoveAll(e => e.Cards <= 0);

        if (_entries.Count == 0)
        {
            await PowerCmd.Remove(this);
        }
        else
        {
            int newTotal = _entries.Sum(e => e.Percent);
            int delta = newTotal - Amount;
            if (delta != 0)
            {
                await PowerCmd.ModifyAmount(choiceContext, this, delta, null, null);
            }
        }
    }
}

public sealed class InvestorPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature == Owner
            && Owner.IsAlive
            && cardPlay.PlayIndex == 0
            && cardPlay.Resources.EnergySpent >= 2)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class LikeClockworkPower : PackmasterPower
{
    protected override string IconKey => "like_clockwork";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != Owner.Side || Amount <= 0 || Owner.Player?.PlayerCombatState is not { } pcs)
            return;

        int count = pcs.Hand.Cards.Count(PackmasterCardModifiers.IsCurseOrStatus);
        if (count <= 0)
            return;

        Flash();
        for (int i = 0; i < count; i++)
        {
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class MalchezaarsImpPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromCard<Imp>()
    ];

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner.Creature != Owner || !Owner.IsAlive || Owner.Player is null || card is Imp)
            return;

        Flash();
        var imps = Enumerable.Range(0, Amount)
            .Select(_ => Owner.CombatState!.CreateCard<Imp>(Owner.Player))
            .ToList();
        await CardPileCmd.AddGeneratedCardsToCombat(imps, PileType.Discard, Owner.Player);
    }
}

public sealed class MalchezaarsImpUpgradedPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromCard<Imp>()
    ];

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card.Owner.Creature != Owner || !Owner.IsAlive || Owner.Player is null || card is Imp)
            return;

        Flash();
        var imps = Enumerable.Range(0, Amount)
            .Select(_ => Owner.CombatState!.CreateCard<Imp>(Owner.Player))
            .ToList();
        await CardPileCmd.AddGeneratedCardsToCombat(imps, PileType.Draw, Owner.Player, CardPilePosition.Random);
    }
}

public sealed class MayhemFormPower : PackmasterPower
{
    private bool _activatedThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    public override Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner))
            _activatedThisTurn = false;
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay) =>
        cardPlay.Card.Owner == Owner.Player ? TryTriggerAsync(choiceContext) : Task.CompletedTask;

    public override Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card) =>
        card.Owner == Owner.Player ? TryTriggerAsync(choiceContext) : Task.CompletedTask;

    public override Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal) =>
        card.Owner == Owner.Player ? TryTriggerAsync(choiceContext) : Task.CompletedTask;

    private async Task TryTriggerAsync(PlayerChoiceContext choiceContext)
    {
        if (_activatedThisTurn
            || !CombatManager.Instance.IsInProgress
            || CombatManager.Instance.IsEnemyTurnStarted
            || CombatManager.Instance.EndingPlayerTurnPhaseOne
            || CombatManager.Instance.EndingPlayerTurnPhaseTwo)
        {
            return;
        }

        var player = Owner.Player;
        if (player?.PlayerCombatState is null || player.PlayerCombatState.Hand.Cards.Count > 2)
            return;

        _activatedThisTurn = true;
        Flash();
        await CardPileCmd.Draw(choiceContext, 2m, player);
        await PlayerCmd.GainEnergy(Amount, player);
    }
}

public sealed class MultiToolPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;

        if (Owner.IsAlive && Owner.Player?.PlayerCombatState?.Energy > 0 && Owner.CombatState is not null)
        {
            Flash();
            await CreatureCmd.Damage(
                choiceContext,
                Owner.CombatState.HittableEnemies,
                Amount,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: Owner,
                cardSource: null,
                cardPlay: null);
        }

        await PowerCmd.Remove(this);
    }
}

public sealed class OckhamsPower : PackmasterPower
{
    protected override string IconKey => "ockhams_razor";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || !PackmasterCardModifiers.IsBasicCard(cardPlay.Card))
            return;

        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count == 0)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            enemies,
            Amount,
            ValueProp.Unpowered,
            dealer: Owner,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class OpenBracketPower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType) =>
        card.Owner.Creature != Owner || card.Type == CardType.Attack;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class OptimizedBlurPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (dealer == Owner
            && target != Owner
            && Owner.IsAlive
            && props.IsPoweredAttack()
            && result.UnblockedDamage > 0)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class OutToMarketPower : PackmasterPower
{
    private Dictionary<CardPlay, int> _armedDamage = new();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _armedDamage = new Dictionary<CardPlay, int>();
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Owner.Player is null
            || cardPlay.Card.Owner != Owner.Player
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        var previousType = FarmerHelper.GetPreviousCardTypePlayedThisCombat(Owner.Player, cardPlay);
        if (previousType is not null && previousType.Value != cardPlay.Card.Type && Amount > 0)
        {
            _armedDamage[cardPlay] = Amount;
        }

        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_armedDamage.Remove(cardPlay, out int damage))
            return;

        if (!Owner.IsAlive
            || Owner.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            combatState.HittableEnemies,
            damage,
            ValueProp.Unpowered,
            dealer: Owner,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class OverwhelmingPowerPower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)
            || !Owner.IsAlive
            || Amount <= 0
            || CombatManager.Instance.IsOverOrEnding
            || Owner.Player?.PlayerCombatState is not { Energy: 0 })
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: null,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class PanacherPower : PackmasterPower
{
    private const decimal TriggerEvery = 5m;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Countdown", TriggerEvery)
    ];

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (Owner.Player is null
            || card.Owner != Owner.Player
            || !Owner.IsAlive
            || Owner.CombatState is null
            || CombatManager.Instance.IsOverOrEnding)
            return;

        DynamicVars["Countdown"].BaseValue -= 1m;
        if (DynamicVars["Countdown"].IntValue > 0)
            return;

        DynamicVars["Countdown"].BaseValue = TriggerEvery;
        Flash();
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            Owner.CombatState.HittableEnemies,
            Amount,
            ValueProp.Unpowered,
            dealer: Owner,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class PlasmaShieldPower : PackmasterPower
{
    protected override string IconKey => "plasma_shield";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != Owner.Side || Amount <= 0 || Owner.Player?.PlayerCombatState is not { } pcs)
            return;

        if (pcs.OrbQueue.Orbs.Any(o => o is PlasmaOrb))
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class PoisonMasteryPower : PackmasterPower
{
    protected override string IconKey => "poison_mastery";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        // PoisonPower ticks with dealer == null, cardSource == null, ValueProp.Unblockable | ValueProp.Unpowered.
        if (Amount > 0
            && target is { IsEnemy: true }
            && dealer is null
            && cardSource is null
            && props.HasFlag(ValueProp.Unblockable)
            && props.HasFlag(ValueProp.Unpowered)
            && target.HasPower<PoisonPower>())
        {
            return 1m + Amount;
        }
        return 1m;
    }
}

public sealed class PrimeDirectivePower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner
            || !props.IsPoweredAttack()
            || cardSource is null
            || cardSource.Type != CardType.Attack
            || Owner.Player is null)
        {
            return 0m;
        }

        bool isPlaying = cardPlay is not null || cardSource.Pile?.Type == PileType.Play;
        bool isOdd = isPlaying
            ? EvenOddHelper.IsCurrentPlayOdd(Owner.Player, Owner.CombatState)
            : EvenOddHelper.IsNextPlayOdd(Owner.Player, Owner.CombatState);

        return isOdd ? Amount : 0m;
    }
}

public sealed class PyromasteryPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<IgnitePower>()
    ];

    public override decimal ModifyPowerAmountGivenAdditive(
        PowerModel power,
        Creature giver,
        decimal amount,
        Creature? target,
        CardModel? cardSource)
    {
        return power is IgnitePower && giver == Owner && amount > 0m ? Amount : 0m;
    }

    public override Task AfterModifyingPowerAmountGiven(PowerModel power)
    {
        Flash();
        return Task.CompletedTask;
    }
}

public sealed class ReturnBlockOnClawPower : PackmasterPower
{
    protected override string IconKey => "return_block_on_claw";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (target != Owner
            || dealer is not { IsPlayer: true }
            || !props.IsPoweredAttack()
            || cardSource is null
            || !PackmasterCardModifiers.IsClawCard(cardSource)
            || Amount <= 0)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(dealer, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class RuePower : PackmasterPower
{
    private HashSet<CardModel> _armedCards = new(ReferenceEqualityComparer.Instance);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _armedCards = new HashSet<CardModel>(ReferenceEqualityComparer.Instance);
    }

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        if (Owner.Player is not null
            && card.Owner == Owner.Player
            && Owner.IsAlive
            && (_armedCards.Contains(card) || _armedCards.Count < Amount)
            && !CombatManager.Instance.IsOverOrEnding)
        {
            _armedCards.Add(card);
            if (card.Type != CardType.Power && location.pileType != PileType.None)
            {
                location.pileType = PileType.Exhaust;
            }
        }

        return location;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.PlayIndex != 0 || !_armedCards.Remove(cardPlay.Card))
            return;

        if (Owner.IsAlive && Amount > 0 && !CombatManager.Instance.IsOverOrEnding)
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class RuinPower : PackmasterPower
{
    private bool _triggered;

    protected override string IconKey => "ruin";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggered = false;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (target != Owner
            || _triggered
            || Amount <= 0
            || !props.IsPoweredAttack()
            || result.TotalDamage <= 0)
        {
            return;
        }

        _triggered = true;
        int stacks = Amount;
        int powerCount = Owner.Powers.Count;
        int hpLoss = stacks * powerCount;

        Flash();
        await PowerCmd.Remove(this);
        if (hpLoss > 0 && Owner.IsAlive)
        {
            await CreatureCmd.Damage(
                choiceContext,
                Owner,
                hpLoss,
                ValueProp.Unblockable | ValueProp.Unpowered,
                dealer: dealer ?? Owner,
                cardSource: null,
                cardPlay: null);
        }
    }
}

public sealed class SimpleTrickPower : PackmasterPower
{
    protected override string IconKey => "simple_trick";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || cardPlay.Card is not Cardistry || Amount <= 0)
            return;

        Flash();
        await PlayerCmd.GainEnergy(1m, cardPlay.Card.Owner);
        await PowerCmd.Decrement(this);
    }
}

public sealed class SlowingPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterEnergyReset(Player player)
    {
        if (player.Creature == Owner && Owner.IsAlive)
        {
            Flash();
            await PlayerCmd.GainEnergy(Amount, player);
        }
    }
}

public sealed class SnowedInPower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FrostbitePower>()
    ];

    public void TriggerFlash() => Flash();

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class SplendidFormPower : PackmasterPower
{
    private sealed class TurnEntry(int cards, int percent)
    {
        public int Cards = cards;
        public int Percent = percent;
    }

    private List<TurnEntry> _entries = [];

    protected override string IconKey => "splendid_form";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _entries = _entries.Select(e => new TurnEntry(e.Cards, e.Percent)).ToList();
    }

    public static async Task ApplyAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        int cards,
        int percent,
        Creature? applier,
        CardModel? cardSource)
    {
        if (cards <= 0 || percent <= 0)
            return;

        var existing = target.GetPower<SplendidFormPower>();
        if (existing is null)
        {
            var created = await PowerCmd.Apply<SplendidFormPower>(choiceContext, target, percent, applier, cardSource);
            if (created is not null)
            {
                created._entries.Clear();
                created._entries.Add(new TurnEntry(cards, percent));
            }
            return;
        }

        var match = existing._entries.FirstOrDefault(e => e.Percent == percent);
        if (match is not null)
        {
            match.Cards += cards;
        }
        else
        {
            existing._entries.Add(new TurnEntry(cards, percent));
        }

        int newTotal = existing._entries.Sum(e => e.Percent);
        int delta = newTotal - existing.Amount;
        if (delta != 0)
        {
            await PowerCmd.ModifyAmount(choiceContext, existing, delta, applier, cardSource);
        }
        else
        {
            existing.Flash();
        }
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        if (_entries.Count == 0)
        {
            await InspirationPower.ApplyAsync(choiceContext, Owner, 1, Amount, Owner, null);
            return;
        }

        foreach (var entry in _entries.ToList())
        {
            await InspirationPower.ApplyAsync(choiceContext, Owner, entry.Cards, entry.Percent, Owner, null);
        }
    }
}

public sealed class StormFormPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterEnergyReset(Player player)
    {
        if (player.Creature == Owner && Owner.IsAlive)
        {
            Flash();
            await PlayerCmd.GainEnergy(Amount, player);
        }
    }
}

public sealed class StrikeDummyJrPower : PackmasterPower
{
    protected override string IconKey => "strike_dummy_jr";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack() || cardSource is null)
            return 0m;

        return PackmasterCardModifiers.IsStrikeCard(cardSource) ? Amount : 0m;
    }
}

public sealed class StrikeOfGeniusPower : PackmasterPower
{
    private CardModel? _ignoredSourceCard;

    protected override string IconKey => "strike_of_genius";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public void MarkIgnoredSourceCard(CardModel card)
    {
        _ignoredSourceCard = card;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignoredSourceCard = null;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer != Owner
            || !props.IsPoweredAttack()
            || result.UnblockedDamage <= 0
            || Amount <= 0
            || ReferenceEquals(cardSource, _ignoredSourceCard))
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, result.UnblockedDamage, ValueProp.Unpowered, null);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || Amount <= 0)
            return;

        if (ReferenceEquals(cardPlay.Card, _ignoredSourceCard))
        {
            _ignoredSourceCard = null;
            return;
        }

        if (cardPlay.Card.Type == CardType.Attack)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class SupplyChainPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Fertilizer>()
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || !Owner.IsAlive
            || Owner.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
            return;

        int count = Amount;
        if (count <= 0)
            return;

        Flash();
        var fertilizers = Enumerable.Range(0, count)
            .Select(_ => combatState.CreateCard<Fertilizer>(player))
            .ToList();
        await CardPileCmd.AddGeneratedCardsToCombat(fertilizers, PileType.Hand, player);
    }
}

public static class ThieveryHelper
{
    public static int GetStealMultiplier(Creature thief)
    {
        var mastery = thief.GetPower<ThieveryMasteryPower>();
        if (mastery is not null)
        {
            mastery.TriggerFlash();
            return 2;
        }
        return 1;
    }

    public static async Task<bool> StealPowerAsync(
        PlayerChoiceContext choiceContext,
        Creature thief,
        Creature victim,
        PowerModel power,
        int maxAmount = 0)
    {
        if (power.Amount <= 0)
            return false;

        int stealAmount = maxAmount <= 0 ? power.Amount : Math.Min(power.Amount, maxAmount);
        if (stealAmount <= 0)
            return false;

        int gainAmount = stealAmount * GetStealMultiplier(thief);

        // Apply equivalent power to thief
        if (power is StrengthPower)
            await PowerCmd.Apply<StrengthPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is ArtifactPower)
            await PowerCmd.Apply<ArtifactPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is PlatingPower)
            await PowerCmd.Apply<PlatingPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is ThornsPower)
            await PowerCmd.Apply<ThornsPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is IntangiblePower)
            await PowerCmd.Apply<IntangiblePower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is RitualPower)
            await PowerCmd.Apply<RitualPower>(choiceContext, thief, gainAmount, thief, null);
        else if (power is DexterityPower)
            await PowerCmd.Apply<DexterityPower>(choiceContext, thief, gainAmount, thief, null);
        else
            return false;

        // Remove stolen amount from victim
        if (stealAmount >= power.Amount)
        {
            await PowerCmd.Remove(power);
        }
        else
        {
            await PowerCmd.ModifyAmount(choiceContext, power, -stealAmount, thief, null);
        }

        return true;
    }
}

public sealed class ThieveryMasteryPower : PackmasterPower
{
    protected override string IconKey => "thievery_mastery";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    internal void TriggerFlash() => Flash();
}

public sealed class DeceivedPower : PackmasterPower
{
    private bool _paidOut;

    protected override string IconKey => "deceived";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _paidOut = false;
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner || _paidOut || wasRemovalPrevented || Amount <= 0)
            return;

        if (!Owner.HasPower<PoisonPower>())
            return;

        var player = CombatState.Players.FirstOrDefault(p => p.Creature.IsAlive);
        if (player is null)
            return;

        _paidOut = true;
        int gold = Amount * ThieveryHelper.GetStealMultiplier(player.Creature);
        Flash();
        await PlayerCmd.GainGold(gold, player);
    }
}

public sealed class HammeredPower : PackmasterPower
{
    private bool _isStealing;

    protected override string IconKey => "hammered";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _isStealing = false;
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (_isStealing || power.Owner != Owner || power == this || amount <= 0m || power.Type != PowerType.Buff)
            return;

        var thief = CombatState.Players.FirstOrDefault(p => p.Creature.IsAlive)?.Creature;
        if (thief is null)
            return;

        _isStealing = true;
        try
        {
            Flash();
            await ThieveryHelper.StealPowerAsync(choiceContext, thief, Owner, power, (int)amount);
        }
        finally
        {
            _isStealing = false;
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class MindControlledPower : PackmasterPower
{
    protected override string IconKey => "mind_controlled";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        // Mind-controlled enemies do not harm players.
        if (dealer == Owner && target is { IsPlayer: true })
        {
            return 0m;
        }
        return 1m;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var otherEnemies = CombatState.HittableEnemies
            .Where(e => e != Owner && !e.HasPower<MindControlledPower>())
            .ToList();

        if (otherEnemies.Count == 0)
        {
            await CheckKillAllMindControlledAsync(choiceContext, CombatState);
            return;
        }

        // Strike a random non-mind-controlled enemy for this creature's attack damage (fallback 10).
        int atkDmg = 10;
        if (Owner.Monster?.NextMove?.Intents is { } intents)
        {
            int sum = 0;
            foreach (var intent in intents)
            {
                if (intent is MegaCrit.Sts2.Core.MonsterMoves.Intents.AttackIntent ai)
                {
                    sum += ai.GetTotalDamage(CombatState.Players.Select(p => p.Creature), Owner);
                }
            }
            if (sum > 0)
                atkDmg = sum;
        }

        var player = CombatState.Players.FirstOrDefault();
        var target = player is not null
            ? player.RunState.Rng.CombatTargets.NextItem(otherEnemies)
            : otherEnemies[0];

        if (target is not null)
        {
            Flash();
            await CreatureCmd.Damage(
                choiceContext,
                target,
                atkDmg,
                ValueProp.Unpowered,
                dealer: Owner,
                cardSource: null,
                cardPlay: null);
        }

        await CheckKillAllMindControlledAsync(choiceContext, CombatState);
    }

    public static async Task CheckKillAllMindControlledAsync(PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (CombatManager.Instance.IsOverOrEnding)
            return;

        var living = combatState.HittableEnemies.ToList();
        if (living.Count == 0)
            return;

        if (living.All(e => e.HasPower<MindControlledPower>()))
        {
            foreach (var enemy in living)
            {
                if (enemy.IsAlive)
                {
                    await CreatureCmd.Kill(enemy);
                }
            }
        }
    }
}
