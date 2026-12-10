using Downfall.Hermit.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Downfall.Hermit.Cards;

public sealed class BigShot()
    : HermitCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BigShotPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DeadOnHoverTip,
        HoverTipFactory.FromPower<VigorPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BigShotPower>(choiceContext, Owner.Creature, DynamicVars[nameof(BigShotPower)].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(BigShotPower)].UpgradeValueBy(1m);
    }
}

public sealed class Brawl()
    : HermitCard(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BrawlPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BruisePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BrawlPower>(choiceContext, Owner.Creature, DynamicVars[nameof(BrawlPower)].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(BrawlPower)].UpgradeValueBy(2m);
    }
}

public sealed class Cheat()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool UsesDeadOn => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        int triggers = await ConsumeDeadOnTriggersAsync(cardPlay);

        var drawCards = PileType.Draw.GetPile(Owner).Cards;
        if (drawCards.Count == 0)
            return;

        var topCards = drawCards.Take(DynamicVars.Cards.IntValue).ToList();
        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, topCards, Owner, prefs)).FirstOrDefault();
        if (chosen is null)
            return;

        if (chosen.TargetType == TargetType.AnyEnemy && CombatState.HittableEnemies.Count == 0)
            return;

        if (triggers > 0 && chosen is HermitCard { UsesDeadOn: true } hermitCard)
        {
            hermitCard.ForceDeadOnOnce(triggers);
        }

        try
        {
            var target = chosen.TargetType == TargetType.AnyEnemy
                ? Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies)
                : null;
            await CardCmd.AutoPlay(choiceContext, chosen, target);
        }
        finally
        {
            (chosen as HermitCard)?.ClearForcedDeadOn();
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(2m);
    }
}

public sealed class Combo()
    : HermitCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ComboPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DeadOnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ComboPower>(choiceContext, Owner.Creature, DynamicVars[nameof(ComboPower)].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(ComboPower)].UpgradeValueBy(1m);
    }
}

