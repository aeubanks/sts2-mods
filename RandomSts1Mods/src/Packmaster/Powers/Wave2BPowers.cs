using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Character;
using Packmaster.Core;

namespace Packmaster.Powers;

// ============================================================================
// Wave 2B Shared Helpers & Interfaces
// ============================================================================

public interface IFlowListener
{
    Task OnFlowAsync(PlayerChoiceContext choiceContext, Player player, IReadOnlyList<CardModel> discarded);
}

public interface IOnFlowCard
{
    Task OnFlowAsync(PlayerChoiceContext choiceContext, Player player);
}

public interface IOnChargeUpConsumedCard
{
    Task OnChargeUpConsumedAsync(PlayerChoiceContext choiceContext, Player player);
}

public static class FlowHelper
{
    public static async Task FlowAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        CardModel? source,
        Func<IReadOnlyList<CardModel>, Task>? onDiscarded = null)
    {
        if (player.PlayerCombatState is not { } pcs || player.Creature.CombatState is not { } combatState)
            return;

        IReadOnlyList<CardModel> discarded = Array.Empty<CardModel>();
        if (pcs.Hand.Cards.Count > 0 && !CombatManager.Instance.IsOverOrEnding)
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 0, pcs.Hand.Cards.Count);
            AbstractModel selectSource = source is not null ? source : player.Character;
            var selected = (await CardSelectCmd.FromHandForDiscard(choiceContext, player, prefs, null, selectSource)).ToList();
            if (selected.Count > 0)
            {
                await CardCmd.Discard(choiceContext, selected);
                discarded = selected;
            }
        }

        if (discarded.Count > 0)
        {
            if (onDiscarded is not null)
            {
                await onDiscarded(discarded);
            }

            foreach (var power in player.Creature.Powers.OfType<IFlowListener>().ToList())
            {
                await power.OnFlowAsync(choiceContext, player, discarded);
            }

            foreach (var enemy in combatState.HittableEnemies.ToList())
            {
                foreach (var power in enemy.Powers.OfType<IFlowListener>().ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await power.OnFlowAsync(choiceContext, player, discarded);
                    }
                }
            }

            int drawNextTurn = discarded.Count / 2;
            if (drawNextTurn > 0 && player.Creature.IsAlive)
            {
                await PowerCmd.Apply<FlowPower>(choiceContext, player.Creature, drawNextTurn, player.Creature, source);
            }
        }

        var allCards = pcs.DiscardPile.Cards
            .Concat(pcs.DrawPile.Cards)
            .Concat(pcs.Hand.Cards)
            .Concat(pcs.ExhaustPile.Cards)
            .OfType<IOnFlowCard>()
            .ToList();

        foreach (var card in allCards)
        {
            await card.OnFlowAsync(choiceContext, player);
        }
    }
}

public static class AmplifyHelper
{
    public static bool CanAmplify(Player? player, int cardEffectiveCost, int extraCost)
    {
        if (player?.PlayerCombatState is not { } pcs)
            return false;

        if (player.Creature.GetPower<FreeAmplifyPower>() is { Amount: > 0 })
            return true;

        return pcs.Energy >= cardEffectiveCost + extraCost;
    }

    public static async Task<bool> TryPayAmplifyAsync(Player player, int extraCost)
    {
        if (player.PlayerCombatState is not { } pcs)
            return false;

        if (player.Creature.GetPower<FreeAmplifyPower>() is { Amount: > 0 } freePower)
        {
            freePower.TriggerFlash();
            await PowerCmd.Decrement(freePower);
            PackmasterCombatTrackers.RecordAmplified(player);
            return true;
        }

        if (pcs.Energy >= extraCost)
        {
            await PlayerCmd.LoseEnergy(extraCost, player);
            PackmasterCombatTrackers.RecordAmplified(player);
            return true;
        }

        return false;
    }
}

public static class PrismaticHelper
{
    private static readonly Type[] ExternalPoolTypes =
    [
        typeof(IroncladCardPool),
        typeof(SilentCardPool),
        typeof(DefectCardPool),
        typeof(RegentCardPool),
        typeof(NecrobinderCardPool),
        typeof(ColorlessCardPool),
    ];

    public static bool IsDifferentColor(CardModel card, Player? player)
    {
        var ownPool = player?.Character.CardPool;
        return ownPool is null ? card.Pool is not PackmasterCardPool : card.Pool != ownPool;
    }

    public static bool HasPlayedDifferentColorThisTurn(Player? player)
    {
        if (player?.Creature.CombatState is not { } cs)
            return false;
        return CombatManager.Instance.History.CardPlaysFinished.Any(e =>
            e.HappenedThisTurn(cs)
            && e.CardPlay.Card.Owner == player
            && IsDifferentColor(e.CardPlay.Card, player));
    }

