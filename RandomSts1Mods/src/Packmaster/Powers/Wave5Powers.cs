using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace Packmaster.Powers;

// ============================================================================
// Wave 5A Powers (Ironclad, Silent, Watcher)
// ============================================================================

public sealed class PmDoubleTapPower : PackmasterPower
{
    protected override string IconKey => "pm_double_tap_power";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private CardModel? _pendingDecrement;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner?.Creature != Owner || card.Type != CardType.Attack || Amount <= 0 || _pendingDecrement is not null)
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
        if (side == CombatSide.Player)
        {
            _pendingDecrement = null;
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class PmChokePower : PackmasterPower
{
    protected override string IconKey => "pm_choke_power";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Amount <= 0 || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            [Owner],
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: cardPlay.Card.Owner?.Creature,
            cardSource: null,
            cardPlay: null);
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player)
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class PmMarkPower : PackmasterPower
{
    protected override string IconKey => "pm_mark_power";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
}

public sealed class PmFastingPower : PackmasterPower
{
    protected override string IconKey => "pm_fasting_power";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0)
            return;

        Flash();
        await PlayerCmd.LoseEnergy(Amount, player);
    }
}
