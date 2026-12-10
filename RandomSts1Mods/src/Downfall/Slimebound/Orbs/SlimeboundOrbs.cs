using Downfall.Core;
using Downfall.Slimebound.Powers;
using Godot;

namespace Downfall.Slimebound.Orbs;

/// <summary>
/// Bruiser Slime: deals 3 (+Potency) damage twice to a random enemy at the start of your turn.
/// </summary>
public sealed class AttackSlime : SlimeOrb
{
    public override int BaseDamage => 3;
    public override Color DarkenedColor => new("#7A3E3E");

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        decimal dmg = PassiveVal;
        for (int i = 0; i < 2; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;

            var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
            if (hitTarget is null)
                break;

            ActivatePassive();
            await DealUnpoweredDamageAsync(choiceContext, hitTarget, dmg);
        }
    }
}

/// <summary>
/// Bronze Slime: deals 10 (+Potency) damage to ALL enemies and skips its next attack.
/// </summary>
public sealed class BronzeSlime : SlimeOrb
{
    public bool IsStunned { get; private set; }

    public override int BaseDamage => 10;
    public override Color DarkenedColor => new("#8C6D3F");
    public override Color SpriteTint => IsStunned ? new Color(0.55f, 0.55f, 0.55f, 0.85f) : Colors.White;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        IsStunned = false;
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (IsStunned)
        {
            IsStunned = false;
            RefreshVisuals();
            RequestAnimation("unsquish");
            return;
        }

        IsStunned = true;
        ActivatePassive();
        RefreshVisuals();
        await DealUnpoweredAoeDamageAsync(choiceContext, PassiveVal);
    }
}

/// <summary>
/// Insulting Slime: deals 4 (+Potency) damage and applies 1 (+ceil(Potency/2)) Vulnerable.
/// </summary>
public sealed class ChampSlime : SlimeOrb
{
    public override int BaseDamage => 4;
    public override int BaseSecondary => 1;
    public override Color DarkenedColor => new("#9A4A4A");

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is null)
            return;

        decimal vuln = EvokeVal;
        await DealUnpoweredDamageAsync(choiceContext, hitTarget, PassiveVal);
        if (vuln > 0m && hitTarget.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, hitTarget, vuln, Owner.Creature, null);
        }
    }
}

/// <summary>
/// Cultist Slime: deals 6 (+Potency + UniqueBonus) damage, then permanently increases its damage by 1.
/// </summary>
public sealed class CultistSlime : SlimeOrb
{
    public override int BaseDamage => 6;
    public override Color DarkenedColor => new("#36598F");

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is null)
            return;

        decimal dmg = PassiveVal;
        await DealUnpoweredDamageAsync(choiceContext, hitTarget, dmg);
        UniqueDamageBonus += 1;
        RefreshVisuals();
    }
}

/// <summary>
/// Ancient Slime: deals 3 (+Potency) damage and draws 1 card (Draw does not scale with Potency).
/// </summary>
public sealed class DrawingSlime : SlimeOrb
{
    public override int BaseDamage => 3;
    public override int BaseSecondary => 1;
    public override bool SecondaryScalesWithPotency => false;
    public override Color DarkenedColor => new("#5C7A7A");

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is not null)
        {
            await DealUnpoweredDamageAsync(choiceContext, hitTarget, PassiveVal);
        }

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }
}

/// <summary>
/// Ghostflame Slime: deals 4 (+Potency) damage and applies 6 (+ceil(Potency/2)) Soulburn.
/// </summary>
public sealed class HexSlime : SlimeOrb
{
    public override int BaseDamage => 4;
    public override int BaseSecondary => 6;
    public override Color DarkenedColor => new("#4A6E9E");

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<SoulburnPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is null)
            return;

        decimal soulburn = EvokeVal;
        await DealUnpoweredDamageAsync(choiceContext, hitTarget, PassiveVal);
        if (soulburn > 0m && hitTarget.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<SoulburnPower>(choiceContext, hitTarget, soulburn, Owner.Creature, null);
        }
    }
}

