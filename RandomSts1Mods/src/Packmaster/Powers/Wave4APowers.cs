using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Cards.DimensionGate;
using Packmaster.Core;
using Packmaster.Packs;

namespace Packmaster.Powers;

// ============================================================================
// DimensionGate Powers
// ============================================================================

public sealed class SchemeNextTurnPower : PackmasterPower
{
    protected override string IconKey => "scheme_next_turn_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        int amt = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (amt > 0)
        {
            await PowerCmd.Apply<SchemePower>(choiceContext, Owner, amt, Owner, null);
        }
    }
}

public sealed class SchemePower : PackmasterPower
{
    protected override string IconKey => "scheme_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private CardModel? _pendingDecrement;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner?.Creature != Owner || Amount <= 0 || _pendingDecrement is not null)
            return playCount;

        int resolvedCost = card.EnergyCost.GetResolved();
        if (resolvedCost <= 1 && !card.EnergyCost.CostsX)
        {
            _pendingDecrement = card;
            return playCount + 1;
        }
        return playCount;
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
        if (side == CombatSide.Player)
        {
            _pendingDecrement = null;
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class TomeOfIntellectPower : PackmasterPower
{
    protected override string IconKey => "tome_of_intellect_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var scroll = CombatState.CreateCard<ScrollOfIntellect>(player);
            await CardPileCmd.AddGeneratedCardToCombat(scroll, PileType.Draw, player, CardPilePosition.Random);
        }
    }
}

// ============================================================================
// Anomaly Powers
// ============================================================================

public sealed class MindOverMatterPower : PackmasterPower
{
    protected override string IconKey => "mind_over_matter_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner?.Creature != Owner || Amount <= 0)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}

public sealed class ThoughtweavingPower : PackmasterPower
{
    protected override string IconKey => "thoughtweaving_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private bool _drawing;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_drawing || cardPlay.Card.Owner?.Creature != Owner || Amount <= 0)
            return;

        if (cardPlay.Card.Type is not (CardType.Attack or CardType.Skill))
            return;

        var player = Owner.Player;
        if (player?.PlayerCombatState is not { } pcs)
            return;

        CardType wantType = cardPlay.Card.Type == CardType.Attack ? CardType.Skill : CardType.Attack;
        string? playedPack = PackRegistry.GetForCard(cardPlay.Card)?.Id;

        _drawing = true;
        try
        {
            int drawn = 0;
            for (int i = 0; i < Amount; i++)
            {
                var candidates = pcs.DrawPile.Cards
                    .Where(c => c.Type == wantType
                        && (playedPack is null || PackRegistry.GetForCard(c)?.Id != playedPack))
                    .ToList();
                if (candidates.Count == 0)
                    break;

                var pick = candidates[player.RunState.Rng.CombatCardSelection.NextInt(candidates.Count)];
                await CardPileCmd.Add(pick, PileType.Hand);
                drawn++;
            }
            if (drawn > 0)
            {
                Flash();
            }
        }
        finally
        {
            _drawing = false;
        }
    }
}

// ============================================================================
// ContentCreator Powers
// ============================================================================

public sealed class CozyChairPower : PackmasterPower
{
    protected override string IconKey => "cozy_chair_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner?.Creature != Owner || Amount <= 0)
            return playCount;
        return playCount + Amount;
    }
}

public sealed class FrostprimePower : PackmasterPower
{
    protected override string IconKey => "frostprime_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public int FrostOrbCount { get; set; } = 1;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        Flash();
        for (int i = 0; i < FrostOrbCount; i++)
        {
            await OrbCmd.Channel<FrostOrb>(choiceContext, player);
        }
        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            await PowerCmd.Apply<FrostbitePower>(choiceContext, enemy, Amount, Owner, null);
        }
    }
}

public sealed class HuttsGambleEnergyPower : PackmasterPower
{
    protected override string IconKey => "hutts_gamble_energy_power";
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
        if (target == Owner && result.UnblockedDamage > 0 && props.IsPoweredAttack())
        {
            Flash();
            await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        int amt = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (amt > 0)
        {
            await PlayerCmd.GainEnergy(amt, player);
        }
    }
}

public sealed class HuttsGambleDrawPower : PackmasterPower
{
    protected override string IconKey => "hutts_gamble_draw_power";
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
        if (target == Owner && result.UnblockedDamage > 0 && props.IsPoweredAttack())
        {
            Flash();
            await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        int amt = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (amt > 0)
        {
            await CardPileCmd.Draw(choiceContext, amt, player);
        }
    }
}

public sealed class RetromationPower : PackmasterPower
{
    protected override string IconKey => "retromation_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner)
            return;

        var activeIds = PackRunState.GetActivePackIds(player);
        var selectedIds = activeIds is not null
            ? new HashSet<string>(activeIds, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unselectedCardTypes = PackRegistry.AllPacks
            .Where(p => !selectedIds.Contains(p.Id))
            .SelectMany(p => p.CardTypes)
            .Distinct()
            .ToList();
        if (unselectedCardTypes.Count == 0)
        {
            unselectedCardTypes = PackRegistry.AllPacks.SelectMany(p => p.CardTypes).Distinct().ToList();
        }
        if (unselectedCardTypes.Count == 0)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var type = unselectedCardTypes[player.RunState.Rng.CombatCardGeneration.NextInt(unselectedCardTypes.Count)];
            var template = ModelDb.AllCards.FirstOrDefault(c => c.GetType() == type);
            if (template is null)
                continue;

            var card = CombatState.CreateCard(template, player);
            card.AddKeyword(CardKeyword.Ethereal);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        }
    }
}

