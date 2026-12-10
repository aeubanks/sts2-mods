using MegaCrit.Sts2.Core.Factories;
using Packmaster.Packs;
using Packmaster.Powers;

namespace Packmaster.Cards.CoreSet;

public sealed class BackpackSmack()
    : PackmasterCard(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override bool HasEnergyCostX => true;
    protected override bool ShouldGlowGoldInternal => HasSynergy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool synergy = HasSynergy;
        int x = ResolveEnergyXValue();
        if (x <= 0)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(x)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_heavy_blunt")
            .Execute(choiceContext);

        if (synergy && cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, x, Owner.Creature, this);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, x, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class BoosterTutor()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PackHelper.FetchDistinctFromDrawAsync(Owner, DynamicVars.Cards.IntValue, PackRegistry.GetForCard);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class DestinyDraw()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var activeIds = PackRunState.GetActivePackIds(Owner);
        var eligibleCards = CardFactory.FilterForCombat(PackHelper.GetSortedPackmasterCards())
            .Where(c => c is not DestinyDraw);

        var eligibleByPack = eligibleCards
            .Select(c => (Card: c, Pack: PackRegistry.GetForCard(c)))
            .Where(x => x.Pack is not null && (activeIds is null || activeIds.Contains(x.Pack.Id)))
            .GroupBy(x => x.Pack!)
            .OrderBy(g => g.Key.Id, StringComparer.Ordinal)
            .Select(g => g.Select(x => x.Card).OrderBy(c => c.Id.Entry, StringComparer.Ordinal).ToList())
            .ToList();

        if (eligibleByPack.Count == 0)
            return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var chosenCanonicals = new List<CardModel>();

        // Pick 1 random card from up to 3 distinct active packs.
        var packBuckets = eligibleByPack.ToList();
        int distinctPackPicks = Math.Min(3, packBuckets.Count);
        for (int i = 0; i < distinctPackPicks; i++)
        {
            int bucketIdx = rng.NextInt(packBuckets.Count);
            var bucket = packBuckets[bucketIdx];
            packBuckets.RemoveAt(bucketIdx);
            chosenCanonicals.Add(bucket[rng.NextInt(bucket.Count)]);
        }

        // If fewer than 3 packs are active, fill remaining slots with distinct cards from eligible packs.
        if (chosenCanonicals.Count < 3)
        {
            var remaining = eligibleByPack
                .SelectMany(b => b)
                .Where(c => !chosenCanonicals.Contains(c))
                .ToList();

            while (chosenCanonicals.Count < 3 && remaining.Count > 0)
            {
                int idx = rng.NextInt(remaining.Count);
                chosenCanonicals.Add(remaining[idx]);
                remaining.RemoveAt(idx);
            }
        }

        var choices = chosenCanonicals.Select(c => CombatState!.CreateCard(c, Owner)).ToList();
        var picked = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        if (picked is not null)
        {
            if (!picked.EnergyCost.CostsX && picked.EnergyCost.Canonical >= 0)
                picked.SetToFreeThisTurn();

            await CardPileCmd.AddGeneratedCardToCombat(picked, PileType.Hand, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}

public sealed class Flick()
    : PackmasterCard(0, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var hand = PileType.Hand.GetPile(Owner);
        if (hand.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 1);
        var selected = (await CardSelectCmd.FromHandForDiscard(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        if (selected is null)
            return;

        int extraHits = selected.EnergyCost.CostsX
            ? Owner.PlayerCombatState!.Energy
            : Math.Max(0, selected.EnergyCost.GetWithModifiers(CostModifiers.All));

        await CardCmd.Discard(choiceContext, selected);

        if (extraHits > 0 && cardPlay.Target.IsAlive)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(extraHits)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class MayhemForm()
    : PackmasterCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1),
        new CardsVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<MayhemFormPower>(choiceContext, Owner.Creature, DynamicVars.Energy.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}

public sealed class RippedPecs()
    : PackmasterCard(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    protected override bool ShouldGlowGoldInternal => HasSynergy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal amount = HasSynergy ? DynamicVars.Strength.BaseValue : 1m;
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Strength.UpgradeValueBy(1m);
    }
}

public sealed class Showoff()
    : PackmasterCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(13m, ValueProp.Move),
        new CardsVar(2)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, Owner.Creature, DynamicVars.Cards.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(4m);
    }
}

public sealed class Sideboard()
    : PackmasterCard(1, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        var discardPile = PileType.Discard.GetPile(Owner);
        if (discardPile.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(SelectionScreenPrompt, 1);
        var chosen = (await CardSelectCmd.FromCombatPile(choiceContext, discardPile, Owner, prefs)).FirstOrDefault();
        if (chosen is not null)
        {
            await CardPileCmd.Add(chosen, PileType.Draw, CardPilePosition.Top);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}

public sealed class SmithingHammer()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new IntVar("Hits", 2m),
        new CardsVar(2)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(DynamicVars["Hits"].IntValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        var upgradable = PileType.Hand.GetPile(Owner).Cards
            .Where(c => c.IsUpgradable)
            .ToList();

        var rng = Owner.RunState.Rng.CombatCardSelection;
        int upgrades = DynamicVars.Cards.IntValue;
        for (int i = 0; i < upgrades && upgradable.Count > 0; i++)
        {
            int idx = rng.NextInt(upgradable.Count);
            var card = upgradable[idx];
            upgradable.RemoveAt(idx);
            CardCmd.Upgrade(card);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Hits"].UpgradeValueBy(1m);
    }
}

public sealed class Synergize()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
{
    protected override bool ShouldGlowGoldInternal => HasSynergy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move),
        new BlockVar(7m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool synergy = HasSynergy;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState!)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (synergy)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
