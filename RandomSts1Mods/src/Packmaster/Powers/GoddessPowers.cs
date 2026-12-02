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
using Packmaster.Cards.GoddessOfExplosions;

namespace Packmaster.Powers;

public sealed class FalloutPower : PackmasterPower
{
    protected override string IconKey => "fallout";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Type != CardType.Power || !Owner.IsAlive || Amount <= 0)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            Amount,
            ValueProp.Unpowered,
            dealer: cardPlay.Card.Owner.Creature,
            cardSource: null,
            cardPlay: null);
    }
}

public sealed class WaveMotionCannonPower : PackmasterPower
{
    protected override string IconKey => "wave_motion_cannon";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        int dmg = Amount;
        Flash();
        await PowerCmd.Remove(this);
        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count > 0)
        {
            await CreatureCmd.Damage(
                choiceContext,
                enemies,
                dmg,
                ValueProp.Unpowered,
                dealer: Owner,
                cardSource: null,
                cardPlay: null);
        }
    }
}

public sealed class RedshiftPower : PackmasterPower
{
    protected override string IconKey => "redshift";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        await CardPileCmd.Draw(choiceContext, 1m, player);
        await PowerCmd.Decrement(this);
    }
}

public sealed class CountdownPower : PackmasterPower
{
    private bool _upgradedReward;
    private bool _triggered;

    protected override string IconKey => "countdown";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    public void SetUpgradedReward(bool upgraded)
    {
        _upgradedReward = upgraded;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggered = false;
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner.Creature != Owner || _triggered || Amount <= 0)
            return;

        if (Amount > 1)
        {
            await PowerCmd.Decrement(this);
            return;
        }

        _triggered = true;
        Flash();
        await PowerCmd.Remove(this);
        await PlayerCmd.GainEnergy(2m, card.Owner);
        var piledriver = CombatState.CreateCard<AtomicPiledriver>(card.Owner);
        if (_upgradedReward)
        {
            CardCmd.Upgrade(piledriver);
        }
        await CardPileCmd.AddGeneratedCardToCombat(piledriver, PileType.Hand, card.Owner);
    }
}

public sealed class MeltdownPower : PackmasterPower
{
    protected override string IconKey => "meltdown";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner.Creature != Owner || card.Type != CardType.Power || Amount <= 0)
            return;

        Flash();
        await PlayerCmd.GainEnergy(Amount, card.Owner);
    }
}

public sealed class ExplosiveFormPower : PackmasterPower
{
    protected override string IconKey => "explosive_form";

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
            return;

        Flash();
        for (int i = 0; i < Amount; i++)
        {
            var bomb = await PowerCmd.Apply<TheBombPower>(choiceContext, Owner, 3m, Owner, null);
            bomb?.SetDamage(40m);
        }
    }
}

public sealed class EveOfDestructionPower : PackmasterPower
{
    protected override string IconKey => "eve_of_destruction";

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
        if (dealer == Owner && !props.IsPoweredAttack() && Amount > 0)
        {
            return 1m + Amount;
        }
        return 1m;
    }
}
