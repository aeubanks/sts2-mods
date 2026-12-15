using Packmaster.Cards.Pinnacle;
using Packmaster.Cards.Rimworld;
using Packmaster.Cards.Rip;
using Packmaster.Core;

namespace Packmaster.Powers;

// ============================================================================
// Oddities Powers
// ============================================================================

public sealed class AutoBattlerPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || player.PlayerCombatState is not { } pcs)
            return;

        // Auto-play the leftmost playable card if available (safe loop capped to avoid infinite loops).
        int played = 0;
        while (played < 3 && !CombatManager.Instance.IsOverOrEnding && Owner.IsAlive)
        {
            var next = pcs.Hand.Cards.FirstOrDefault(c => c.CanPlay());
            if (next is null)
                break;

            var target = next.TargetType == TargetType.AnyEnemy
                ? CombatState.HittableEnemies.FirstOrDefault()
                : null;
            if (next.TargetType == TargetType.AnyEnemy && target is null)
                break;

            Flash();
            int cost = Math.Max(0, next.EnergyCost.GetResolved());
            if (cost > 0 && pcs.Energy >= cost)
            {
                await PlayerCmd.LoseEnergy(cost, player);
            }
            await CardCmd.AutoPlay(choiceContext, next, target, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: false);
            played++;
        }
    }
}

public sealed class FinalFormPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private List<CardModel> _storedCards = new();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _storedCards = new List<CardModel>(_storedCards);
    }

    public void StoreCard(CardModel card) => _storedCards.Add(card);

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || _storedCards.Count == 0)
            return;

        Flash();
        foreach (var stored in _storedCards.ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding || !Owner.IsAlive)
                break;

            var copy = CombatState.CloneCard(stored);
            copy.EnergyCost.SetThisTurnOrUntilPlayed(0);
            copy.AddKeyword(CardKeyword.Exhaust);
            var target = copy.TargetType == TargetType.AnyEnemy
                ? CombatState.HittableEnemies.FirstOrDefault()
                : null;
            await CardCmd.AutoPlay(choiceContext, copy, target, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
        }

        await PowerCmd.Decrement(this);
    }
}

// ============================================================================
// Pinnacle Powers
// ============================================================================

public sealed class CookingPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private int _step;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != CombatSide.Player || Owner.Player is not { } player)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            CardModel croquette = (_step % 4) switch
            {
                0 => CombatState.CreateCard<FriendshipCroquettes>(player),
                1 => CombatState.CreateCard<FishyCroquettes>(player),
                2 => CombatState.CreateCard<MeatyCroquettes>(player),
                _ => CombatState.CreateCard<MysteryCroquettes>(player),
            };
            _step++;
            await CardPileCmd.AddGeneratedCardToCombat(croquette, PileType.Hand, player);
        }
    }
}

public sealed class CookingPlusPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private int _step;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side != CombatSide.Player || Owner.Player is not { } player)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            CardModel croquette = (_step % 4) switch
            {
                0 => CombatState.CreateCard<FriendshipCroquettes>(player),
                1 => CombatState.CreateCard<FishyCroquettes>(player),
                2 => CombatState.CreateCard<MeatyCroquettes>(player),
                _ => CombatState.CreateCard<MysteryCroquettes>(player),
            };
            CardCmd.Upgrade(croquette);
            _step++;
            await CardPileCmd.AddGeneratedCardToCombat(croquette, PileType.Hand, player);
        }
    }
}

public sealed class PocketTournamentPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        int rolls = Amount;
        Flash();
        await PowerCmd.Remove(this);

        var rng = player.RunState.Rng.CombatCardGeneration;
        for (int i = 0; i < rolls; i++)
        {
            switch (rng.NextInt(4))
            {
                case 0:
                    await CardPileCmd.Draw(choiceContext, 1m, player);
                    break;
                case 1:
                    await PlayerCmd.GainEnergy(1, player);
                    break;
                case 2:
                    await PowerCmd.Apply<VigorPower>(choiceContext, Owner, 5m, Owner, null);
                    break;
                default:
                    await CreatureCmd.GainBlock(Owner, 3m, ValueProp.Unpowered, null);
                    break;
            }
        }
    }
}

// ============================================================================
// Pixie Helper & Powers
// ============================================================================

public static class PixieHelper
{
    public static bool IsForeign(CardModel card, Player? owner)
    {
        if (PackmasterCardModifiers.IsPaintedForeign(card))
            return true;
        if (owner is null)
            return false;
        return card.Pool != owner.Character.CardPool;
    }