public sealed class CursedWeapon()
    : HermitCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private int _bonusDamage;

    public override bool CanBeGeneratedInCombat => false;

    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    [SavedProperty]
    public int BonusDamage
    {
        get => _bonusDamage;
        set
        {
            AssertMutable();
            _bonusDamage = value;
            DynamicVars.Damage.BaseValue = 10m + _bonusDamage;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m + _bonusDamage, ValueProp.Move),
        new HpLossVar(2m),
        new IntVar("DamageIncrease", 1m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await CreatureCmd.Damage(
            choiceContext,
            Owner.Creature,
            DynamicVars.HpLoss.BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer: null,
            cardSource: this,
            cardPlay: cardPlay);

        if (!Owner.Creature.IsAlive)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        int inc = DynamicVars["DamageIncrease"].IntValue;
        // Permanently buff all CursedWeapons in combat and in the player's master deck.
        var buffed = new HashSet<CursedWeapon>(ReferenceEqualityComparer.Instance);
        void Buff(CursedWeapon cw)
        {
            if (buffed.Add(cw))
            {
                cw.BonusDamage += inc;
            }
        }

        Buff(this);
        if (Owner.PlayerCombatState is { } pcs)
        {
            foreach (var c in pcs.AllCards.OfType<CursedWeapon>())
                Buff(c);
        }
        foreach (var deckCard in Owner.Deck.Cards.OfType<CursedWeapon>())
            Buff(deckCard);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class DeadMansHand()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    private static int RarityRank(CardModel card)
    {
        if (card.Type == CardType.Status)
            return -1;
        if (card.Type == CardType.Curse)
            return 0;

        return card.Rarity switch
        {
            CardRarity.Ancient => 6,
            CardRarity.Rare => 5,
            CardRarity.Uncommon => 4,
            CardRarity.Common => 3,
            CardRarity.Event or CardRarity.Token or CardRarity.Quest => 2,
            CardRarity.Basic => 1,
            CardRarity.Curse => 0,
            _ => -1,
        };
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var handCards = PileType.Hand.GetPile(Owner).Cards.ToList();
        if (handCards.Count > 0)
        {
            await CardCmd.Discard(choiceContext, handCards);
        }

        var drawPile = PileType.Draw.GetPile(Owner);
        var rarest = drawPile.Cards
            .OrderByDescending(RarityRank)
            .Take(DynamicVars.Cards.IntValue)
            .ToList();

        foreach (var card in rarest)
        {
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class Deadeye()
    : HermitCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool UsesDeadOn => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move),
        new PowerVar<StrengthPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ..base.ExtraHoverTips,
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        int triggers = await ConsumeDeadOnTriggersAsync(cardPlay);
        if (triggers > 0)
        {
            await PowerCmd.Apply<StrengthPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars.Strength.BaseValue * triggers,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars.Strength.UpgradeValueBy(1m);
    }
}

public sealed class Desperado()
    : HermitCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        DynamicVars.Damage.BaseValue *= 2m;
        EnergyCost.AddThisCombat(1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class Determination()
    : HermitCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DeterminationPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DeterminationPower>(choiceContext, Owner.Creature, DynamicVars[nameof(DeterminationPower)].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

public sealed class Enervate()
    : HermitCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    public override bool UsesDeadOn => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new EnergyVar(1),
        new CardsVar(1)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        int triggers = await ConsumeDeadOnTriggersAsync(cardPlay);
        for (int i = 0; i < triggers; i++)
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class EyeOfTheStorm()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ConcentratedPower>(),
        DeadOnHoverTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ConcentratedPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        if (Owner.PlayerCombatState is { } pcs)
        {
            int missing = Owner.MaxEnergy - pcs.Energy;
            if (missing > 0)
            {
                await PlayerCmd.GainEnergy(missing, Owner);
            }
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class FlashPowder()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    public override bool GainsBlock => true;
    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new PowerVar<StrengthPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        decimal loss = DynamicVars.Strength.BaseValue;
        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, -loss, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Strength.UpgradeValueBy(1m);
    }
}

public sealed class FullyLoaded()
    : HermitCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var matches = PileType.Draw.GetPile(Owner).Cards
            .Where(c => c.Tags.Contains(CardTag.Strike) || c.Tags.Contains(CardTag.Defend))
            .ToList();

        var hand = PileType.Hand.GetPile(Owner);
        foreach (var card in matches)
        {
            if (hand.Cards.Count >= CardPile.MaxCardsInHand)
                break;
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

public sealed class Gestalt()
    : HermitCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RuggedPower>(2m),
        new PowerVar<VulnerablePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RuggedPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<RuggedPower>(choiceContext, Owner.Creature, DynamicVars[nameof(RuggedPower)].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, Owner.Creature, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Vulnerable.UpgradeValueBy(-1m);
    }
}

public sealed class GhostlyPresence()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool UsesDeadOn => true;
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new PowerVar<WeakPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ..base.ExtraHoverTips,
        HoverTipFactory.FromPower<WeakPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        int triggers = await ConsumeDeadOnTriggersAsync(cardPlay);
        decimal weak = DynamicVars.Weak.BaseValue;
        for (int i = 0; i < triggers; i++)
        {
            foreach (var enemy in CombatState.HittableEnemies.ToList())
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, weak, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Weak.UpgradeValueBy(1m);
    }
}

public sealed class GoldenBullet()
    : HermitCard(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    private int _costReduction;

    public override bool CanBeGeneratedInCombat => false;

    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    [SavedProperty]
    public int CostReduction
    {
        get => _costReduction;
        set
        {
            AssertMutable();
            _costReduction = Math.Clamp(value, 0, 3);
            EnergyCost.SetCustomBaseCost(Math.Max(0, 3 - _costReduction));
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(18m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Fatal)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool shouldTriggerFatal = cardPlay.Target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (shouldTriggerFatal && attack.Results.SelectMany(r => r).Any(r => r.WasTargetKilled))
        {
            CostReduction++;
            if (DeckVersion is GoldenBullet deckBullet)
            {
                deckBullet.CostReduction++;
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(6m);
    }
}

public sealed class Grudge()
    : HermitCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(9m),
        new ExtraDamageVar(2m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier((card, _) =>
            card.Owner?.PlayerCombatState?.AllCards.Count(c =>
                c.Type == CardType.Curse && c.Pile?.Type != PileType.Exhaust)
            ?? card.Owner?.Deck.Cards.Count(c => c.Type == CardType.Curse)
            ?? 0)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.ExtraDamage.UpgradeValueBy(1m);
    }
}

public sealed class Horror()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BruisePower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BruisePower>(),
        HoverTipFactory.FromPower<HorrorPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        decimal bruise = DynamicVars[nameof(BruisePower)].BaseValue;
        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            await PowerCmd.Apply<BruisePower>(choiceContext, enemy, bruise, Owner.Creature, this);
            await PowerCmd.Apply<HorrorPower>(choiceContext, enemy, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(BruisePower)].UpgradeValueBy(2m);
    }
}

public sealed class LoneWolf()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var hand = PileType.Hand.GetPile(Owner);
        var candidates = hand.Cards.Where(c => !ReferenceEquals(c, this)).ToList();
        if (candidates.Count == 0)
            return;

        CardModel? kept;
        if (candidates.Count == 1)
        {
            kept = candidates[0];
        }
        else
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            kept = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => !ReferenceEquals(c, this), this)).FirstOrDefault();
            if (kept is null)
                return;
        }

        if (!kept.EnergyCost.CostsX && kept.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
        {
            kept.EnergyCost.SetThisTurn(0, reduceOnly: true);
        }

        var toDiscard = hand.Cards.Where(c => !ReferenceEquals(c, kept) && !ReferenceEquals(c, this)).ToList();
        if (toDiscard.Count > 0)
        {
            await CardCmd.Discard(choiceContext, toDiscard);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class LuckOfTheDraw()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("CostThreshold", 3m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        const int maxDraws = 100;
        int threshold = DynamicVars["CostThreshold"].IntValue;
        int totalCost = 0;

        for (int draws = 0; totalCost < threshold && draws < maxDraws; draws++)
        {
            var drawn = (await CardPileCmd.Draw(choiceContext, 1, Owner)).ToList();
            if (drawn.Count == 0)
                break;

            foreach (var card in drawn)
            {
                if (!card.EnergyCost.CostsX && !card.Keywords.Contains(CardKeyword.Unplayable))
                {
                    int cost = card.EnergyCost.GetWithModifiers(CostModifiers.All);
                    if (cost > 0)
                    {
                        totalCost += cost;
                    }
                }
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["CostThreshold"].UpgradeValueBy(1m);
    }
}

public sealed class Maintenance()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<MaintenanceStrikePower>(3m),
        new PowerVar<DexterityPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MaintenanceStrikePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(MaintenanceStrikePower)].BaseValue,
            Owner.Creature,
            this);

        await PowerCmd.Apply<DexterityPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Dexterity.BaseValue,
            Owner.Creature,
            this);

        EnergyCost.AddThisCombat(1);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(MaintenanceStrikePower)].UpgradeValueBy(1m);
        DynamicVars.Dexterity.UpgradeValueBy(1m);
    }
}

