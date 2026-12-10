using Downfall.Core;
using Downfall.Snecko.Cards;

namespace Downfall.Snecko.Powers;

public sealed class AceOfWandsPower : SneckoPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (applier != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || !SneckoMechanics.IsHostileDebuffApplied(power, amount, applier))
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class BigGunsBlockPower : SneckoPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner
            || cardPlay.Resources.EnergyValue < 3
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class BigGunsStrengthPower : SneckoPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner
            || cardPlay.Resources.EnergyValue < 3
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

public sealed class CheapStockPower : SneckoPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.MuddleHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await SneckoMechanics.MuddleHighestCostInHandAsync(choiceContext, player, Amount);
    }
}

public sealed class CheatPower : SneckoPower, ISneckoOverflowOverride
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OverflowHoverTip
    ];

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != CombatSide.Player
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        await PowerCmd.Decrement(this);
    }
}

public sealed class FountainPower : SneckoPower, ISneckoOverflowListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OverflowHoverTip,
        HoverTipFactory.FromPower<VenomPower>()
    ];

    public async Task OnOverflowTriggeredAsync(PlayerChoiceContext choiceContext, SneckoCard source)
    {
        if (!Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.CombatState is not { } combatState
            || Owner.Player is not { } player)
        {
            return;
        }

        var enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
            return;

        var target = enemies[player.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
        Flash();
        await PowerCmd.Apply<VenomPower>(choiceContext, target, Amount, Owner, null);
    }
}

public sealed class MudshieldPower : SneckoPower, ISneckoMuddleListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.MuddleHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public async Task OnCardMuddledAsync(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class OverwhelmingPresencePower : SneckoPower
{
    private bool _triggeredThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OffclassHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisTurn = false;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _triggeredThisTurn = false;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_triggeredThisTurn
            || cardPlay.Card.Owner.Creature != Owner
            || !SneckoOffclass.IsOffclass(cardPlay.Card, cardPlay.Card.Owner)
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisTurn = true;
        Flash();
        await CardPileCmd.Draw(choiceContext, Amount, cardPlay.Card.Owner);
    }
}

public sealed class SerpentMindPower : SneckoPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != CombatSide.Player
            || Owner.Player is not { } player
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        int suits = SneckoOffclass.CountUniqueSuitsPlayedThisTurn(player);
        if (suits <= 0)
            return;

        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, (decimal)suits * Amount, Owner, null);
    }
}

public sealed class SerpentineSleuthPower : SneckoPower
{
    private Dictionary<CardPlay, int> _capturedAmount = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _capturedAmount = [];
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature == Owner && cardPlay.Card.Type == CardType.Power && Amount > 0)
        {
            _capturedAmount[cardPlay] = Amount;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_capturedAmount.Remove(cardPlay, out int energy)
            || energy <= 0
            || Owner.Player is not { } player
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PlayerCmd.GainEnergy(energy, player);
    }
}

public sealed class SerpentsNestPower : SneckoPower
{
    private Dictionary<CardPlay, int> _capturedAmount = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _capturedAmount = [];
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature == Owner && cardPlay.Card.Type == CardType.Power && Amount > 0)
        {
            _capturedAmount[cardPlay] = Amount;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_capturedAmount.Remove(cardPlay, out int damage)
            || damage <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.CombatState is not { } combatState)
        {
            return;
        }

        var targets = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (targets.Count == 0)
            return;

        Flash();
        await CreatureCmd.Damage(choiceContext, targets, damage, ValueProp.Unpowered, dealer: Owner);
    }
}

public sealed class SnakeEyesPower : SneckoPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OffclassHoverTip
    ];

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner.Creature != Owner || Amount <= 0 || !SneckoOffclass.IsOffclass(card, card.Owner))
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

public sealed class TrashCanPower : SneckoPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player
            || Amount <= 0
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var hand = PileType.Hand.GetPile(player).Cards;
        if (hand.Count == 0)
            return;

        Flash();
        var prompt = new LocString("gameplay_ui", "DOWNFALL-TRASH_CAN.selectionScreenPrompt");
        var prefs = new CardSelectorPrefs(prompt, 0, Math.Min(Amount, hand.Count));
        var selected = (await CardSelectCmd.FromHand(choiceContext, player, prefs, _ => true, this)).ToList();
        foreach (var card in selected)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;
            if (card.Pile?.Type == PileType.Hand)
            {
                await CardCmd.Exhaust(choiceContext, card);
            }
        }
    }
}

public sealed class TsunamiPower : SneckoPower, ISneckoOverflowListener
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OverflowHoverTip,
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public async Task OnOverflowTriggeredAsync(PlayerChoiceContext choiceContext, SneckoCard source)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public abstract class TyphoonPowerBase : SneckoPower, ISneckoOverflowListener
{
    protected abstract bool UpgradeCopy { get; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SneckoCard.OverflowHoverTip,
        HoverTipFactory.FromCard<TyphoonFang>(UpgradeCopy)
    ];

    public async Task OnOverflowTriggeredAsync(PlayerChoiceContext choiceContext, SneckoCard source)
    {
        if (source.IsTyphoonAutoPlay
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.CombatState is not { } combatState
            || Owner.Player is not { } player)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
            if (enemies.Count == 0)
                break;

            var target = enemies[player.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
            var copy = (TyphoonFang)combatState.CreateCard<TyphoonFang>(player);
            if (UpgradeCopy)
            {
                CardCmd.Upgrade(copy);
            }
            copy.IsTyphoonAutoPlay = true;
            copy.AddKeyword(CardKeyword.Exhaust);
            await CardCmd.AutoPlay(choiceContext, copy, target);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == CombatSide.Player && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class TyphoonPower : TyphoonPowerBase
{
    protected override bool UpgradeCopy => false;
}

public sealed class TyphoonPlusPower : TyphoonPowerBase
{
    protected override bool UpgradeCopy => true;
}

public sealed class UnendingSupplyPower : SneckoPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DownfallEcho.EchoHoverTip,
        SneckoCard.OffclassHoverTip
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Owner.CombatState is not { } combatState)
        {
            return;
        }

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var generated = SneckoOffclass.GenerateRandomOffclassCombatCard(combatState, player);
            if (generated is null)
                break;

            var echo = DownfallEcho.MakeEcho(generated);
            if (echo is not null)
            {
                await CardPileCmd.AddGeneratedCardToCombat(echo, PileType.Hand, player);
            }
        }
    }
}

public sealed class VenomPower : SneckoPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (applier is null
            || power.Owner != Owner
            || power is VenomPower
            || !Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || !SneckoMechanics.IsHostileDebuffApplied(power, amount, applier))
        {
            return;
        }

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: applier);
    }
}
