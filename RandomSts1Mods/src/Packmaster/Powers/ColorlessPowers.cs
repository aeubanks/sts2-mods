using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Cards.Colorless;
using Packmaster.Core;

namespace Packmaster.Powers;

public sealed class BunkerPower : PackmasterPower
{
    protected override string IconKey => "bunker";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side == CombatSide.Player && Owner.Player is { } player)
        {
            PackmasterCardModifiers.RecordUnusedBlockLastTurn(player, Owner.Block);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        int count = Amount;
        Flash();
        await PowerCmd.Remove(this);
        for (int i = 0; i < count; i++)
        {
            var ball = CombatState.CreateCard<GolfBall>(player);
            await CardPileCmd.AddGeneratedCardToCombat(ball, PileType.Hand, player);
        }
    }
}

public sealed class ColorlessMasteryPower : PackmasterPower
{
    protected override string IconKey => "colorless_mastery";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner || Amount <= 0)
            return;

        if (PackmasterCardModifiers.IsColorlessCard(cardPlay.Card))
        {
            Flash();
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
        }
    }
}

public sealed class GhostPower : PackmasterPower
{
    protected override string IconKey => "ghost";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || !Owner.IsAlive || Amount <= 0)
            return;

        Flash();
        var dealer = CombatState.Players.FirstOrDefault()?.Creature ?? Owner;
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: dealer,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class LunchBoxPower : PackmasterPower
{
    protected override string IconKey => "lunch_box";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner.Creature == Owner && Amount > 0 && PackmasterCardModifiers.IsColorlessCard(card))
        {
            return playCount + 1;
        }
        return playCount;
    }

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (card.Owner.Creature == Owner && Amount > 0 && PackmasterCardModifiers.IsColorlessCard(card))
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

public sealed class MonasteryPower : PackmasterPower
{
    protected override string IconKey => "monastery";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        CardModel created = Amount switch
        {
            >= 3 => CombatState.CreateCard<PmMadness>(player),
            2 => CombatState.CreateCard<Purity>(player),
            _ => CombatState.CreateCard<Apotheosis>(player),
        };
        await CardPileCmd.AddGeneratedCardToCombat(created, PileType.Hand, player);
        await PowerCmd.Decrement(this);
    }
}

public sealed class PrismShardPower : PackmasterPower
{
    private bool _upgradedPrism;

    protected override string IconKey => "prism_shard";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public void MarkUpgraded()
    {
        _upgradedPrism = true;
    }

    public async Task CheckAssembleAsync(PlayerChoiceContext choiceContext, Player player)
    {
        while (Amount >= 3)
        {
            Flash();
            var prism = CombatState.CreateCard<ThePrism>(player);
            if (_upgradedPrism)
            {
                CardCmd.Upgrade(prism);
            }
            await CardPileCmd.AddGeneratedCardToCombat(prism, PileType.Hand, player);

            if (Amount <= 3)
            {
                await PowerCmd.Remove(this);
                return;
            }
            await PowerCmd.ModifyAmount(choiceContext, this, -3m, Owner, null);
        }
    }
}

public sealed class RealityMasterPower : PackmasterPower
{
    protected override string IconKey => "reality_master";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (card.Owner.Creature == Owner && card.CurrentUpgradeLevel < card.MaxUpgradeLevel)
        {
            Flash();
            CardCmd.Upgrade(card);
        }
        return Task.CompletedTask;
    }
}
