using Downfall.Core;
using Downfall.Gremlins.Cards;
using Downfall.Gremlins.Powers;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Gremlins.Relics;

public sealed class FragmentationGrenade : GremlinRelic, IRandomDamageBonusProvider
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public decimal BonusRandomEnemyDamage => DynamicVars.Damage.BaseValue;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Unpowered)
    ];

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner.Creature
            || !props.IsPoweredAttack()
            || cardSource?.TargetType != TargetType.RandomEnemy)
        {
            return 0m;
        }

        return DynamicVars.Damage.BaseValue;
    }
}

public sealed class GremlinBomb : GremlinRelic
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(30m, ValueProp.Unpowered)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisCombat = false;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (_triggeredThisCombat
            || target != Owner.Creature
            || result.UnblockedDamage <= 0
            || target.CurrentHp * 2 > target.MaxHp
            || target.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        await TriggerExplosionAsync(choiceContext, combatState);
    }

    public override async Task BeforeDeath(Creature creature)
    {
        if (_triggeredThisCombat
            || creature != Owner.Creature
            || creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        await TriggerExplosionAsync(new ThrowingPlayerChoiceContext(), combatState);
    }

    private async Task TriggerExplosionAsync(PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        _triggeredThisCombat = true;
        Status = RelicStatus.Disabled;
        Flash();

        var enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count > 0)
        {
            await CreatureCmd.Damage(
                choiceContext,
                enemies,
                DynamicVars.Damage.BaseValue,
                ValueProp.Unpowered,
                dealer: Owner.Creature.IsAlive ? Owner.Creature : null,
                cardSource: null,
                cardPlay: null);
        }
    }
}

public sealed class GremlinGravestone : GremlinRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(5m)
    ];

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not RestSiteRoom || !Owner.Creature.IsAlive)
            return;

        Flash();
        if (Owner.Character is TheGremlins && GremlinMob.CanResurrect(Owner))
        {
            GremlinMob.ResurrectRandom(Owner, Owner.Creature.MaxHp, preferCombatRng: false);
            return;
        }

        await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
        if (Owner.Character is TheGremlins)
        {
            GremlinMob.SyncFrontHpFromCreature(Owner);
            GremlinMob.HealStandbyGremlins(Owner, DynamicVars.Heal.IntValue);
        }
    }
}

public sealed class GremlinKnob : GremlinKnobBase
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<GremlinKnobUpgrade>();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => BaseKnobHoverTips;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisCombat = false;
    }

    public override async Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        Status = RelicStatus.Normal;
        await base.BeforeCombatStart();
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        Status = RelicStatus.Normal;
        return base.AfterCombatEnd(room);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _triggeredThisCombat
            || Owner.Creature.CombatState is not { RoundNumber: 1 } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Status = RelicStatus.Disabled;
        Flash();

        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        await GremlinMob.SwapNextAsync(Owner, combatState, choiceContext);
    }
}

public abstract class GremlinKnobBase : GremlinRelic
{
    private string _mobStateEncoded = string.Empty;

    [SavedProperty]
    public string MobStateEncoded
    {
        get => _mobStateEncoded;
        set
        {
            AssertMutable();
            _mobStateEncoded = value ?? string.Empty;
        }
    }

    protected IEnumerable<IHoverTip> BaseKnobHoverTips
    {
        get
        {
            yield return HoverTipFactory.ForEnergy(this);
            yield return GremlinCard.SwapHoverTip;
            if (IsMutable && Owner is not null && Owner.Character is TheGremlins)
            {
                yield return GremlinMob.BuildMobStatusHoverTip(Owner);
            }
        }
    }

    public override bool ShouldDie(Creature creature)
    {
        if (creature != Owner.Creature)
            return true;

        return !GremlinMob.ShouldPreventDeath(Owner);
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (creature != Owner.Creature)
            return;

        await GremlinMob.HandleActiveGremlinDeathAsync(Owner);
    }

    public override Task AfterRemoved()
    {
        if (Owner.Character is TheGremlins)
        {
            GremlinMob.CacheEncodedStateIfMissing(Owner, MobStateEncoded);
        }
        return Task.CompletedTask;
    }

