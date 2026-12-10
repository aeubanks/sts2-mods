using Downfall.Core;
using Godot;
using Packmaster.Cards.Summons;
using Packmaster.Powers;

namespace Packmaster.Orbs;

public abstract class PackmasterOrb : DownfallOrb
{
    protected override string CharacterKey => "packmaster";
    public override string CustomIconPath => $"res://Packmaster/images/orbs/{IconKey}.png";
    public override bool ShowSecondaryLabel => true;

    protected new decimal ModifyOrbValue(decimal val) => IsMutable ? base.ModifyOrbValue(val) : val;
}

// ============================================================================
// Orb Pack: Oblivion Orb
// ============================================================================

public sealed class OblivionOrb : PackmasterOrb
{
    private decimal _accumulatedEvoke = 4m;

    public override Color DarkenedColor => new(0.35f, 0.2f, 0.5f);
    public override decimal PassiveVal => ModifyOrbValue(2m);
    public override decimal EvokeVal => _accumulatedEvoke;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<RuinPower>()];

    public override async Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (card.Owner == Owner)
        {
            await Passive(choiceContext, null);
        }
    }

    public override Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        _accumulatedEvoke += PassiveVal;
        return Task.CompletedTask;
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var strongest = CombatState.HittableEnemies
            .OrderByDescending(e => e.CurrentHp)
            .FirstOrDefault();

        if (strongest is null)
            return Array.Empty<Creature>();

        ActivateEvoke([strongest]);
        if (EvokeVal > 0m)
        {
            await PowerCmd.Apply<RuinPower>(playerChoiceContext, strongest, EvokeVal, Owner.Creature, null);
        }
        return [strongest];
    }
}

// ============================================================================
// Summons Pack Orbs (7)
// ============================================================================

public sealed class FireSpiritOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.6f, 0.25f, 0.1f);
    public override decimal PassiveVal => ModifyOrbValue(2m);
    public override decimal EvokeVal => 1m;
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<IgnitePower>(),
        HoverTipFactory.FromPower<FocusPower>()
    ];

    public override async Task BeforeTurnEndOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await TriggerPassive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        if (PassiveVal <= 0m)
            return;
        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            await PowerCmd.Apply<IgnitePower>(choiceContext, enemy, PassiveVal, Owner.Creature, null);
        }
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        ActivateEvoke([Owner.Creature]);
        await PowerCmd.Apply<FocusPower>(playerChoiceContext, Owner.Creature, EvokeVal, Owner.Creature, null);
        return [Owner.Creature];
    }
}

public sealed class LeprechaunOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.15f, 0.5f, 0.2f);
    public override decimal PassiveVal => ModifyOrbValue(3m);
    public override decimal EvokeVal => ModifyOrbValue(3m);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<JinxPower>()];

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await TriggerPassive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        int p = (int)PassiveVal;
        if (p <= 0)
            return;
        int sides = Math.Max(2, p * 2);
        await DiceHelper.RollDiceAsync(choiceContext, Owner, sides, 1);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var enemies = CombatState.HittableEnemies.ToList();
        ActivateEvoke(enemies.ToArray());
        if (EvokeVal > 0m)
        {
            foreach (var enemy in enemies)
            {
                await PowerCmd.Apply<JinxPower>(playerChoiceContext, enemy, EvokeVal, Owner.Creature, null);
            }
        }
        return enemies;
    }
}

public sealed class LouseOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.5f, 0.3f, 0.6f);
    public override decimal PassiveVal => 1m;
    public override decimal EvokeVal => 2m;

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await TriggerPassive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        await CardPileCmd.Draw(choiceContext, PassiveVal, Owner);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        ActivateEvoke([Owner.Creature]);
        await CardPileCmd.Draw(playerChoiceContext, EvokeVal, Owner);
        return [Owner.Creature];
    }
}

public sealed class PandaOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.35f, 0.35f, 0.35f);
    public override decimal PassiveVal => ModifyOrbValue(5m);
    public override decimal EvokeVal => ModifyOrbValue(10m);

    public override async Task BeforeTurnEndOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await TriggerPassive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count == 0 || PassiveVal <= 0m)
            return;
        var chosen = target is { IsAlive: true } ? target : Owner.RunState.Rng.CombatTargets.NextItem(enemies);
        if (chosen is not null)
        {
            await CreatureCmd.Damage(choiceContext, [chosen], PassiveVal, ValueProp.Unpowered, dealer: Owner.Creature, cardSource: null, cardPlay: null);
        }
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count == 0)
            return Array.Empty<Creature>();
        var chosen = Owner.RunState.Rng.CombatTargets.NextItem(enemies);
        if (chosen is null)
            return Array.Empty<Creature>();
        ActivateEvoke([chosen]);
        if (EvokeVal > 0m)
        {
            await CreatureCmd.Damage(playerChoiceContext, [chosen], EvokeVal, ValueProp.Unpowered, dealer: Owner.Creature, cardSource: null, cardPlay: null);
        }
        return [chosen];
    }
}