public sealed class Malice()
    : HermitCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(16m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        bool exhaustedCurse = false;
        var hand = PileType.Hand.GetPile(Owner);
        if (hand.Cards.Any(c => !ReferenceEquals(c, this)))
        {
            var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
            var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => !ReferenceEquals(c, this), this)).FirstOrDefault();
            if (chosen is not null)
            {
                exhaustedCurse = chosen.Type == CardType.Curse;
                await CardCmd.Exhaust(choiceContext, chosen);
            }
        }

        if (exhaustedCurse)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .TargetingAllOpponents(CombatState)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }
        else
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class Midnight()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<ImpendingDoom>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        var doom = CombatState.CreateCard<ImpendingDoom>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(doom, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

public sealed class NoHoldsBarred()
    : HermitCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(19m, ValueProp.Move),
        new PowerVar<BruisePower>(5m),
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BruisePower>(),
        HoverTipFactory.FromPower<HermitDrainedPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        decimal bruise = DynamicVars[nameof(BruisePower)].BaseValue;
        foreach (var enemy in CombatState.HittableEnemies.ToList())
        {
            await PowerCmd.Apply<BruisePower>(choiceContext, enemy, bruise, Owner.Creature, this);
        }

        await PowerCmd.Apply<HermitDrainedPower>(choiceContext, Owner.Creature, DynamicVars.Energy.IntValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars[nameof(BruisePower)].UpgradeValueBy(1m);
    }
}

public sealed class Ricochet()
    : HermitCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        DeadOnHoverTip
    ];

    protected override bool ShouldGlowGoldInternal =>
        CombatState is not null && GetDeadOnTriggersThisTurn(Owner, CombatState) > 0;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        int repeats = GetDeadOnTriggersThisTurn(Owner, CombatState);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (repeats > 0 && CombatState.HittableEnemies.Count > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(repeats)
                .FromCard(this, cardPlay)
                .TargetingRandomOpponents(CombatState)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class Scavenge()
    : HermitCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool UsesDeadOn => true;
    public override bool CanBeGeneratedInCombat => false;
    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PlatingPower>(4m),
        new GoldVar(5)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ..base.ExtraHoverTips,
        HoverTipFactory.FromPower<PlatingPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(PlatingPower)].BaseValue,
            Owner.Creature,
            this);

        int triggers = await ConsumeDeadOnTriggersAsync(cardPlay);
        if (triggers > 0)
        {
            await PlayerCmd.GainGold(DynamicVars.Gold.IntValue * triggers, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(PlatingPower)].UpgradeValueBy(1m);
        DynamicVars.Gold.UpgradeValueBy(5m);
    }
}