    public override async Task BeforeCombatStart()
    {
        if (Owner.Creature.CombatState is { } combatState && Owner.Character is TheGremlins)
        {
            await GremlinMob.EnsureInitializedAsync(combatState, Owner, new ThrowingPlayerChoiceContext());
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (Owner.Character is TheGremlins)
        {
            GremlinMob.OnCombatEnd(Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRestSiteHeal(Player player, bool isMimicked)
    {
        if (player != Owner || Owner.Character is not TheGremlins)
            return Task.CompletedTask;

        int healAmount = Math.Max(1, (int)HealRestSiteOption.GetHealAmount(player));
        GremlinMob.SyncFrontHpFromCreature(player);
        GremlinMob.HealStandbyGremlins(player, healAmount);

        if (GremlinMob.CanResurrect(player))
        {
            int rezHp = Math.Max(1, player.Creature.MaxHp / 2);
            GremlinMob.ResurrectRandom(player, rezHp, preferCombatRng: false);
        }

        Flash();
        return Task.CompletedTask;
    }

    public override IReadOnlyList<LocString> ModifyExtraRestSiteHealText(
        Player player,
        IReadOnlyList<LocString> currentExtraText)
    {
        if (player != Owner
            || Owner.Character is not TheGremlins
            || !LocalContext.IsMe(Owner)
            || AdditionalRestSiteHealText is not { } extraText)
        {
            return currentExtraText;
        }

        var result = new LocString[currentExtraText.Count + 1];
        for (int i = 0; i < currentExtraText.Count; i++)
        {
            result[i] = currentExtraText[i];
        }
        result[currentExtraText.Count] = extraText;
        return result;
    }

    public override async Task AfterActEntered()
    {
        if (Owner.Character is not TheGremlins)
            return;
        if (Owner.RunState.CurrentActIndex <= 0 && Owner.RunState.TotalFloor <= 0)
            return;

        await GremlinMob.HealAllToFullAndResurrectAllAsync(Owner);
    }
}

public sealed class GremlinKnobUpgrade : GremlinKnobBase
{
    private bool _triggeredThisTurn;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => BaseKnobHoverTips;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisTurn = false;
    }

    public override async Task AfterObtained()
    {
        if (Owner.Relics.OfType<GremlinKnob>().FirstOrDefault() is { } oldKnob)
        {
            MobStateEncoded = oldKnob.MobStateEncoded;
            await RelicCmd.Remove(oldKnob);
        }

        if (Owner.Character is TheGremlins)
        {
            GremlinMob.SyncFrontHpFromCreature(Owner);
        }

        _triggeredThisTurn = false;
        Status = RelicStatus.Normal;
    }

    public override async Task BeforeCombatStart()
    {
        _triggeredThisTurn = false;
        Status = RelicStatus.Normal;
        await base.BeforeCombatStart();
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Creature.Side && participants.Contains(Owner.Creature))
        {
            _triggeredThisTurn = false;
            Status = RelicStatus.Normal;
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisTurn = false;
        Status = RelicStatus.Normal;
        return base.AfterCombatEnd(room);
    }

    public override async Task AfterShuffle(PlayerChoiceContext choiceContext, Player shuffler)
    {
        if (_triggeredThisTurn
            || shuffler != Owner
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisTurn = true;
        Status = RelicStatus.Disabled;
        Flash();

        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        }
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await GremlinMob.SwapNextAsync(Owner, combatState, choiceContext);
        }
    }
}

public sealed class ImpeccablePecs : GremlinRelic
{
    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        GremlinCard.TempHpHoverTip
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _triggeredThisCombat = false;
    }

    public override Task BeforeCombatStart()
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (_triggeredThisCombat
            || side != Owner.Creature.Side
            || !participants.Contains(Owner.Creature)
            || combatState.RoundNumber != 1
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _triggeredThisCombat = true;
        Flash();
        await PowerCmd.Apply<StrengthPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Strength.BaseValue,
            Owner.Creature,
            null);
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power is not StrengthPower
            || power.Owner != Owner.Creature
            || amount <= 0m
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<DownfallTempHpPower>(
            choiceContext,
            Owner.Creature,
            amount,
            Owner.Creature,
            null);
    }
}

public sealed class MagicalMallet : GremlinRelic
{
    private const int MaxTriggersPerTurn = 3;

    private int _remaining;
    private bool _inCombat;

    public override RelicRarity Rarity => RelicRarity.Uncommon;
    public override bool ShowCounter => _inCombat && _remaining > 0;
    public override int DisplayAmount => _remaining;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WizPower>(1m),
        new DynamicVar("MaxPerTurn", MaxTriggersPerTurn)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<WizPower>()
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _remaining = 0;
        _inCombat = false;
    }

    private void ResetTurnCounter(bool inCombat)
    {
        _inCombat = inCombat;
        _remaining = inCombat ? MaxTriggersPerTurn : 0;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress)
        {
            ResetTurnCounter(true);
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        ResetTurnCounter(true);
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Creature.Side && participants.Contains(Owner.Creature))
        {
            ResetTurnCounter(true);
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetTurnCounter(false);
        return Task.CompletedTask;
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power is not WeakPower
            || applier != Owner.Creature
            || power.Owner.Side == Owner.Creature.Side
            || amount <= 0m
            || _remaining <= 0
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _remaining--;
        if (_remaining <= 0)
            Status = RelicStatus.Disabled;
        InvokeDisplayAmountChanged();
        Flash();

        await PowerCmd.Apply<WizPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(WizPower)].BaseValue,
            Owner.Creature,
            null);
    }
}