// ============================================================================
// MonsterHunter Powers
// ============================================================================

public static class MonsterHunterHelper
{
    public static bool IsEliteOrBossCombat(ICombatState? combatState) =>
        combatState?.Encounter?.RoomType is MegaCrit.Sts2.Core.Rooms.RoomType.Elite
            or MegaCrit.Sts2.Core.Rooms.RoomType.Boss;

    public static async Task ApplyHuntedAsync(
        PlayerChoiceContext choiceContext,
        ICombatState combatState,
        Creature target,
        Creature applier,
        CardModel? cardSource,
        int amount)
    {
        if (!target.IsAlive || amount <= 0)
            return;

        // Clear Hunter's Mark on other enemies first, apply NotHunted to other enemies.
        foreach (var enemy in combatState.HittableEnemies.ToList())
        {
            if (enemy == target)
            {
                if (enemy.GetPower<NotHuntedPower>() is { } nh)
                {
                    await PowerCmd.Remove(nh);
                }
            }
            else
            {
                if (enemy.GetPower<HuntersMarkPower>() is { } hm)
                {
                    await PowerCmd.Remove(hm);
                }
                await PowerCmd.Apply<NotHuntedPower>(choiceContext, enemy, amount, applier, cardSource);
            }
        }

        await PowerCmd.Apply<HuntersMarkPower>(choiceContext, target, amount, applier, cardSource);
    }
}

public sealed class HuntersMarkPower : PackmasterPower
{
    protected override string IconKey => "hunters_mark_power";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && props.IsPoweredAttack() && Amount > 0)
        {
            return 1m + (Amount * 0.10m);
        }
        return 1m;
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner || wasRemovalPrevented)
            return;

        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            if (enemy.GetPower<NotHuntedPower>() is { } nh)
            {
                await PowerCmd.Remove(nh);
            }
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class NotHuntedPower : PackmasterPower
{
    protected override string IconKey => "not_hunted_power";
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
        if (target == Owner && props.IsPoweredAttack() && Amount > 0)
        {
            return Math.Max(0.10m, 1m - (Amount * 0.10m));
        }
        return 1m;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class PerfectGuardPower : PackmasterPower
{
    protected override string IconKey => "perfect_guard_power";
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
        if (target == Owner && result.BlockedDamage > 0 && result.UnblockedDamage == 0 && Owner.Block == 0)
        {
            int amt = Amount;
            Flash();
            await PowerCmd.Remove(this);
            if (amt > 0)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, amt, Owner, null);
            }
        }
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature == Owner)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class EnragePowerPlayer : PackmasterPower
{
    protected override string IconKey => "enrage_power_player";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player)
            return;

        bool anyEnemyIntendsAttack = CombatState.HittableEnemies.Any(e =>
            e.Monster?.NextMove?.Intents.Any(i => i is MegaCrit.Sts2.Core.MonsterMoves.Intents.AttackIntent) == true);

        if (!anyEnemyIntendsAttack && Amount > 0)
        {
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}

public sealed class DelayedDamagePower : PackmasterPower
{
    protected override string IconKey => "delayed_damage_power";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private int _turnsRemaining = 2;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player)
            return;

        _turnsRemaining--;
        if (_turnsRemaining <= 0)
        {
            int dmg = Amount;
            Flash();
            await PowerCmd.Remove(this);
            if (dmg > 0 && Owner.IsAlive)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    [Owner],
                    dmg,
                    ValueProp.Unpowered,
                    dealer: CombatState.Players.FirstOrDefault()?.Creature,
                    cardSource: null,
                    cardPlay: null);
            }
        }
    }
}

public sealed class TimePiecePower : PackmasterPower
{
    protected override string IconKey => "time_piece_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private int _cardsPlayed;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature != Owner || Amount <= 0)
            return;

        _cardsPlayed++;
        if (_cardsPlayed >= 12)
        {
            _cardsPlayed = 0;
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}

public sealed class MhInvinciblePower : PackmasterPower
{
    protected override string IconKey => "mh_invincible_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private int _hpLostThisTurn;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature == Owner)
        {
            _hpLostThisTurn = 0;
        }
        return Task.CompletedTask;
    }

    public override decimal ModifyHpLostAfterOsty(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (!CombatManager.Instance.IsInProgress || target != Owner || amount <= 0m)
            return amount;

        int remaining = Math.Max(0, Amount - _hpLostThisTurn);
        decimal capped = Math.Min(amount, remaining);
        _hpLostThisTurn += (int)capped;
        return capped;
    }
}

public sealed class GuardianShieldPower : PackmasterPower
{
    protected override string IconKey => "guardian_shield_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && Amount > 0)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}