public sealed class PorcupineOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.5f, 0.35f, 0.2f);
    public override decimal PassiveVal => ModifyOrbValue(3m);
    public override decimal EvokeVal => ModifyOrbValue(1m);
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Quill>(),
        HoverTipFactory.FromPower<ThornsPower>()
    ];

    public override async Task AfterTurnStartOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await TriggerPassive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        var quill = CombatState.CreateCard<Quill>(Owner);
        quill.DynamicVars.Damage.BaseValue = PassiveVal;
        await CardPileCmd.AddGeneratedCardToCombat(quill, PileType.Hand, Owner);
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        ActivateEvoke([Owner.Creature]);
        if (EvokeVal > 0m)
        {
            await PowerCmd.Apply<ThornsPower>(playerChoiceContext, Owner.Creature, EvokeVal, Owner.Creature, null);
        }
        return [Owner.Creature];
    }
}

public sealed class SwarmOfBeesOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.65f, 0.55f, 0.1f);
    public override decimal PassiveVal => ModifyOrbValue(2m);
    public override decimal EvokeVal => ModifyOrbValue(6m);

    public override async Task BeforeTurnEndOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await TriggerPassive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        var enemies = CombatState.HittableEnemies.ToList();
        if (enemies.Count > 0 && PassiveVal > 0m)
        {
            await CreatureCmd.Damage(choiceContext, enemies, PassiveVal, ValueProp.Unpowered, dealer: Owner.Creature, cardSource: null, cardPlay: null);
        }
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var enemies = CombatState.HittableEnemies.ToList();
        ActivateEvoke(enemies.ToArray());
        if (enemies.Count > 0 && EvokeVal > 0m)
        {
            await CreatureCmd.Damage(playerChoiceContext, enemies, EvokeVal, ValueProp.Unpowered, dealer: Owner.Creature, cardSource: null, cardPlay: null);
        }
        return enemies;
    }
}

public sealed class WolfOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.45f, 0.45f, 0.5f);
    public override decimal PassiveVal
    {
        get
        {
            if (!IsMutable)
                return 1m;
            int orbCount = Owner?.PlayerCombatState?.OrbQueue.Orbs.Count ?? 0;
            return ModifyOrbValue(1m + orbCount);
        }
    }
    public override decimal EvokeVal => 1m;

    public override async Task BeforeTurnEndOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await TriggerPassive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        var lowest = CombatState.HittableEnemies
            .OrderBy(e => e.CurrentHp)
            .FirstOrDefault();
        if (lowest is not null && PassiveVal > 0m)
        {
            await CreatureCmd.Damage(choiceContext, [lowest], PassiveVal, ValueProp.Unpowered, dealer: Owner.Creature, cardSource: null, cardPlay: null);
        }
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        ActivateEvoke([Owner.Creature]);
        await OrbCmd.AddSlots(Owner, (int)EvokeVal);
        return [Owner.Creature];
    }
}

// ============================================================================
// Dragonwrath Pack: Light Orb
// ============================================================================

public sealed class LightOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.85f, 0.72f, 0.25f);
    public override decimal PassiveVal => ModifyOrbValue(1m);
    public override decimal EvokeVal => ModifyOrbValue(3m);
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<ConfessionPower>()];

    public override async Task BeforeTurnEndOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await TriggerPassive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        ActivatePassive();
        if (PassiveVal > 0m)
        {
            await PowerCmd.Apply<ConfessionPower>(choiceContext, Owner.Creature, PassiveVal, Owner.Creature, null);
        }
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        ActivateEvoke([Owner.Creature]);
        if (EvokeVal > 0m)
        {
            await PowerCmd.Apply<ConfessionPower>(playerChoiceContext, Owner.Creature, EvokeVal, Owner.Creature, null);
        }
        return [Owner.Creature];
    }
}

// ============================================================================
// Content Creator Pack: Wanderbot Orb
// ============================================================================
public sealed class WanderbotOrb : PackmasterOrb
{
    public override Color DarkenedColor => new(0.25f, 0.55f, 0.75f);
    public override decimal PassiveVal => ModifyOrbValue(4m);
    public override decimal EvokeVal => ModifyOrbValue(4m);

    public override async Task BeforeTurnEndOrbTrigger(PlayerChoiceContext choiceContext)
    {
        await Passive(choiceContext, null);
    }

    public override async Task Passive(PlayerChoiceContext choiceContext, Creature? target)
    {
        var front = target is { IsAlive: true } ? target : CombatState.HittableEnemies.FirstOrDefault();
        if (front is null)
            return;

        ActivatePassive();
        if (PassiveVal > 0m)
        {
            await CreatureCmd.Damage(
                choiceContext,
                [front],
                PassiveVal,
                ValueProp.Unpowered,
                dealer: Owner.Creature,
                cardSource: null,
                cardPlay: null);
        }
    }

    public override async Task<IEnumerable<Creature>> Evoke(PlayerChoiceContext playerChoiceContext)
    {
        var front = CombatState.HittableEnemies.FirstOrDefault();
        if (front is not null)
        {
            ActivateEvoke([front]);
            if (EvokeVal > 0m)
            {
                await CreatureCmd.Damage(
                    playerChoiceContext,
                    [front],
                    EvokeVal,
                    ValueProp.Unpowered,
                    dealer: Owner.Creature,
                    cardSource: null,
                    cardPlay: null);
            }
        }
        else
        {
            ActivateEvoke([]);
        }

        await CardPileCmd.Draw(playerChoiceContext, 1m, Owner);
        return front is not null ? [front] : Array.Empty<Creature>();
    }
}