/// <summary>
/// Guerilla Slime: deals 3 (+Potency) damage to ALL enemies at the start of your turn.
/// </summary>
public sealed class PoisonSlime : SlimeOrb
{
    public override int BaseDamage => 3;
    public override Color DarkenedColor => new("#4D7530");

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        await DealUnpoweredAoeDamageAsync(choiceContext, PassiveVal);
    }
}

/// <summary>
/// Spiky Slime: deals 4 (+Potency) damage and grants 4 (+ceil(Potency/2)) temporary Thorns.
/// </summary>
public sealed class ProtectorSlime : SlimeOrb
{
    public override int BaseDamage => 4;
    public override int BaseSecondary => 4;
    public override Color DarkenedColor => new("#8C825C");

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThornsPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        decimal thorns = EvokeVal;
        if (thorns > 0m)
        {
            await PowerCmd.Apply<SlimeTempThornsPower>(choiceContext, Owner.Creature, thorns, Owner.Creature, null);
        }

        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is not null)
        {
            await DealUnpoweredDamageAsync(choiceContext, hitTarget, PassiveVal);
        }
    }
}

/// <summary>
/// Leeching Slime: deals 1 (+Potency) damage and grants 3 (+ceil(Potency/2)) Block at the start of your turn.
/// </summary>
public sealed class ShieldSlime : SlimeOrb
{
    public override int BaseDamage => 1;
    public override int BaseSecondary => 3;
    public override Color DarkenedColor => new("#1E5D8A");

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        decimal block = EvokeVal;
        if (block > 0m)
        {
            await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Unpowered, null);
        }

        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is not null)
        {
            await DealUnpoweredDamageAsync(choiceContext, hitTarget, PassiveVal);
        }
    }
}

/// <summary>
/// Mire Slime: deals 2 (+Potency) damage and applies 2 (+ceil(Potency/2) + Acid Tongue) Goop at the start of your turn.
/// </summary>
public sealed class SlimingSlime : SlimeOrb
{
    public override int BaseDamage => 2;
    public override int BaseSecondary => 2;
    public override Color DarkenedColor => new("#693D75");

    protected override int ExtraSecondaryBonus =>
        IsMutable && Owner is not null
            ? SlimeMechanics.GetAcidTongueBonus(Owner)
            : 0;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SlimeCard.GoopHoverTip,
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is null)
            return;

        int baseGoop = BaseSecondary + (int)Math.Ceiling(PotencyAmount / 2.0);
        await DealUnpoweredDamageAsync(choiceContext, hitTarget, PassiveVal);
        if (hitTarget.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await SlimeMechanics.ApplyGoopAsync(choiceContext, hitTarget, Owner, baseGoop, null);
        }
    }
}

/// <summary>
/// Time Slime: deals 4 (+Potency) damage and applies 1 (+ceil(Potency/2)) Weak.
/// </summary>
public sealed class SlowingSlime : SlimeOrb
{
    public override int BaseDamage => 4;
    public override int BaseSecondary => 1;
    public override Color DarkenedColor => new("#4D8C75");

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is null)
            return;

        decimal weak = EvokeVal;
        await DealUnpoweredDamageAsync(choiceContext, hitTarget, PassiveVal);
        if (weak > 0m && hitTarget.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, hitTarget, weak, Owner.Creature, null);
        }
    }
}

/// <summary>
/// Torch Head Slime: deals 6 (+Potency + Strength) damage to a random enemy.
/// </summary>
public sealed class TorchHeadSlime : SlimeOrb
{
    public override int BaseDamage => 6;
    public override Color DarkenedColor => new("#3A8A68");

    protected override int ExtraDamageBonus =>
        IsMutable && Owner?.Creature is not null
            ? Owner.Creature.GetPowerAmount<StrengthPower>()
            : 0;

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (IsMutable && power is StrengthPower && power.Owner == Owner?.Creature)
        {
            RefreshVisuals();
        }
        return Task.CompletedTask;
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        ActivatePassive();
        var hitTarget = target is { IsAlive: true } ? target : PickRandomAliveEnemy();
        if (hitTarget is not null)
        {
            await DealUnpoweredDamageAsync(choiceContext, hitTarget, PassiveVal);
        }
    }
}