public sealed class PricklyShields : GremlinRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterBlockGained(
        Creature creature,
        decimal amount,
        ValueProp props,
        CardModel? cardSource)
    {
        if (creature != Owner.Creature
            || creature.HasPower<FuriousPower>()
            || amount <= 0m
            || Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await GremlinMob.DealRandomUnpoweredDamageAsync(
            new ThrowingPlayerChoiceContext(),
            Owner,
            combatState,
            DynamicVars.Damage.BaseValue);
    }
}

public sealed class StolenMerchandise : GremlinRelic, IGremlinSwapListener
{
    public override RelicRarity Rarity => RelicRarity.Shop;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        GremlinCard.SwapHoverTip,
        GremlinCard.EchoHoverTip
    ];

    public async Task OnGremlinSwappedAsync(PlayerChoiceContext choiceContext, GremlinKind previous, GremlinKind current)
    {
        if (!Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var pool = ModelDb.CardPool<ColorlessCardPool>().AllCards
            .Where(c => c.CanBeGeneratedInCombat && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
            .ToList();
        if (pool.Count == 0)
            return;

        var template = pool[Owner.RunState.Rng.CombatCardGeneration.NextInt(pool.Count)];
        var created = combatState.CreateCard(template, Owner);
        if (GremlinMob.MakeEcho(created) is { } echo)
        {
            Flash();
            await CardPileCmd.AddGeneratedCardToCombat(echo, PileType.Hand, Owner);
        }
    }
}

public sealed class SupplyScroll : GremlinRelic
{
    private const int TriggerRound = 3;

    private int _turnsElapsed;
    private bool _inCombat;
    private bool _triggered;

    public override RelicRarity Rarity => RelicRarity.Rare;
    public override bool ShowCounter => _inCombat && !_triggered;
    public override int DisplayAmount => _turnsElapsed;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2),
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _turnsElapsed = 0;
        _inCombat = false;
        _triggered = false;
    }

    private void ResetState(bool inCombat)
    {
        _inCombat = inCombat;
        _turnsElapsed = 0;
        _triggered = false;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public override Task AfterObtained()
    {
        if (CombatManager.Instance.IsInProgress && Owner.Creature.CombatState is { } combatState)
        {
            _inCombat = true;
            _turnsElapsed = combatState.RoundNumber;
            _triggered = combatState.RoundNumber >= TriggerRound;
            Status = _triggered ? RelicStatus.Disabled : RelicStatus.Normal;
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        ResetState(true);
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetState(false);
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _triggered
            || !Owner.Creature.IsAlive
            || Owner.Creature.CombatState is not { } combatState
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        _inCombat = true;
        _turnsElapsed = combatState.RoundNumber;
        if (_turnsElapsed < TriggerRound)
        {
            InvokeDisplayAmountChanged();
            return;
        }

        _triggered = true;
        Status = RelicStatus.Disabled;
        InvokeDisplayAmountChanged();
        Flash();

        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        }
    }
}

public sealed class TagTeamwork : GremlinRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool HasUponPickupEffect => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<TagTeam>()
    ];

    public override async Task AfterObtained()
    {
        int count = DynamicVars.Cards.IntValue;
        for (int i = 0; i < count; i++)
        {
            var tagTeam = Owner.RunState.CreateCard<TagTeam>(Owner);
            await CardPileCmd.Add(tagTeam, PileType.Deck);
        }
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card is not TagTeam
            || card.Owner != Owner
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        await CardPileCmd.Draw(choiceContext, 1, Owner);
    }
}

public sealed class WizardHat : GremlinRelic, IGremlinWizConsumedListener
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WizPower>()
    ];

    public async Task OnWizConsumedAsync(PlayerChoiceContext choiceContext)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var debuffs = Owner.Creature.Powers
            .Where(p => p.TypeForCurrentAmount == PowerType.Debuff)
            .ToList();
        if (debuffs.Count == 0)
            return;

        var chosen = debuffs[Owner.RunState.Rng.Niche.NextInt(debuffs.Count)];
        Flash();
        await PowerCmd.Remove(chosen);
    }
}

public sealed class WizardStaff : GremlinRelic, IGremlinWizBonusProvider
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    public decimal BonusWizDamage => DynamicVars["WizBonus"].BaseValue;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("WizBonus", 7m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WizPower>()
    ];
}

public sealed class WoundPoker : GremlinRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Creature.Side
            || !participants.Contains(Owner.Creature)
            || Owner.Creature.CombatState is not { } combatState
            || !Owner.Creature.IsAlive
            || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        var weakened = combatState.HittableEnemies
            .Where(e => e.IsAlive && e.HasPower<WeakPower>())
            .ToList();
        if (weakened.Count == 0)
            return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            weakened,
            DynamicVars.Damage.BaseValue,
            ValueProp.Unpowered,
            dealer: Owner.Creature,
            cardSource: null,
            cardPlay: null);
    }
}
