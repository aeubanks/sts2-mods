using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;

namespace Packmaster.Powers;

// ===== AggressionPack Powers =====
public sealed class AnimosityPower : PackmasterPower, IPackmasterStanceListener
{
    protected override string IconKey => "animosity";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature == Owner && Amount > 0 && StanceHelper.IsInStance<AggressionStancePower>(Owner))
        {
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }

    public async Task OnStanceChangedAsync(PlayerChoiceContext choiceContext, PackmasterStancePower? oldStance, PackmasterStancePower? newStance)
    {
        if (Amount > 0 && (oldStance is AggressionStancePower || newStance is AggressionStancePower))
        {
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}

public sealed class InnerFuryPower : PackmasterPower, IPackmasterStanceListener
{
    protected override string IconKey => "inner_fury";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public async Task OnStanceChangedAsync(PlayerChoiceContext choiceContext, PackmasterStancePower? oldStance, PackmasterStancePower? newStance)
    {
        if (Amount > 0 && (oldStance is AggressionStancePower || newStance is AggressionStancePower))
        {
            Flash();
            await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner, Amount, Owner, null);
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

// ===== AlignmentPack Powers =====
public sealed class GlimpsePower : PackmasterPower
{
    protected override string IconKey => "glimpse";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner.Creature == Owner && Amount > 0 && card.Keywords.Contains(CardKeyword.Ethereal))
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class RememberPower : PackmasterPower
{
    protected override string IconKey => "remember";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Amount <= 0 || Owner.Player is not { } player || player.PlayerCombatState is not { } pcs)
            return;

        if (pcs.Hand.IsEmpty)
            return;

        Flash();
        int maxCount = Math.Min(Amount, pcs.Hand.Cards.Count);
        var prefs = new CardSelectorPrefs(Title, 0, maxCount);
        var selected = await CardSelectCmd.FromHand(choiceContext, player, prefs, null, this);
        foreach (var card in selected)
        {
            await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Random);
        }
    }
}

public sealed class TrinePower : PackmasterPower
{
    protected override string IconKey => "trine";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner.Creature == Owner && Amount > 0)
        {
            return playCount + 1;
        }
        return playCount;
    }

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (card.Owner.Creature == Owner && Amount > 0)
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == Owner.Side && Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}

// ===== ArcanaPack Powers =====
public sealed class HangedPower : PackmasterPower
{
    protected override string IconKey => "hanged";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count == 0)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            enemies,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: Owner,
            cardSource: null,
            cardPlay: null);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == Owner.Side && Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class TheChariotPower : PackmasterPower
{
    protected override string IconKey => "the_chariot";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (card.Owner.Creature != Owner || Amount <= 0 || CombatState.CurrentSide != CombatSide.Player)
            return;

        Flash();
        await PowerCmd.Apply<VigorPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

// ===== BlacksmithsPack Power =====
public sealed class BlacksmithsShieldPower : PackmasterPower
{
    protected override string IconKey => "blacksmiths_shield";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || Amount <= 0)
            return;

        int upgrades = Math.Abs(cardPlay.Card.CurrentUpgradeLevel);
        if (upgrades > 0)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, upgrades * Amount, ValueProp.Unpowered, null);
        }
    }
}

// ===== BoardGamePack Powers & Helper =====
public interface IRerollBoardCard;

public static class DiceHelper
{
    public static async Task<int> RollDiceAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        int sides,
        int numDice = 1)
    {
        int advantage = 0;
        var oneTime = player.Creature.GetPower<OneTimeAdvantagePower>();
        if (oneTime is not null)
        {
            advantage += oneTime.Amount;
            await PowerCmd.Remove(oneTime);
        }
        var perm = player.Creature.GetPower<AdvantagePower>();
        if (perm is not null)
        {
            advantage += perm.Amount;
        }

        int total = 0;
        var rng = player.RunState.Rng.CombatCardSelection;
        for (int d = 0; d < numDice; d++)
        {
            int best = 0;
            for (int r = 0; r <= advantage; r++)
            {
                int roll = rng.NextInt(1, sides + 1);
                if (roll > best)
                    best = roll;
            }
            total += best;
        }

        if (total > 0)
        {
            await PowerCmd.Apply<DicePower>(choiceContext, player.Creature, total, player.Creature, null);
        }
        return total;
    }
}

public sealed class DicePower : PackmasterPower
{
    private CardModel? _consumingCard;
    private int _amountToConsume;

    protected override string IconKey => "dice";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _consumingCard = null;
        _amountToConsume = 0;
    }

    private static bool IsDiceAffectedCard(CardModel card) =>
        card.Type == CardType.Attack
        || card.DynamicVars.ContainsKey("Damage")
        || card.DynamicVars.ContainsKey("Block");

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer == Owner && props.IsPoweredAttack() && Amount > 0)
        {
            return Amount;
        }
        return 0m;
    }

    public override decimal ModifyBlockAdditive(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && props.IsPoweredCardOrMonsterMoveBlock() && Amount > 0)
        {
            return Amount;
        }
        return 0m;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature == Owner
            && Amount > 0
            && IsDiceAffectedCard(cardPlay.Card)
            && cardPlay.Card is not IRerollBoardCard)
        {
            _consumingCard = cardPlay.Card;
            _amountToConsume = Amount;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || Amount <= 0)
            return;

        if (!IsDiceAffectedCard(cardPlay.Card))
            return;

        if (cardPlay.Card is IRerollBoardCard)
        {
            Flash();
            return;
        }

        int toConsume = ReferenceEquals(cardPlay.Card, _consumingCard) ? _amountToConsume : 0;
        _consumingCard = null;
        _amountToConsume = 0;

        if (toConsume <= 0)
            return;

        Flash();
        if (toConsume >= Amount)
        {
            await PowerCmd.Remove(this);
        }
        else
        {
            await PowerCmd.ModifyAmount(choiceContext, this, -toConsume, null, null);
        }
    }
}

public sealed class AdvantagePower : PackmasterPower
{
    protected override string IconKey => "advantage";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}

public sealed class OneTimeAdvantagePower : PackmasterPower
{
    protected override string IconKey => "one_time_advantage";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}

public sealed class PerceptionCheckPower : PackmasterPower
{
    protected override string IconKey => "perception_check";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        if (!Owner.HasPower<DicePower>())
        {
            Flash();
            await DiceHelper.RollDiceAsync(choiceContext, player, 8, Amount);
        }
    }
}

public sealed class JailPower : PackmasterPower
{
    protected override string IconKey => "jail";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (card.Owner.Creature == Owner && Amount > 0 && card.Type == CardType.Attack)
        {
            return false;
        }
        return true;
    }

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && Amount > 0 && !props.HasFlag(ValueProp.Unblockable))
        {
            return 0m;
        }
        return 1m;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature == Owner && Amount > 0)
        {
            await PowerCmd.Decrement(this);
        }
    }
}

public sealed class SkipNextTurnPower : PackmasterPower
{
    protected override string IconKey => "skip_next_turn";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // Runs strictly AFTER SetupPlayerTurn completes (including all AfterPlayerTurnStart hooks
    // such as PneumaticsPower / Flow card selection), preventing multiplayer turn-end races
    // when another player clicks End Turn while this player still has a start-of-turn choice open.
    public override async Task AfterAutoPrePlayPhaseEnteredLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await PowerCmd.Decrement(this);
        PlayerCmd.EndTurn(player, canBackOut: false);
    }
}
