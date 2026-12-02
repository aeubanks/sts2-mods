using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Transmutation;

// 1. Glacial Synthesis — 1E Common Skill: Gain 7 Block. Transmute 1 (+1, up to 2) card(s) in hand.
public sealed class GlacialSynthesis : PackmasterCard
{
    public GlacialSynthesis() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        int max = Math.Min(DynamicVars.Cards.IntValue, pcs.Hand.Cards.Count);
        int min = IsUpgraded ? 0 : 1;
        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), min, max);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).ToList();
        foreach (var c in chosen)
        {
            await TransmuteHelper.TransmuteCardAsync(choiceContext, Owner, c, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 2. Searing Synthesis — 1E Common Attack: Deal 9 dmg. Transmute 1 (+1, up to 2) card(s) in hand.
public sealed class SearingSynthesis : PackmasterCard
{
    public SearingSynthesis() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        int max = Math.Min(DynamicVars.Cards.IntValue, pcs.Hand.Cards.Count);
        int min = IsUpgraded ? 0 : 1;
        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), min, max);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).ToList();
        foreach (var c in chosen)
        {
            await TransmuteHelper.TransmuteCardAsync(choiceContext, Owner, c, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 3. Viscous Shell — 1E Common Skill: Mutable: Gain 7 (+3) Block. Transmute this card.
public sealed class ViscousShell : PackmasterCard, ITransmutableCard
{
    public ViscousShell() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(7m, ValueProp.Move)];

    public void PopulateMutableEffects(CardModState targetState) =>
        targetState.MutableBlock += DynamicVars.Block.IntValue;

    public Task OnTransmutedAsync(PlayerChoiceContext choiceContext, Player player, CardModel newCard) => Task.CompletedTask;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this)
        {
            await TransmuteHelper.TransmuteCardAsync(choiceContext, Owner, this, PileType.Discard, removeOld: true);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 4. Crystal Lattice — 0E Uncommon Skill: Transmute a card in hand. Add 2 (+1) additional copies of the new card to hand. Exhaust.
public sealed class CrystalLattice : PackmasterCard
{
    public CrystalLattice() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null || Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        if (chosen is null)
            return;

        var newCard = await TransmuteHelper.TransmuteCardAsync(choiceContext, Owner, chosen, PileType.Hand);
        if (newCard is not null)
        {
            for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
            {
                var copy = CombatState.CloneCard(newCard);
                PackmasterCardModifiers.CopyModifiers(newCard, copy);
                await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Hand, Owner);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 5. Crystal Resonance — 2E (1E) Uncommon Power: Whenever you Transmute, gain 1 Strength.
public sealed class CrystalResonance : PackmasterCard
{
    public CrystalResonance() : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("StrGain", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<CrystalResonancePower>(choiceContext, Owner.Creature, DynamicVars["StrGain"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 6. Dimensional Icicles — 1E Uncommon Attack: Deal 3 dmg (2 + Block modifiers, +1 on upgrade) times!
public sealed class DimensionalIcicles : PackmasterCard
{
    public DimensionalIcicles() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new BlockVar(2m, ValueProp.Move),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int hits = Math.Max(1, (int)DynamicVars.Block.PreviewValue);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(1m);
}

// 7. Drench — 1E Uncommon Attack: Mutable: Gain 5 (+2) Block. Mutable: Deal 6 (+2) dmg.
public sealed class Drench : PackmasterCard, ITransmutableCard
{
    public Drench() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new DamageVar(6m, ValueProp.Move),
    ];

    public void PopulateMutableEffects(CardModState targetState)
    {
        targetState.MutableBlock += DynamicVars.Block.IntValue;
        targetState.MutableDamage += DynamicVars.Damage.IntValue;
    }

    public Task OnTransmutedAsync(PlayerChoiceContext choiceContext, Player player, CardModel newCard) => Task.CompletedTask;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

// 8. Frozen Capsule — 1E Rare Attack: Mutable: Deal 8 dmg. Mutable: When Transmuted, draw 1 (+1) card(s).
public sealed class FrozenCapsule : PackmasterCard, ITransmutableCard
{
    public FrozenCapsule() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new CardsVar(1),
    ];

    public void PopulateMutableEffects(CardModState targetState)
    {
        targetState.MutableDamage += DynamicVars.Damage.IntValue;
        targetState.MutableDrawOnTransmute += DynamicVars.Cards.IntValue;
    }

    public async Task OnTransmutedAsync(PlayerChoiceContext choiceContext, Player player, CardModel newCard)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, player);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 9. Ghostly Mist — 0E Rare Skill: (Innate.) Mutable: Free to play. Mutable: Transmute this card (into Draw pile).
public sealed class GhostlyMist : PackmasterCard, ITransmutableCard
{
    public GhostlyMist() : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public void PopulateMutableEffects(CardModState targetState)
    {
        targetState.MutableFreeToPlay = true;
        targetState.MutableTransmuteSelf = true;
    }

    public Task OnTransmutedAsync(PlayerChoiceContext choiceContext, Player player, CardModel newCard) => Task.CompletedTask;

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this)
        {
            await TransmuteHelper.TransmuteCardAsync(choiceContext, Owner, this, PileType.Draw, removeOld: true);
        }
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

// 10. Amalgamate Waters — 2E Rare Skill: Draw 1 (+1) Mutable card(s). Absorb Mutable effects from any number of cards in hand onto this, then Transmute them.
public sealed class AmalgamateWaters : PackmasterCard
{
    public AmalgamateWaters() : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        // Draw Mutable cards from Draw (or Discard) pile.
        int want = DynamicVars.Cards.IntValue;
        var found = pcs.DrawPile.Cards.Where(TransmuteHelper.IsMutable).Take(want).ToList();
        if (found.Count < want)
        {
            found.AddRange(pcs.DiscardPile.Cards.Where(TransmuteHelper.IsMutable).Take(want - found.Count));
        }
        foreach (var c in found)
        {
            await CardPileCmd.Add(c, PileType.Hand);
        }

        if (pcs.Hand.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 0, pcs.Hand.Cards.Count);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).ToList();
        foreach (var c in chosen)
        {
            TransmuteHelper.CopyMutableEffectsTo(c, this);
            await TransmuteHelper.TransmuteCardAsync(choiceContext, Owner, c, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}
