using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Cards.BardInspire;

namespace Packmaster.Powers;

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
