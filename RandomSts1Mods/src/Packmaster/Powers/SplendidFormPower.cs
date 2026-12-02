using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace Packmaster.Powers;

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