public sealed class ShadowCloak()
    : HermitCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ShadowCloakPower>(4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ShadowCloakPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars[nameof(ShadowCloakPower)].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[nameof(ShadowCloakPower)].UpgradeValueBy(2m);
    }
}

public sealed class Shortfuse()
    : HermitCard(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(18m, ValueProp.Move)
    ];

    private static bool IsStrikeOrDefend(CardModel card) =>
        card.Tags.Contains(CardTag.Strike) || card.Tags.Contains(CardTag.Defend);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (!ReferenceEquals(card, this) || IsClone || CombatState is null)
            return Task.CompletedTask;

        int count = CombatManager.Instance.History.CardPlaysFinished.Count(e =>
            e.CardPlay.Player == Owner
            && e.HappenedThisTurn(CombatState)
            && IsStrikeOrDefend(e.CardPlay.Card));
        if (count > 0)
        {
            EnergyCost.AddThisTurn(-count);
        }
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner == Owner && IsStrikeOrDefend(cardPlay.Card))
        {
            EnergyCost.AddThisTurn(-1);
        }
        return base.AfterCardPlayed(choiceContext, cardPlay);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}

public sealed class Showdown()
    : HermitCard(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        var strikes = PileType.Hand.GetPile(Owner).Cards
            .Where(c => !ReferenceEquals(c, this) && c.Tags.Contains(CardTag.Strike))
            .ToList();

        foreach (var strike in strikes)
        {
            if (CombatManager.Instance.IsOverOrEnding || CombatState.HittableEnemies.Count == 0)
                break;
            if (strike.Pile?.Type != PileType.Hand)
                continue;

            var target = strike.TargetType == TargetType.AnyEnemy
                ? Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies)
                : null;
            await CardCmd.AutoPlay(choiceContext, strike, target);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class Snipe()
    : HermitCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsUpgraded
            ? [DeadOnHoverTip, HoverTipFactory.FromPower<ConcentratedPower>()]
            : [DeadOnHoverTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<SnipePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        if (IsUpgraded && !Owner.Creature.HasPower<ConcentratedPower>())
        {
            await PowerCmd.Apply<ConcentratedPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
    }
}

public sealed class Spite()
    : HermitCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromKeyword(CardKeyword.Unplayable)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var unplayable = PileType.Hand.GetPile(Owner).Cards
            .Where(c => !ReferenceEquals(c, this) && c.Keywords.Contains(CardKeyword.Unplayable))
            .ToList();

        foreach (var card in unplayable)
        {
            await CardCmd.Exhaust(choiceContext, card);
        }

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.IntValue, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class TakeAim()
    : HermitCard(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ConcentratedPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!Owner.Creature.HasPower<TakeAimPower>())
        {
            await PowerCmd.Apply<TakeAimPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }

        if (IsUpgraded && !Owner.Creature.HasPower<ConcentratedPower>())
        {
            await PowerCmd.Apply<ConcentratedPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
    }
}

public sealed class TakeCover()
    : HermitCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override bool HasEnergyCostX => true;

    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<HermitDefend>(upgrade: IsUpgraded)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(CombatState);
        int upgrades = ResolveEnergyXValue() + (IsUpgraded ? 1 : 0);

        var defend = CombatState.CreateCard<HermitDefend>(Owner);
        defend.EnergyCost.SetThisCombat(0);
        if (upgrades >= 1)
        {
            CardCmd.Upgrade(defend);
            if (upgrades > 1)
            {
                defend.DynamicVars.Block.BaseValue += 3m * (upgrades - 1);
            }
        }

        await CardPileCmd.AddGeneratedCardToCombat(defend, PileType.Hand, Owner);
    }

    protected override void OnUpgrade()
    {
    }
}

public sealed class Virtue()
    : HermitCard(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override HashSet<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ReduceAmount", 1m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int amount = DynamicVars["ReduceAmount"].IntValue;
        if (amount <= 0)
            return;

        foreach (var power in Owner.Creature.Powers.ToList())
        {
            bool isDebuff = power.Type == PowerType.Debuff || (power.AllowNegative && power.Amount < 0);
            if (!isDebuff)
                continue;

            if (power.StackType == PowerStackType.Single)
            {
                await PowerCmd.Remove(power);
            }
            else if (power.Amount > 0)
            {
                if (power.Amount <= amount)
                    await PowerCmd.Remove(power);
                else
                    await PowerCmd.ModifyAmount(choiceContext, power, -amount, Owner.Creature, this);
            }
            else if (power.Amount < 0)
            {
                if (-power.Amount <= amount)
                    await PowerCmd.Remove(power);
                else
                    await PowerCmd.ModifyAmount(choiceContext, power, amount, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["ReduceAmount"].UpgradeValueBy(1m);
    }
}