    public static CardModel? CreateRandomForeignCard(
        ICombatState combatState,
        Player owner,
        CardType? filterType = null,
        int? filterCost = null)
    {
        var candidates = ModelDb.AllCards
            .Where(c => c.Pool != owner.Character.CardPool
                && c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                && c.Type is CardType.Attack or CardType.Skill or CardType.Power
                && (filterType is null || c.Type == filterType.Value)
                && (filterCost is null || (!c.EnergyCost.CostsX && c.EnergyCost.Canonical == filterCost.Value)))
            .OrderBy(c => c.Id.Entry, StringComparer.Ordinal)
            .ToList();

        if (candidates.Count == 0 && filterCost is not null)
        {
            candidates = ModelDb.AllCards
                .Where(c => c.Pool != owner.Character.CardPool
                    && c.CanBeGeneratedInCombat
                    && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                    && c.Type is CardType.Attack or CardType.Skill or CardType.Power
                    && (filterType is null || c.Type == filterType.Value))
                .OrderBy(c => c.Id.Entry, StringComparer.Ordinal)
                .ToList();
        }

        if (candidates.Count == 0)
            return null;

        var template = candidates[owner.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count)];
        return combatState.CreateCard(template, owner);
    }
}

public sealed class CosmicConverterPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        var (lastType, lastCost) = PackmasterCombatTrackers.GetLastCardPlayedInfo(player);
        CardType? filterType = lastType is CardType.Attack or CardType.Skill or CardType.Power ? lastType : null;
        int? filterCost = lastCost >= 0 ? lastCost : null;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var card = PixieHelper.CreateRandomForeignCard(CombatState, player, filterType, filterCost);
            if (card is not null)
            {
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
            }
        }
    }
}

public sealed class FetchPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature != Owner || Owner.Player is not { } player)
            return;
        if (cardPlay.Card.Type == CardType.Skill && PixieHelper.IsForeign(cardPlay.Card, player))
        {
            int drawAmt = Amount;
            Flash();
            await PowerCmd.Remove(this);
            if (drawAmt > 0)
            {
                await CardPileCmd.Draw(choiceContext, drawAmt, player);
            }
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == CombatSide.Player)
            await PowerCmd.Remove(this);
    }
}

public sealed class NeutronStarPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature != Owner || Owner.Player is not { } player)
            return;
        if (cardPlay.Card.Type == CardType.Attack && PixieHelper.IsForeign(cardPlay.Card, player))
        {
            int amt = Amount;
            Flash();
            await PowerCmd.Remove(this);
            if (amt > 0)
            {
                await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner, amt, Owner, null);
            }
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == CombatSide.Player)
            await PowerCmd.Remove(this);
    }
}

public sealed class StarShowerPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature != Owner || Owner.Player is not { } player)
            return;
        if (cardPlay.Card.Type == CardType.Attack && PixieHelper.IsForeign(cardPlay.Card, player))
        {
            int dmg = Amount;
            Flash();
            await PowerCmd.Remove(this);
            var enemies = CombatState.HittableEnemies.ToList();
            if (dmg > 0 && enemies.Count > 0)
            {
                var target = enemies[player.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
                await CreatureCmd.Damage(choiceContext, [target], dmg, ValueProp.Unpowered, dealer: Owner, cardSource: null, cardPlay: null);
            }
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == CombatSide.Player)
            await PowerCmd.Remove(this);
    }
}

// ============================================================================
// Rimworld Powers
// ============================================================================

public sealed class CatharsisPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private CardModel? _pendingDecrement;

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (card.Owner?.Creature == Owner && Amount > 0)
        {
            modifiedCost = 0m;
            return true;
        }
        modifiedCost = originalCost;
        return false;
    }

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner?.Creature != Owner || Amount <= 0 || _pendingDecrement is not null)
            return playCount;

        _pendingDecrement = card;
        return playCount + 1;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_pendingDecrement is not null && cardPlay.Card == _pendingDecrement)
        {
            _pendingDecrement = null;
            Flash();
            await PowerCmd.Decrement(this);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner))
            return;
        if (side == CombatSide.Player)
        {
            _pendingDecrement = null;
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class HoldCardPower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private List<(Player Owner, CardModel Card)> _held = new();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _held = new List<(Player Owner, CardModel Card)>(_held);
    }

    public void HoldCard(Player owner, CardModel card) => _held.Add((owner, card));

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner || wasRemovalPrevented)
            return;

        foreach (var (owner, card) in _held.ToList())
        {
            if (owner.Creature.IsAlive)
            {
                var copy = CombatState.CloneCard(card);
                await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, owner);
            }
        }
        _held.Clear();
    }
}

public sealed class LuciferiumAddictionPower : PackmasterPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        await PowerCmd.Decrement(this);
        if (Amount <= 0)
        {
            Flash();
            for (int i = 0; i < 2; i++)
            {
                var despair = CombatState.CreateCard<Despair>(player);
                await CardPileCmd.AddGeneratedCardToCombat(despair, PileType.Hand, player);
            }
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, -5m, Owner, null);
        }
    }
}

