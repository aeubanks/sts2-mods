using Packmaster.Powers;
using System.Runtime.CompilerServices;

namespace Packmaster.Cards.Warlock;

public sealed class AranasiBroodmother()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new BlockVar("DrawBlock", 4m, ValueProp.Unpowered)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        if (card == this && location.pileType == PileType.Discard)
        {
            location.pileType = PileType.Draw;
            location.position = CardPilePosition.Random;
        }
        return location;
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card == this && Owner.Creature.IsAlive)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars["DrawBlock"].BaseValue, ValueProp.Unpowered, null);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["DrawBlock"].UpgradeValueBy(1m);
    }
}

public sealed class Doomguard()
    : PackmasterCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(21m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        var candidates = PileType.Hand.GetPile(Owner).Cards.ToList();
        var picks = new List<CardModel>(2);
        for (int i = 0; i < 2 && candidates.Count > 0; i++)
        {
            var chosen = Owner.RunState.Rng.CombatCardSelection.NextItem(candidates);
            if (chosen is null)
                break;
            candidates.Remove(chosen);
            picks.Add(chosen);
        }

        foreach (var chosen in picks)
        {
            if (chosen.Pile?.Type == PileType.Hand)
            {
                await CardCmd.Exhaust(choiceContext, chosen);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(8m);
    }
}

public sealed class HandOfGulDan()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override string PortraitKey => "hand_of_guldan";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
    }

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card == this && Owner.Creature.IsAlive)
        {
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

public sealed class HighPriestessJeklik()
    : PackmasterCard(0, CardType.Skill, CardRarity.Common, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card, bool causedByEthereal)
    {
        if (card != this || !Owner.Creature.IsAlive)
            return;

        CardModel[] copies = [CreateClone(), CreateClone()];
        var targetPile = causedByEthereal ? PileType.Discard : PileType.Hand;
        await CardPileCmd.AddGeneratedCardsToCombat(copies, targetPile, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}

public sealed class Imp()
    : PackmasterCard(-1, CardType.Skill, CardRarity.Token, TargetType.None)
{
    private const decimal BaseDamage = 3m;
    private static readonly ConditionalWeakTable<PlayerCombatState, StrongBox<int>> BonusByPlayer = new();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("ImpDamage", BaseDamage),
        new DynamicVar("Increase", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    private static int GetBonus(PlayerCombatState? pcs) =>
        pcs is not null && BonusByPlayer.TryGetValue(pcs, out var box) ? box.Value : 0;

    private void SyncDamage()
    {
        DynamicVars["ImpDamage"].BaseValue = BaseDamage + GetBonus(Owner?.PlayerCombatState);
    }

    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (card == this)
        {
            SyncDamage();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card != this || !Owner.Creature.IsAlive || CombatState is null || Owner.PlayerCombatState is null)
            return;

        SyncDamage();
        decimal damage = DynamicVars["ImpDamage"].BaseValue;
        var target = Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies);
        if (target is not null)
        {
            await CreatureCmd.Damage(
                choiceContext,
                target,
                damage,
                ValueProp.Unpowered,
                dealer: Owner.Creature,
                cardSource: this,
                cardPlay: null);
        }

        var bonusBox = BonusByPlayer.GetOrCreateValue(Owner.PlayerCombatState);
        bonusBox.Value += DynamicVars["Increase"].IntValue;
        foreach (var imp in Owner.PlayerCombatState.AllCards.OfType<Imp>())
        {
            imp.SyncDamage();
        }

        if (Pile?.Type == PileType.Hand)
        {
            await CardCmd.Exhaust(choiceContext, this);
        }

        if (Owner.Creature.IsAlive)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Increase"].UpgradeValueBy(1m);
    }
}

public sealed class MalchezaarsImp()
    : PackmasterCard(3, CardType.Power, CardRarity.Rare, TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromCard<Imp>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsUpgraded)
        {
            await PowerCmd.Apply<MalchezaarsImpUpgradedPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
        else
        {
            await PowerCmd.Apply<MalchezaarsImpPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }
}

public sealed class RunedMithrilRod()
    : PackmasterCard(-1, CardType.Skill, CardRarity.Rare, TargetType.None)
{
    private bool _pendingTrigger;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Unplayable,
        CardKeyword.Retain
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(15),
        new IntVar("Drawn", 0m)
    ];

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (_pendingTrigger || Pile?.Type != PileType.Hand || card == this || card.Owner != Owner || !Owner.Creature.IsAlive)
            return;

        DynamicVars["Drawn"].BaseValue += 1m;
        if (DynamicVars["Drawn"].IntValue < DynamicVars.Cards.IntValue)
            return;

        if (fromHandDraw)
        {
            _pendingTrigger = true;
            return;
        }

        await TriggerAsync(choiceContext);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (!_pendingTrigger || player != Owner)
            return;

        _pendingTrigger = false;
        if (Pile?.Type == PileType.Hand && Owner.Creature.IsAlive)
        {
            await TriggerAsync(choiceContext);
        }
    }

    private async Task TriggerAsync(PlayerChoiceContext choiceContext)
    {
        foreach (var handCard in PileType.Hand.GetPile(Owner).Cards)
        {
            if (handCard != this
                && !handCard.EnergyCost.CostsX
                && handCard.EnergyCost.GetWithModifiers(CostModifiers.All) > 0)
            {
                handCard.EnergyCost.AddThisTurn(-1, reduceOnly: true);
            }
        }

        DynamicVars["Drawn"].BaseValue = 0m;
        await CardCmd.Discard(choiceContext, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(-5m);
    }
}

