using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Character;
using Packmaster.Powers;

namespace Packmaster.Orbs;

public abstract class WeaponOrb : PackmasterOrb
{
    public int Attack { get; protected set; }
    public int Durability { get; protected set; }
    public bool JustAddedUsingAttackCard { get; internal set; }

    public override decimal PassiveVal => Attack;
    public override decimal EvokeVal => Durability;
    public override bool ShowSecondaryLabel => true;

    public void InitializeStats(int attack, int durability, bool justAddedUsingAttackCard)
    {
        Attack = attack;
        Durability = durability;
        JustAddedUsingAttackCard = justAddedUsingAttackCard;
    }

    public void UpgradeWeapon(int attackBonus, int durabilityBonus)
    {
        Attack += attackBonus;
        Durability += durabilityBonus;
    }

    public async Task ConsumeDurabilityAndUseAsync(PlayerChoiceContext choiceContext)
    {
        Durability--;
        await OnWeaponUsedAsync(choiceContext);
    }

    public virtual Task OnWeaponUsedAsync(PlayerChoiceContext choiceContext) => Task.CompletedTask;

    public virtual Task OnWeaponAttackHitAsync(PlayerChoiceContext choiceContext, Creature target, DamageResult result) => Task.CompletedTask;

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        if (Owner.Creature.GetPower<SalvagerPower>() is { Amount: > 0 } salvager)
        {
            salvager.TriggerFlash();
            await PlayerCmd.GainEnergy(salvager.Amount, Owner);
        }
        return [Owner.Creature];
    }
}

public static class WeaponHelper
{
    public static async Task EquipAsync<T>(
        PlayerChoiceContext choiceContext,
        Player player,
        int attack,
        int durability,
        bool justAddedUsingAttackCard,
        Action<T>? configure = null) where T : WeaponOrb
    {
        var orb = (T)ModelDb.Orb<T>().ToMutable();
        orb.InitializeStats(attack, durability, justAddedUsingAttackCard);
        configure?.Invoke(orb);

        await OrbCmd.AddSlots(player, 1);
        await OrbCmd.Channel(choiceContext, orb, player);

        if (player.Creature.GetPower<WeaponPower>() is null)
        {
            await PowerCmd.Apply<WeaponPower>(choiceContext, player.Creature, 1m, player.Creature, null);
        }
    }
}

// 1. CutlassOrb (4/2 from RearmingStrike)
public sealed class CutlassOrb : WeaponOrb
{
    public override Color DarkenedColor => new(0.55f, 0.55f, 0.65f);
}

// 2. CatONineTailsOrb (4/3 -> +2 Attack after each use)
public sealed class CatONineTailsOrb : WeaponOrb
{
    public override Color DarkenedColor => new(0.6f, 0.35f, 0.2f);

    public override Task OnWeaponUsedAsync(PlayerChoiceContext choiceContext)
    {
        UpgradeWeapon(2, 0);
        return Task.CompletedTask;
    }
}

// 3. PowderKegOrb (0/1 -> deals 15/20 AoE damage on destroy/Evoke!)
public sealed class PowderKegOrb : WeaponOrb
{
    public int DestroyDamage { get; set; } = 15;

    public override Color DarkenedColor => new(0.65f, 0.25f, 0.15f);

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        await base.Evoke(playerChoiceContext);
        var enemies = CombatState.HittableEnemies.ToList();
        ActivateEvoke(enemies.ToArray());
        if (enemies.Count > 0 && DestroyDamage > 0)
        {
            await CreatureCmd.Damage(playerChoiceContext, enemies, DestroyDamage, ValueProp.Unpowered, dealer: Owner.Creature, cardSource: null, cardPlay: null);
        }
        return enemies;
    }
}

// 4. ReapersScytheOrb (8/3 -> applies 1 Reaper's Mark per hit!)
public sealed class ReapersScytheOrb : WeaponOrb
{
    public override Color DarkenedColor => new(0.5f, 0.1f, 0.15f);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<ReapersMarkPower>()];

    public override async Task OnWeaponAttackHitAsync(PlayerChoiceContext choiceContext, Creature target, DamageResult result)
    {
        if (target.IsAlive && target != Owner.Creature)
        {
            await PowerCmd.Apply<ReapersMarkPower>(choiceContext, target, 1m, Owner.Creature, null);
        }
    }
}

// 5. SwordOfFireOrb (3/3 -> deals 4 AoE dmg on use)
public sealed class SwordOfFireOrb : WeaponOrb
{
    public override Color DarkenedColor => new(0.8f, 0.25f, 0.1f);

    public override async Task OnWeaponUsedAsync(PlayerChoiceContext choiceContext)
    {
        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count > 0)
        {
            await CreatureCmd.Damage(choiceContext, enemies, 4m, ValueProp.Unpowered, dealer: Owner.Creature, cardSource: null, cardPlay: null);
        }
    }
}

// 6. SwordOfWisdomOrb (3/3 -> draw 1 card on use)
public sealed class SwordOfWisdomOrb : WeaponOrb
{
    public override Color DarkenedColor => new(0.75f, 0.7f, 0.2f);

    public override async Task OnWeaponUsedAsync(PlayerChoiceContext choiceContext)
    {
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }
}

// 7. SwordOfChaosOrb (3/3 -> add random card to hand on use)
public sealed class SwordOfChaosOrb : WeaponOrb
{
    public override Color DarkenedColor => new(0.6f, 0.15f, 0.65f);

    public override async Task OnWeaponUsedAsync(PlayerChoiceContext choiceContext)
    {
        var pool = ModelDb.CardPool<PackmasterCardPool>().AllCards
            .Where(c => c.CanBeGeneratedInCombat
                && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .ToList();
        if (pool.Count > 0)
        {
            var template = pool[Owner.RunState.Rng.CombatCardGeneration.NextInt(pool.Count)];
            var card = CombatState.CreateCard(template, Owner);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
        }
    }
}