public sealed class PyromaniacPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || player.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        var hand = pcs.Hand.Cards.ToList();
        if (hand.Count == 0)
            return Task.CompletedTask;

        Flash();
        for (int i = 0; i < Amount && hand.Count > 0; i++)
        {
            var pick = hand[player.RunState.Rng.CombatCardSelection.NextInt(hand.Count)];
            PackmasterCardModifiers.SetOnFire(pick, 1);
        }
        return Task.CompletedTask;
    }
}

public sealed class SpikeTrapPower : PackmasterPower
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
        if (target == Owner && dealer is not null && dealer != Owner && dealer.IsAlive && props.IsPoweredAttack() && Amount > 0)
        {
            int dmg = Amount;
            Flash();
            await PowerCmd.Remove(this);
            await CreatureCmd.Damage(choiceContext, [dealer], dmg, ValueProp.Unpowered, dealer: Owner, cardSource: null, cardPlay: null);
        }
    }
}

public sealed class TradeBeaconPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private bool _triggeredThisTurn;
    private bool _drawing;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature == Owner)
            _triggeredThisTurn = false;
        return Task.CompletedTask;
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (fromHandDraw || _triggeredThisTurn || _drawing || card.Owner?.Creature != Owner || Owner.Player is not { } player)
            return;

        await TriggerAsync(choiceContext, player);
    }

    public override async Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (_triggeredThisTurn || _drawing || card.Owner?.Creature != Owner || Owner.Player is not { } player)
            return;

        await TriggerAsync(choiceContext, player);
    }

    private async Task TriggerAsync(PlayerChoiceContext choiceContext, Player player)
    {
        _triggeredThisTurn = true;
        _drawing = true;
        try
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, Amount, player);
        }
        finally
        {
            _drawing = false;
        }
    }
}

// ============================================================================
// Rip Helper & Power
// ============================================================================

public interface IRipArtCard
{
    void ConfigureFromSource(CardModel source);
}

public interface IRipCard
{
    Task OnRippedAsync(PlayerChoiceContext choiceContext);
}

public static class RipHelper
{
    public static bool IsArtOrStatus(CardModel card) =>
        card is IRipArtCard || card.Type == CardType.Status;

    public static async Task RipCardAsync(
        PlayerChoiceContext choiceContext,
        ICombatState combatState,
        Player owner,
        CardModel card)
    {
        if (card.Pile?.Type != PileType.Hand
            || card.Owner != owner
            || !PackmasterCardModifiers.IsRippableCard(card)
            || !owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        // Build Text half: 0-cost Exhaust copy keeping full card text/effect/upgrades.
        var textCard = combatState.CloneCard(card);
        PackmasterCardModifiers.MarkAsRipTextHalf(textCard);
        textCard.AddKeyword(CardKeyword.Exhaust);
        textCard.RemoveKeyword(CardKeyword.Unplayable);
        if (!textCard.EnergyCost.CostsX && textCard.EnergyCost.Canonical > 0)
        {
            textCard.EnergyCost.SetThisCombat(0);
        }

        // Build Art half: Exhaust card keeping original art, title, and cost (inert unless Art Attack).
        CardModel artCard = card is ArtAttack
            ? combatState.CreateCard<ArtAttackArtCard>(owner)
            : combatState.CreateCard<RipArtCard>(owner);
        ((IRipArtCard)artCard).ConfigureFromSource(card);

        if (!NonInteractiveMode.IsActive)
        {
            SfxCmd.Play("event:/sfx/ui/clicks/ui_click");
        }

        await CardPileCmd.RemoveFromCombat(card);
        PackmasterCombatTrackers.RecordCardRipped(owner, combatState);

        // Run "When ripped" effects before adding the new halves (matching StS 1 Hazardous Strike).
        if (card is IRipCard ripCard && owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await ripCard.OnRippedAsync(choiceContext);
        }

        if (owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.AddGeneratedCardToCombat(textCard, PileType.Hand, owner);
            await CardPileCmd.AddGeneratedCardToCombat(artCard, PileType.Hand, owner);
        }
    }
}

public sealed class DividedFuryPower : PackmasterPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || player.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        var candidates = pcs.Hand.Cards
            .Where(c => !PackmasterCardModifiers.IsRippableCard(c)
                && !PackmasterCardModifiers.IsRipTextHalf(c)
                && c is not IRipArtCard)
            .ToList();
        if (candidates.Count == 0)
            return Task.CompletedTask;

        Flash();
        for (int i = 0; i < Amount && candidates.Count > 0; i++)
        {
            int idx = player.RunState.Rng.CombatCardSelection.NextInt(candidates.Count);
            PackmasterCardModifiers.MarkRippable(candidates[idx]);
            candidates.RemoveAt(idx);
        }
        return Task.CompletedTask;
    }
}
