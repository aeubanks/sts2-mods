using Downfall.Collector.Powers;

namespace Downfall.Collector.Cards;

/// <summary>
/// Billow (Uncommon, 3 cost, Skill):
/// Gain 18 (23) Block. Next turn, add Bellow into your hand.
/// </summary>
public sealed class Billow() : CollectorCard(3, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(18m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<CollectorBellow>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (CombatState is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var bellow = CombatState.CreateCard<CollectorBellow>(Owner);
            var power = await PowerCmd.Apply<AddCopyNextTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
            power?.QueueCard(bellow);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(5m);
    }
}

/// <summary>
/// Binding Call (Uncommon, 2 cost, Power):
/// Gain 6 (8) Temp HP. Torchhead gains "Apply 2 (3) Doom to a random enemy."
/// </summary>
public sealed class BindingCall() : CollectorCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempHp", 6m),
        new IntVar("TorchDoom", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        TempHpHoverTip,
        TorchHeadHoverTip,
        DoomHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CollectorMechanics.GainTempHpAsync(choiceContext, Owner.Creature, DynamicVars["TempHp"].BaseValue, this);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await TorchHeadPower.AddChannelAsync(
                choiceContext,
                Owner.Creature,
                TorchHeadChannel.RandomDoom,
                DynamicVars["TorchDoom"].IntValue,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["TempHp"].UpgradeValueBy(2m);
        DynamicVars["TorchDoom"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Black Bindings (Uncommon, 1 cost, Skill):
/// Apply 2 Weak, then apply 2 (4) Doom for each unique debuff on the enemy.
/// </summary>
public sealed class BlackBindings() : CollectorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WeakPower>(2m),
        new IntVar("DoomPerDebuff", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        DoomHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        await PowerCmd.Apply<WeakPower>(choiceContext, target, DynamicVars.Weak.BaseValue, Owner.Creature, this);

        if (!target.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int debuffCount = target.Powers.Count(p => p.Type == PowerType.Debuff);
        if (debuffCount > 0)
        {
            decimal totalDoom = debuffCount * DynamicVars["DoomPerDebuff"].BaseValue;
            await CollectorMechanics.ApplyDoomAsync(choiceContext, target, totalDoom, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["DoomPerDebuff"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Bonfire (Uncommon, 2 cost, Skill, Pyre):
/// Gain 12 (16) Block. Next turn, gain 1 Reserve.
/// </summary>
public sealed class Bonfire() : CollectorCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    public override bool IsPyre => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PyreHoverTip,
        ReservesHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<NextTurnReservePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Brain Drain (Uncommon, 0 cost, Skill, Exhaust):
/// Enemy loses 6 (7) HP. Add their Collected card into your hand (Upgraded: and Upgrade it).
/// </summary>
public sealed class BrainDrain() : CollectorCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HpLoss", 6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectedHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        await CreatureCmd.Damage(
            choiceContext,
            target,
            DynamicVars["HpLoss"].BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            this,
            cardPlay);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            RoomType roomType = CombatState?.Encounter?.RoomType ?? RoomType.Monster;
            var collected = CollectorMechanics.CreateCollectibleForEnemy(Owner, target, roomType);
            if (IsUpgraded && collected.IsUpgradable)
                collected.UpgradeInternal();
            await CardPileCmd.AddGeneratedCardToCombat(collected, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HpLoss"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Can't Touch This (Uncommon, 2 cost, Power):
/// Gain 2 (3) Dexterity. When you fully block an attack, apply 2 Doom to the attacker.
/// </summary>
public sealed class CantTouchThis() : CollectorCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DexterityPower>(2m),
        new PowerVar<CantTouchThisPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DexterityPower>(),
        DoomHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, DynamicVars.Dexterity.BaseValue, Owner.Creature, this);
        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<CantTouchThisPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars["CantTouchThisPower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Dexterity.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Cursed Wail (Uncommon, 2 cost, Skill, Exhaust):
/// ALL enemies lose 9 (11) Strength this turn. Afflicted enemies lose 1 (2) Strength.
/// </summary>
public sealed class CursedWail() : CollectorCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override bool ShouldGlowGoldInternal =>
        CombatState is not null && CombatState.HittableEnemies.Any(CollectorMechanics.IsAfflicted);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempStrengthLoss", 9m),
        new IntVar("AfflictedStrengthLoss", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        AfflictedHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        decimal tempLoss = DynamicVars["TempStrengthLoss"].BaseValue;
        decimal permLoss = DynamicVars["AfflictedStrengthLoss"].BaseValue;
        var enemies = CombatState.HittableEnemies.Where(e => e.IsAlive).ToList();

        foreach (var enemy in enemies)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!enemy.IsAlive)
                continue;
            await PowerCmd.Apply<DarkShacklesPower>(choiceContext, enemy, tempLoss, Owner.Creature, this);
        }

        foreach (var enemy in enemies)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!enemy.IsAlive || !CollectorMechanics.IsAfflicted(enemy))
                continue;
            await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, -permLoss, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["TempStrengthLoss"].UpgradeValueBy(2m);
        DynamicVars["AfflictedStrengthLoss"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Darkwillow Kindling (DarkwoodKindling, Uncommon, Unplayable, Skill):
/// When Exhausted, gain 2 Reserve next turn. Upgraded: Retain.
/// </summary>
public sealed class DarkwoodKindling() : CollectorCard(-1, CardType.Skill, CardRarity.Uncommon, TargetType.None)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<NextTurnReservePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ReservesHoverTip
    ];

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card != this || Owner is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<NextTurnReservePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["NextTurnReservePower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// Double Trouble (Uncommon, 1 cost, Skill):
/// Gain 6 (9) Block. Your next Collected card this turn is played twice.
/// </summary>
public sealed class DoubleTrouble() : CollectorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectedHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<NextCollectedTwicePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Empower (Uncommon, X cost, Power):
/// Gain X Strength at the start of your next 2 (3) turns.
/// </summary>
public sealed class Empower() : CollectorCard(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Turns", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int x = ResolveEnergyXValue();
        if (x > 0)
        {
            await StrengthOverTurnsPower.ApplyAsync(
                choiceContext,
                Owner.Creature,
                DynamicVars["Turns"].IntValue,
                x,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Turns"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Sever Soul (Extricate, Uncommon, 2 cost, Attack):
/// Exhaust all non-Attack cards in your hand. Deal 16 (22) damage.
/// </summary>
public sealed class Extricate() : CollectorCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(16m, ValueProp.Move)
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (Owner.PlayerCombatState is { } pcs)
        {
            var nonAttacks = pcs.Hand.Cards
                .Where(c => !ReferenceEquals(c, this) && c.Type != CardType.Attack)
                .ToList();

            foreach (var card in nonAttacks)
            {
                if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                    break;
                if (pcs.Hand.Cards.Contains(card))
                {
                    await CardCmd.Exhaust(choiceContext, card);
                }
            }
        }

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is not null)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
    }
}

/// <summary>
/// Feel My Pain (Uncommon, 1 cost, Power):
/// Whenever you Exhaust a card, a random enemy loses 4 (5) HP.
/// </summary>
public sealed class FeelMyPain() : CollectorCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<FeelMyPainPower>(4m)
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<FeelMyPainPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["FeelMyPainPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["FeelMyPainPower"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Finalize (Uncommon, 4 cost, Skill, Exhaust, Healing/no combat generation):
/// When the enemy dies, heal 6 (8) HP. Apply 24 (28) Doom.
/// </summary>
public sealed class Finalize() : CollectorCard(4, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<CollectorDoomPower>(24m),
        new PowerVar<HealIfDieThisTurnPower>(6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DoomHoverTip,
        HoverTipFactory.FromPower<HealIfDieThisTurnPower>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        await PowerCmd.Apply<HealIfDieThisTurnPower>(
            choiceContext,
            target,
            DynamicVars["HealIfDieThisTurnPower"].BaseValue,
            Owner.Creature,
            this);

        if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CollectorMechanics.ApplyDoomAsync(
                choiceContext,
                target,
                DynamicVars["CollectorDoomPower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["CollectorDoomPower"].UpgradeValueBy(4m);
        DynamicVars["HealIfDieThisTurnPower"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Flame Lash (Uncommon, 1 cost, Attack, Pyre):
/// Deal 8 (12) damage, then add Pyred card's base damage to this card for the rest of combat.
/// </summary>
public sealed class FlameLash() : CollectorCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool IsPyre => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PyreHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is not null)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }

        if (pyredCard is not null
            && pyredCard.DynamicVars.TryGetValue("Damage", out var dmgVar)
            && dmgVar.BaseValue > 0m)
        {
            DynamicVars.Damage.BaseValue += dmgVar.BaseValue;
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

/// <summary>
/// Fleeting Embers (Uncommon, 1 cost, Skill, Pyre):
/// Gain 5 (8) Block. Add 2 Embers into your hand.
/// </summary>
public sealed class FleetingEmbers() : CollectorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;
    public override bool IsPyre => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new IntVar("EmberCount", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PyreHoverTip,
        HoverTipFactory.FromCard<Ember>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int count = DynamicVars["EmberCount"].IntValue;
        for (int i = 0; i < count; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var ember = CombatState.CreateCard<Ember>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(ember, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Forgery (Uncommon, 1 cost, Attack):
/// Deal 8 (10) damage. Choose 1 of 2 (3) cards from your Collected pile to add a copy of into your hand.
/// </summary>
public sealed class Forgery() : CollectorCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new IntVar("ChoiceCount", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectedHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is not null)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }

        if (CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var cData = CollectorCombatState.Get(CombatState).GetPlayer(Owner);
        if (cData.CombatCollection.Count == 0)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var pool = cData.CombatCollection.ToList();
        int count = Math.Min(pool.Count, DynamicVars["ChoiceCount"].IntValue);
        var choices = new List<CardModel>(count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.NextInt(pool.Count);
            choices.Add(pool[idx].CreateClone());
            pool.RemoveAt(idx);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        if (chosen is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["ChoiceCount"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Greenpyre Locus (Uncommon, 1 cost, Skill):
/// Choose 1 of 3 Collected cards to add into your hand. Add 2 (3) copies of it into your Collected pile.
/// </summary>
public sealed class GreenpyreLocus() : CollectorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Copies", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectedHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var pool = CollectorMechanics.AllPoolCollectibleTypes.ToList();
        int pickCount = Math.Min(3, pool.Count);
        var choices = new List<CardModel>(pickCount);
        for (int i = 0; i < pickCount; i++)
        {
            int idx = rng.NextInt(pool.Count);
            var canonical = ModelDb.GetById<CardModel>(ModelDb.GetId(pool[idx]));
            choices.Add(CombatState.CreateCard(canonical, Owner));
            pool.RemoveAt(idx);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        if (chosen is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var chosenCanonical = ModelDb.GetById<CardModel>(chosen.Id);
        await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);

        var cData = CollectorCombatState.Get(CombatState).GetPlayer(Owner);
        int copies = DynamicVars["Copies"].IntValue;
        for (int i = 0; i < copies; i++)
        {
            var copy = CombatState.CreateCard(chosenCanonical, Owner);
            int insertPos = rng.NextInt(cData.CombatCollection.Count + 1);
            cData.CombatCollection.Insert(insertPos, copy);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Copies"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Heat Wave (Heatwave, Uncommon, 0 cost, Attack):
/// Deal 5 (8) damage to ALL enemies. Add an Ember into your hand.
/// </summary>
public sealed class Heatwave() : CollectorCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Ember>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (CombatState is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            var ember = CombatState.CreateCard<Ember>(Owner);
            await CardPileCmd.AddGeneratedCardToCombat(ember, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Hoard (Uncommon, 1 cost, Skill, Pyre):
/// Draw 2 (3) cards. This turn, they Retain.
/// </summary>
public sealed class Hoard() : CollectorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool IsPyre => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PyreHoverTip,
        HoverTipFactory.FromKeyword(CardKeyword.Retain)
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var drawn = await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        foreach (var card in drawn)
        {
            card.GiveSingleTurnRetain();
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Hurting (Uncommon, 1 cost, Attack, Ethereal):
/// Deal 10 (13) damage. If Exhausted, add a Greater Hurting (Greater Hurting+) into your hand.
/// </summary>
public sealed class Hurting() : CollectorCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<GreaterHurting>(IsUpgraded)
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card != this || Owner is null || CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var next = CombatState.CreateCard<GreaterHurting>(Owner);
        if (IsUpgraded)
            CardCmd.Upgrade(next);
        await CardPileCmd.AddGeneratedCardToCombat(next, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

/// <summary>
/// I'll Take That (IllTakeThat, Uncommon, 1 cost, Attack):
/// Steal up to 10 (13) of the enemy's Block. Deal 10 (13) damage.
/// </summary>
public sealed class IllTakeThat() : CollectorCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override bool ShouldGlowGoldInternal =>
        CombatState is not null && CombatState.HittableEnemies.Any(e => e.IsAlive && e.Block > 0);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new IntVar("StealBlock", 10m)
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        if (target.Block > 0)
        {
            int toSteal = Math.Min(DynamicVars["StealBlock"].IntValue, target.Block);
            if (toSteal > 0)
            {
                await CreatureCmd.LoseBlock(choiceContext, target, toSteal, Owner.Creature);
                if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await CreatureCmd.GainBlock(Owner.Creature, toSteal, ValueProp.Unpowered, null);
            }
        }

        if (target.IsAlive && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars["StealBlock"].UpgradeValueBy(3m);
    }
}

/// <summary>
/// Inflict Agony (Uncommon, 2 cost, Attack):
/// Deal 12 (18) damage. If the enemy is not Afflicted, apply 2 Weak and 2 Vulnerable.
/// </summary>
public sealed class InflictAgony() : CollectorCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override bool ShouldGlowGoldInternal =>
        CombatState is not null && CombatState.HittableEnemies.Any(e => e.IsAlive && !CollectorMechanics.IsAfflicted(e));

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfflictedHoverTip,
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding && !CollectorMechanics.IsAfflicted(target))
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, target, 2m, Owner.Creature, this);
            if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await PowerCmd.Apply<VulnerablePower>(choiceContext, target, 2m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
    }
}

/// <summary>
/// Karma (Uncommon, 1 cost, Power):
/// At the end of your turn, gain 2 (3) Block, plus 2 (3) more for each Afflicted enemy.
/// </summary>
public sealed class Karma() : CollectorCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<KarmaPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        AfflictedHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<KarmaPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["KarmaPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["KarmaPower"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Lantern Flare (Uncommon, 2 cost, Skill, Pyre):
/// Apply 12 (15) Doom. Enemy gains 3 (4) more Doom at the end of each of its turns.
/// </summary>
public sealed class LanternFlare() : CollectorCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool IsPyre => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<CollectorDoomPower>(12m),
        new PowerVar<LanternFlarePower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PyreHoverTip,
        DoomHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        await CollectorMechanics.ApplyDoomAsync(
            choiceContext,
            target,
            DynamicVars["CollectorDoomPower"].BaseValue,
            Owner.Creature,
            this);

        if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<LanternFlarePower>(
                choiceContext,
                target,
                DynamicVars["LanternFlarePower"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["CollectorDoomPower"].UpgradeValueBy(3m);
        DynamicVars["LanternFlarePower"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Mini-Curse (MiniCurse, Uncommon, 0 cost, Skill, Pyre):
/// Apply 1 Weak and 1 Vulnerable (Upgraded: to ALL enemies).
/// </summary>
public sealed class MiniCurse() : CollectorCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool IsPyre => true;

    public override TargetType TargetType => IsUpgraded ? TargetType.AllEnemies : TargetType.AnyEnemy;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PyreHoverTip,
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (IsUpgraded)
        {
            foreach (var enemy in CombatState.HittableEnemies.Where(e => e.IsAlive).ToList())
            {
                if (CombatManager.Instance.IsOverOrEnding)
                    break;
                if (!enemy.IsAlive)
                    continue;

                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, 1m, Owner.Creature, this);
                if (enemy.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, 1m, Owner.Creature, this);
            }
        }
        else
        {
            var target = ResolveTarget(Owner, cardPlay.Target);
            if (target is not null)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, target, 1m, Owner.Creature, this);
                if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await PowerCmd.Apply<VulnerablePower>(choiceContext, target, 1m, Owner.Creature, this);
            }
        }
    }
}

/// <summary>
/// Oakbrim Kindling (Uncommon, Unplayable, Skill):
/// When Exhausted, draw 2 (3) cards.
/// </summary>
public sealed class OakbrimKindling() : CollectorCard(-1, CardType.Skill, CardRarity.Uncommon, TargetType.None)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card != this || Owner is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

/// <summary>
/// Raging Call (Uncommon, 2 cost, Power):
/// Gain 6 (7) Temp HP. Torch Head gains "Deal 3 (5) damage to ALL enemies."
/// </summary>
public sealed class RagingCall() : CollectorCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TempHp", 6m),
        new IntVar("TorchAoe", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        TempHpHoverTip,
        TorchHeadHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await CollectorMechanics.GainTempHpAsync(choiceContext, Owner.Creature, DynamicVars["TempHp"].BaseValue, this);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await TorchHeadPower.AddChannelAsync(
                choiceContext,
                Owner.Creature,
                TorchHeadChannel.AoeDamage,
                DynamicVars["TorchAoe"].IntValue,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["TempHp"].UpgradeValueBy(1m);
        DynamicVars["TorchAoe"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Rotwood Kindling (Uncommon, Unplayable, Skill):
/// When Exhausted, apply 2 (3) Vulnerable and 4 (6) Doom to ALL enemies.
/// </summary>
public sealed class RotwoodKindling() : CollectorCard(-1, CardType.Skill, CardRarity.Uncommon, TargetType.None)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VulnerablePower>(2m),
        new PowerVar<CollectorDoomPower>(4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        DoomHoverTip
    ];

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card != this || Owner is null || CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        decimal vuln = DynamicVars.Vulnerable.BaseValue;
        decimal doom = DynamicVars["CollectorDoomPower"].BaseValue;
        foreach (var enemy in CombatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!enemy.IsAlive)
                continue;

            await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, vuln, Owner.Creature, this);
            if (enemy.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await CollectorMechanics.ApplyDoomAsync(choiceContext, enemy, doom, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
        DynamicVars["CollectorDoomPower"].UpgradeValueBy(2m);
    }
}

/// <summary>
/// Seed of Doubt (Uncommon, 0 cost, Skill):
/// Apply 3 Doom. Whenever another card is Exhausted while this is in your hand, increase its Doom by 1 (2).
/// </summary>
public sealed class SeedOfDoubt() : CollectorCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<CollectorDoomPower>(3m),
        new IntVar("DoomGrowth", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DoomHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        await CollectorMechanics.ApplyDoomAsync(
            choiceContext,
            target,
            DynamicVars["CollectorDoomPower"].BaseValue,
            Owner.Creature,
            this);
    }

    public override Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card != this
            && Owner is not null
            && card.Owner == Owner
            && Pile?.Type == PileType.Hand
            && !CombatManager.Instance.IsOverOrEnding)
        {
            DynamicVars["CollectorDoomPower"].BaseValue += DynamicVars["DoomGrowth"].BaseValue;
        }
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["DoomGrowth"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Shadow Daggers (Uncommon, 1 cost, Attack, Exhaust):
/// Deal 3 (5) damage for each Collected card played this combat.
/// </summary>
public sealed class ShadowDaggers() : CollectorCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedVar("HitCount").WithMultiplier((card, _) =>
        {
            if (card.CombatState is null || card.Owner is null)
                return 0m;
            return CollectorCombatState.Get(card.CombatState).GetPlayer(card.Owner).CollectedCardsPlayedThisCombat;
        })
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectedHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (CombatState is null)
            return;

        var target = ResolveTarget(Owner, cardPlay.Target);
        if (target is null)
            return;

        int hits = CollectorCombatState.Get(CombatState).GetPlayer(Owner).CollectedCardsPlayedThisCombat;
        if (hits <= 0)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

/// <summary>
/// Soulforge (Uncommon, 1 cost, Skill, Exhaust):
/// Draw a card from your Collected pile. Gain 1 (2) Upgraded copy/copies of it into your hand.
/// </summary>
public sealed class Soulforge() : CollectorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Copies", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CollectedHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var drawn = await CollectorMechanics.DrawFromCollectionAsync(choiceContext, Owner);
        if (drawn is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int copies = DynamicVars["Copies"].IntValue;
        for (int i = 0; i < copies; i++)
        {
            if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
                break;

            var copy = drawn.CreateClone();
            if (copy.IsUpgradable)
                CardCmd.Upgrade(copy);
            await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Copies"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Suffering (Uncommon, 1 cost, Power):
/// Whenever you apply Weak or Vulnerable to an enemy, also apply 2 (3) Doom to them.
/// </summary>
public sealed class Suffering() : CollectorCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SufferingPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        DoomHoverTip
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        await PowerCmd.Apply<SufferingPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["SufferingPower"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["SufferingPower"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// Void Armor (Uncommon, 1 cost, Skill):
/// EVERYONE gains 10 (13) Block and 1 Blur.
/// </summary>
public sealed class VoidArmor() : CollectorCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BlurPower>()
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (CombatState is null || !Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        decimal enemyBlock = DynamicVars.Block.BaseValue;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<BlurPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }

        foreach (var enemy in CombatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;
            if (!enemy.IsAlive)
                continue;

            await CreatureCmd.GainBlock(enemy, enemyBlock, ValueProp.Unpowered, null);
            if (enemy.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                await PowerCmd.Apply<BlurPower>(choiceContext, enemy, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

/// <summary>
/// Whirling Flame (Uncommon, 2 cost, Attack):
/// Deal 15 (19) damage to ALL enemies. Put a card from your Discard Pile on top of your Draw Pile.
/// </summary>
public sealed class WhirlingFlame() : CollectorCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move)
    ];

    protected override async Task OnCollectorPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay, CardModel? pyredCard)
    {
        if (CombatState is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!Owner.Creature.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        var discard = PileType.Discard.GetPile(Owner);
        if (discard.Cards.Count == 0)
            return;

        CardModel? chosen;
        if (discard.Cards.Count == 1)
        {
            chosen = discard.Cards[0];
        }
        else
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, discard.Cards.ToList(), Owner, prefs)).FirstOrDefault();
        }

        if (chosen is not null && Owner.Creature.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await CardPileCmd.Add(chosen, PileType.Draw, CardPilePosition.Top);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