public sealed class SeedsOfDestruction()
    : PackmasterCard(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("DrawImps", 3m),
        new IntVar("DiscardImps", 4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Imp>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawOption = CombatState!.CreateCard<SeedsDrawOption>(Owner);
        var discardOption = CombatState.CreateCard<SeedsDiscardOption>(Owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(drawOption);
            CardCmd.Upgrade(discardOption);
        }

        var chosen = await CardSelectCmd.FromChooseACardScreen(
            choiceContext,
            [drawOption, discardOption],
            Owner,
            canSkip: false);

        if (chosen is SeedsDrawOption)
        {
            var imps = Enumerable.Range(0, DynamicVars["DrawImps"].IntValue)
                .Select(_ => CombatState.CreateCard<Imp>(Owner))
                .ToList();
            await CardPileCmd.AddGeneratedCardsToCombat(imps, PileType.Draw, Owner, CardPilePosition.Random);
        }
        else if (chosen is SeedsDiscardOption)
        {
            var imps = Enumerable.Range(0, DynamicVars["DiscardImps"].IntValue)
                .Select(_ => CombatState.CreateCard<Imp>(Owner))
                .ToList();
            await CardPileCmd.AddGeneratedCardsToCombat(imps, PileType.Discard, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["DrawImps"].UpgradeValueBy(1m);
        DynamicVars["DiscardImps"].UpgradeValueBy(1m);
    }
}

public sealed class SeedsDrawOption()
    : PackmasterCard(-1, CardType.Skill, CardRarity.Token, TargetType.None, showInCardLibrary: false)
{
    protected override string PortraitKey => "seeds_of_destruction";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Imps", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Imp>()
    ];

    protected override void OnUpgrade()
    {
        DynamicVars["Imps"].UpgradeValueBy(1m);
    }
}

public sealed class SeedsDiscardOption()
    : PackmasterCard(-1, CardType.Skill, CardRarity.Token, TargetType.None, showInCardLibrary: false)
{
    protected override string PortraitKey => "seeds_of_destruction";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Imps", 4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Imp>()
    ];

    protected override void OnUpgrade()
    {
        DynamicVars["Imps"].UpgradeValueBy(1m);
    }
}

public sealed class SoulShear()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Imp>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var imp = CombatState!.CreateCard<Imp>(Owner);
        await CardPileCmd.AddGeneratedCardToCombat(imp, PileType.Draw, Owner, CardPilePosition.Random);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}

public sealed class Soulfire()
    : PackmasterCard(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (IsUpgraded)
        {
            var chosen = (await CardSelectCmd.FromHand(
                choiceContext,
                Owner,
                new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1),
                null,
                this)).FirstOrDefault();
            if (chosen is not null)
            {
                await CardCmd.Exhaust(choiceContext, chosen);
            }
            return;
        }

        var randomCard = Owner.RunState.Rng.CombatCardSelection.NextItem(PileType.Hand.GetPile(Owner).Cards);
        if (randomCard is not null)
        {
            await CardCmd.Exhaust(choiceContext, randomCard);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

public sealed class TheSoularium()
    : PackmasterCard(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawn = await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        foreach (var card in drawn)
        {
            if (card.Pile?.Type == PileType.Hand)
            {
                CardCmd.ApplyKeyword(card, CardKeyword.Ethereal);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
