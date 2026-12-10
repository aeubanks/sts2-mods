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
using Packmaster.Character;
using Packmaster.Core;
using Packmaster.Orbs;

namespace Packmaster.Powers;

// ============================================================================
// Transmutation Helper & Interface
// ============================================================================

public interface ITransmutableCard
{
    void PopulateMutableEffects(CardModState targetState);
    Task OnTransmutedAsync(PlayerChoiceContext choiceContext, Player player, CardModel newCard);
}

public static class TransmuteHelper
{
    public static bool IsMutable(CardModel card)
    {
        if (card is ITransmutableCard)
            return true;
        if (PackmasterCardModifiers.TryGet(card, out var st) && st is not null)
        {
            return st.MutableDamage > 0
                || st.MutableBlock > 0
                || st.MutableDrawOnTransmute > 0
                || st.MutableFreeToPlay
                || st.MutableTransmuteSelf;
        }
        return false;
    }

    public static void CopyMutableEffectsTo(CardModel source, CardModel destination)
    {
        var dst = PackmasterCardModifiers.GetOrCreate(destination);
        if (source is ITransmutableCard tm)
        {
            tm.PopulateMutableEffects(dst);
        }

        if (PackmasterCardModifiers.TryGet(source, out var src) && src is not null)
        {
            dst.MutableDamage += src.MutableDamage;
            dst.MutableBlock += src.MutableBlock;
            dst.MutableDrawOnTransmute += src.MutableDrawOnTransmute;
            dst.MutableFreeToPlay |= src.MutableFreeToPlay;
            dst.MutableTransmuteSelf |= src.MutableTransmuteSelf;
            dst.PurityBonus += src.PurityBonus;
        }

        if (dst.MutableFreeToPlay)
        {
            destination.EnergyCost.SetThisCombat(0);
        }
    }

    public static async Task<CardModel?> TransmuteCardAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        CardModel oldCard,
        PileType destinationPile,
        bool removeOld = true)
    {
        if (player.Creature.CombatState is not { } combatState)
            return null;

        var targetRarity = oldCard.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
            ? oldCard.Rarity
            : CardRarity.Common;

        var candidates = ModelDb.CardPool<PackmasterCardPool>().AllCards
            .Where(c => c.CanBeGeneratedInCombat && c.Rarity == targetRarity && c.Id != oldCard.Id)
            .ToList();

        if (candidates.Count == 0)
            candidates = ModelDb.CardPool<PackmasterCardPool>().AllCards
                .Where(c => c.CanBeGeneratedInCombat
                    && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                    && c.Id != oldCard.Id)
                .ToList();
        if (candidates.Count == 0)
            return null;

        var template = candidates[player.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count)];
        var newCard = combatState.CreateCard(template, player);

        // Purity (+1 dmg & +1 block per transmute, stacking) + Mutable abilities carry over!
        CopyMutableEffectsTo(oldCard, newCard);
        var st = PackmasterCardModifiers.GetOrCreate(newCard);
        st.PurityBonus += 1;

        if (newCard.DynamicVars.ContainsKey("Damage") && newCard.DynamicVars.Damage.BaseValue > 0m)
        {
            newCard.DynamicVars.Damage.BaseValue += st.PurityBonus;
        }
        if (newCard.DynamicVars.ContainsKey("Block") && newCard.DynamicVars.Block.BaseValue > 0m)
        {
            newCard.DynamicVars.Block.BaseValue += st.PurityBonus;
        }

        if (oldCard is ITransmutableCard tm)
        {
            await tm.OnTransmutedAsync(choiceContext, player, newCard);
        }
        else if (PackmasterCardModifiers.TryGet(oldCard, out var oldSt) && oldSt is { MutableDrawOnTransmute: > 0 })
        {
            await CardPileCmd.Draw(choiceContext, oldSt.MutableDrawOnTransmute, player);
        }

        if (removeOld)
        {
            await CardPileCmd.RemoveFromCombat(oldCard);
        }

        await CardPileCmd.AddGeneratedCardToCombat(newCard, destinationPile, player);

        if (player.Creature.GetPower<CrystalResonancePower>() is { Amount: > 0 } res)
        {
            await res.OnTransmuteAsync(choiceContext);
        }

        return newCard;
    }
}

// ============================================================================
// Psychic Pack Powers (2)
// ============================================================================

public sealed class DeepDreamPower : PackmasterPower
{
    protected override string IconKey => "deep_dream";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player || cardPlay.Card.Owner != player || player.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        var candidates = pcs.Hand.Cards.Where(c => !PackmasterCardModifiers.IsOccult(c)).ToList();
        if (candidates.Count == 0)
            return Task.CompletedTask;

        Flash();
        var rng = player.RunState.Rng.CombatCardSelection;
        int count = Math.Min(Amount, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.NextInt(candidates.Count);
            PackmasterCardModifiers.MarkOccult(candidates[idx]);
            candidates.RemoveAt(idx);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }
}

public sealed class GravityPower : PackmasterPower
{
    protected override string IconKey => "gravity";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (Owner.Player is not { } player || card.Owner != player)
            return;

        bool unplayable = PackmasterCardModifiers.IsLocked(card)
            || card.Keywords.Contains(CardKeyword.Unplayable)
            || PackmasterCardModifiers.IsUnplayableThisTurn(card);