    public static int CountDifferentColorPlayedThisCombat(Player? player)
    {
        if (player is null)
            return 0;
        return CombatManager.Instance.History.CardPlaysFinished.Count(e =>
            e.CardPlay.Card.Owner == player
            && IsDifferentColor(e.CardPlay.Card, player));
    }

    public static List<CardModel> GetRandomDifferentColorCards(
        Player player,
        ICombatState combatState,
        int count,
        CardType? typeFilter = null,
        CardRarity? rarityFilter = null,
        bool distinct = false)
    {
        var ownPool = player.Character.CardPool;
        var candidates = ModelDb.AllCards
            .Where(c =>
                c.Pool != ownPool
                && ExternalPoolTypes.Contains(c.Pool.GetType())
                && (rarityFilter.HasValue
                    ? c.Rarity == rarityFilter.Value
                    : c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
                && (typeFilter.HasValue
                    ? c.Type == typeFilter.Value
                    : c.Type is CardType.Attack or CardType.Skill or CardType.Power)
                && c.CanBeGeneratedInCombat)
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal)
            .ToList();

        var result = new List<CardModel>();
        if (candidates.Count == 0)
            return result;

        var rng = player.RunState.Rng.CombatCardGeneration;
        var pool = new List<CardModel>(candidates);
        for (int i = 0; i < count && pool.Count > 0; i++)
        {
            int idx = rng.NextInt(pool.Count);
            var template = pool[idx];
            if (distinct)
            {
                pool.RemoveAt(idx);
            }
            result.Add(combatState.CreateCard(template, player));
        }

        return result;
    }
}

// ============================================================================
// Creativity Pack Powers (3)
// ============================================================================

public sealed class FirewallPower : PackmasterPower
{
    protected override string IconKey => "firewall";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override async Task AfterCardEnteredCombat(CardModel card)
    {
        if (Owner.Player is not { } player || card.Owner != player)
            return;
        if (card.Type != CardType.Status)
            return;
        if (card.Pile is not { Type: PileType.Hand or PileType.Draw or PileType.Discard })
            return;

        Flash();
        await CardCmd.Exhaust(new BlockingPlayerChoiceContext(), card);
    }
}

public sealed class MakeshiftShieldPower : PackmasterPower
{
    protected override string IconKey => "makeshift_shield";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (Owner.Player is not { } player || (card.Owner != player && creator != player))
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class MakeshiftSwordPower : PackmasterPower
{
    protected override string IconKey => "makeshift_sword";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (Owner.Player is not { } player || (card.Owner != player && creator != player))
            return;

        Flash();
        await PowerCmd.Apply<VigorPower>(new BlockingPlayerChoiceContext(), Owner, Amount, Owner, null);
    }
}

// ============================================================================
// Go With The Flow Pack Powers (4)
// ============================================================================

public sealed class AqueductsPower : PackmasterPower
{
    protected override string IconKey => "aqueducts";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (fromHandDraw || Owner.Player is not { } player || card.Owner != player)
            return;
        if (CombatState is null || CombatManager.Instance.IsOverOrEnding)
            return;

        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count == 0)
            return;

        Flash();
        await CreatureCmd.Damage(choiceContext, enemies, Amount, ValueProp.Unpowered, Owner, null, null);
    }
}

public sealed class FlowPower : PackmasterPower
{
    protected override string IconKey => "flow";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
            return;

        int drawCount = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (drawCount > 0)
        {
            await CardPileCmd.Draw(choiceContext, drawCount, player, fromHandDraw: false);
        }
    }
}

public sealed class PneumaticsPower : PackmasterPower
{
    protected override string IconKey => "pneumatics";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
            return;

        Flash();
        await PowerCmd.Decrement(this);
        await FlowHelper.FlowAsync(choiceContext, player, null);
    }
}

public sealed class ReleaseValvePower : PackmasterPower, IFlowListener
{
    protected override string IconKey => "release_valve";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public async Task OnFlowAsync(PlayerChoiceContext choiceContext, Player player, IReadOnlyList<CardModel> discarded)
    {
        if (!Owner.IsAlive || discarded.Count == 0)
            return;

        Flash();
        for (int i = 0; i < discarded.Count && Owner.IsAlive; i++)
        {
            await CreatureCmd.Damage(choiceContext, [Owner], Amount, ValueProp.Unpowered, dealer: player.Creature, cardSource: null, cardPlay: null);
        }
    }
}

// ============================================================================
// Marisa Pack Powers (5)
// ============================================================================