        if (unplayable)
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, Amount, player);
        }
    }
}

// ============================================================================
// Ring of Pain Pack Powers (2)
// ============================================================================

public sealed class ConnectionPower : PackmasterPower
{
    protected override string IconKey => "connection";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player || cardPlay.Card.Owner != player || player.PlayerCombatState is not { } pcs)
            return Task.CompletedTask;

        var playedId = cardPlay.Card.Id;
        bool anyUpgraded = false;

        if (cardPlay.Card.IsUpgradable)
        {
            CardCmd.Upgrade(cardPlay.Card);
            anyUpgraded = true;
        }

        var allCopies = pcs.Hand.Cards
            .Concat(pcs.DrawPile.Cards)
            .Concat(pcs.DiscardPile.Cards)
            .Concat(pcs.ExhaustPile.Cards)
            .Where(c => c.Id == playedId && c != cardPlay.Card && c.IsUpgradable)
            .ToList();

        foreach (var copy in allCopies)
        {
            CardCmd.Upgrade(copy);
            anyUpgraded = true;
        }

        if (anyUpgraded)
        {
            Flash();
        }
        return Task.CompletedTask;
    }
}

public sealed class RendPower : PackmasterPower
{
    protected override string IconKey => "rend";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (target == Owner && props.IsPoweredAttack())
            return Amount;
        return 0m;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy || Amount <= 0 || !participants.Contains(Owner))
            return;

        int decay = (int)Math.Ceiling(Amount / 2.0);
        if (decay > 0)
        {
            await PowerCmd.ModifyAmount(choiceContext, this, -decay, Owner, null);
        }
    }
}

// ============================================================================
// Transmutation Pack Power (1)
// ============================================================================

public sealed class CrystalResonancePower : PackmasterPower
{
    protected override string IconKey => "crystal_resonance";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal async Task OnTransmuteAsync(PlayerChoiceContext choiceContext)
    {
        if (!Owner.IsAlive)
            return;
        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

// ============================================================================
// Weapons Pack Powers (4)
// ============================================================================

public sealed class ArmorUpPower : PackmasterPower
{
    protected override string IconKey => "armor_up";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer != Owner || cardSource is null || cardSource.Type != CardType.Attack || cardSource.TargetType != TargetType.AnyEnemy)
            return;

        if (!cardSource.DynamicVars.ContainsKey("Damage"))
            return;

        decimal baseDmg = cardSource.DynamicVars.Damage.BaseValue;
        if (result.TotalDamage >= baseDmg + 3m)
        {
            Flash();
            await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
        }
    }
}

public sealed class ReapersMarkPower : PackmasterPower
{
    protected override string IconKey => "reapers_mark";
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power != this || amount <= 0m || !Owner.IsAlive)
            return;

        while (Amount >= 3 && Owner.IsAlive)
        {
            Flash();
            await PowerCmd.ModifyAmount(choiceContext, this, -3m, Owner, null);
            int missingHp = Math.Max(0, Owner.MaxHp - Owner.CurrentHp);
            int loss = missingHp * 4 / 10;
            if (loss > 0)
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    [Owner],
                    loss,
                    ValueProp.Unblockable | ValueProp.Unpowered,
                    dealer: applier,
                    cardSource: null,
                    cardPlay: null);
            }
        }
    }
}

public sealed class SalvagerPower : PackmasterPower
{
    protected override string IconKey => "salvager";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal void TriggerFlash() => Flash();
}

public sealed class WeaponPower : PackmasterPower
{
    protected override string IconKey => "weapon";
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    private WeaponOrb? GetActiveWeapon() =>
        Owner.Player?.PlayerCombatState?.OrbQueue.Orbs.OfType<WeaponOrb>().FirstOrDefault();

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer == Owner && props.IsPoweredAttack() && GetActiveWeapon() is { } weapon)
        {
            return weapon.Attack;
        }
        return 0m;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer == Owner && props.IsPoweredAttack() && GetActiveWeapon() is { } weapon)
        {
            await weapon.OnWeaponAttackHitAsync(choiceContext, target, result);
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player || cardPlay.Card.Owner != player || player.PlayerCombatState is not { } pcs)
            return;

        if (cardPlay.Card.Type == CardType.Attack && GetActiveWeapon() is { } active)
        {
            if (!active.JustAddedUsingAttackCard)
            {
                await active.ConsumeDurabilityAndUseAsync(choiceContext);
            }
        }

        foreach (var w in pcs.OrbQueue.Orbs.OfType<WeaponOrb>())
        {
            w.JustAddedUsingAttackCard = false;
        }

        // Destroy any weapons at <= 0 durability (Evoke + remove + remove 1 orb slot).
        var broken = pcs.OrbQueue.Orbs.OfType<WeaponOrb>().Where(w => w.Durability <= 0).ToList();
        foreach (var w in broken)
        {
            await w.Evoke(choiceContext);
            pcs.OrbQueue.Remove(w);
            OrbCmd.RemoveSlots(player, 1);
        }

        if (!pcs.OrbQueue.Orbs.OfType<WeaponOrb>().Any())
        {
            await PowerCmd.Remove(this);
        }
    }
}