public sealed class BuildingChargePower : PackmasterPower
{
    protected override string IconKey => "building_charge";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player || cardPlay.Card.Owner != player)
            return;

        Flash();
        await PowerCmd.Apply<ChargeUpPower>(new BlockingPlayerChoiceContext(), Owner, Amount, Owner, null);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class ChargeUpPower : PackmasterPower
{
    public const int Threshold = 6;
    private bool _consumeOnCurrentAttack;

    protected override string IconKey => "charge_up";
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
        if (dealer == Owner && props.IsPoweredAttack() && Amount >= Threshold)
            return 2m;
        return 1m;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Owner.Player is { } player && cardPlay.Card.Owner == player && cardPlay.Card.Type == CardType.Attack && Amount >= Threshold)
        {
            _consumeOnCurrentAttack = true;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_consumeOnCurrentAttack || Owner.Player is not { } player || cardPlay.Card.Owner != player || cardPlay.Card.Type != CardType.Attack)
            return;

        _consumeOnCurrentAttack = false;
        if (Amount < Threshold)
            return;

        Flash();
        await PowerCmd.ModifyAmount(choiceContext, this, -Threshold, Owner, null);

        if (player.PlayerCombatState is { } pcs)
        {
            var targets = pcs.DrawPile.Cards
                .Concat(pcs.DiscardPile.Cards)
                .OfType<IOnChargeUpConsumedCard>()
                .ToList();

            foreach (var card in targets)
            {
                await card.OnChargeUpConsumedAsync(choiceContext, player);
            }
        }
    }
}

public sealed class EventHorizonPower : PackmasterPower
{
    protected override string IconKey => "event_horizon";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player)
            return;

        Flash();
        await PowerCmd.Apply<VigorPower>(new BlockingPlayerChoiceContext(), Owner, Amount, Owner, null);
    }
}

public sealed class FreeAmplifyPower : PackmasterPower
{
    protected override string IconKey => "free_amplify";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal void TriggerFlash() => Flash();
}

public sealed class StarCasketPower : PackmasterPower
{
    protected override string IconKey => "star_casket";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterBlockGained(Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (creature != Owner || amount <= 0m)
            return;

        Flash();
        await PowerCmd.Apply<ChargeUpPower>(new BlockingPlayerChoiceContext(), Owner, Amount, Owner, null);
    }
}

// ============================================================================
// Prismatic Pack Powers (2)
// ============================================================================

public sealed class FlawlessPrismPower : PackmasterPower
{
    protected override string IconKey => "flawless_prism";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || CombatState is null)
            return;

        Flash();
        var cards = PrismaticHelper.GetRandomDifferentColorCards(player, CombatState, Amount, CardType.Power);
        foreach (var card in cards)
        {
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        }
    }
}

public sealed class QuirionDryadPower : PackmasterPower
{
    private HashSet<ModelId> _playedPools = new();

    protected override string IconKey => "quirion_dryad";

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _playedPools = new HashSet<ModelId>(_playedPools);
    }
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player || cardPlay.Card.Owner != player)
            return;

        if (_playedPools.Add(cardPlay.Card.Pool.Id))
        {
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}

// ============================================================================
// Replicators Pack Powers (3)
// ============================================================================

public sealed class DuplicationPackmasterPower : PackmasterPower
{
    protected override string IconKey => "duplication_packmaster";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner.Creature != Owner || Amount <= 0)
            return playCount;
        return playCount + 1;
    }

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        Flash();
        await PowerCmd.Decrement(this);
        if (Owner.GetPower<IterativeDesignPower>() is { } iter)
        {
            await iter.TriggerOnDuplicateAsync();
        }
    }
}

public sealed class IterativeDesignPower : PackmasterPower
{
    protected override string IconKey => "iterative_design";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player || cardPlay.Card.Owner != player)
            return;

        if (PackmasterCombatTrackers.IsCreatedCard(player, cardPlay.Card))
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }

    internal async Task TriggerOnDuplicateAsync()
    {
        if (!Owner.IsAlive)
            return;
        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class EnergyDrinkPower : PackmasterPower
{
    private int _shuffleProgress;
    private int _pendingShuffleCount;

    protected override string IconKey => "energy_drink";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override void ModifyShuffleOrder(Player player, List<CardModel> cards, bool isInitialShuffle)
    {
        if (player == Owner.Player && !isInitialShuffle)
        {
            _pendingShuffleCount += cards.Count;
        }
    }

    public override async Task AfterShuffle(PlayerChoiceContext choiceContext, Player shuffler)
    {
        if (shuffler != Owner.Player || _pendingShuffleCount <= 0)
            return;

        int shuffled = _pendingShuffleCount;
        _pendingShuffleCount = 0;
        await AddShuffledCardsAsync(shuffled);
    }

    public override async Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (Owner.Player is not { } player || card.Owner != player)
            return;

        if (card.Pile?.Type == PileType.Draw)
        {
            await AddShuffledCardsAsync(1);
        }
    }

    internal async Task AddShuffledCardsAsync(int count)
    {
        if (count <= 0 || !Owner.IsAlive)
            return;

        _shuffleProgress += count;
        int triggers = _shuffleProgress / 10;
        _shuffleProgress %= 10;
        if (triggers > 0)
        {
            Flash();
            await PowerCmd.Apply<DuplicationPackmasterPower>(new BlockingPlayerChoiceContext(), Owner, triggers * Amount, Owner, null);
        }
    }
}
