using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.MadScience;

// 1. Sharpen (Honing Strike) — 1E Common Attack (Strike): Deal 8 (+2) dmg. Modify a random Attack in hand: +5 (+1) dmg.
public sealed class Sharpen : PackmasterCard
{
    public Sharpen() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar("DamageMod", 5m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var candidates = pcs.Hand.Cards
            .Where(c => c.Type == CardType.Attack && !PackmasterCardModifiers.IsModified(c) && c.DynamicVars.ContainsKey("Damage"))
            .ToList();

        if (candidates.Count > 0)
        {
            var chosen = candidates[Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count)];
            chosen.DynamicVars.Damage.BaseValue += DynamicVars["DamageMod"].BaseValue;
            PackmasterCardModifiers.MarkModified(chosen);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["DamageMod"].UpgradeValueBy(1m);
    }
}

// 2. Fortify — 1E Common Skill: Gain 7 (+3) Block. Modify a random Block card in hand: +4 Block.
public sealed class Fortify : PackmasterCard
{
    public Fortify() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move),
        new DynamicVar("BlockMod", 4m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var candidates = pcs.Hand.Cards
            .Where(c => c.GainsBlock && !PackmasterCardModifiers.IsModified(c) && c.DynamicVars.ContainsKey("Block"))
            .ToList();

        if (candidates.Count > 0)
        {
            var chosen = candidates[Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count)];
            chosen.DynamicVars.Block.BaseValue += DynamicVars["BlockMod"].BaseValue;
            PackmasterCardModifiers.MarkModified(chosen);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 3. Winterize — 2E Common Skill: Channel 3 Frost. Modify 2 (+1) random cards in Draw pile: "Channel 1 Frost". Exhaust.
public sealed class Winterize : PackmasterCard
{
    public Winterize() : base(2, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        for (int i = 0; i < 3; i++)
        {
            await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
        }

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var candidates = pcs.DrawPile.Cards.Where(c => !PackmasterCardModifiers.IsModified(c)).ToList();
        var rng = Owner.RunState.Rng.CombatCardSelection;
        int count = Math.Min(DynamicVars.Cards.IntValue, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = rng.NextInt(candidates.Count);
            var target = candidates[idx];
            candidates.RemoveAt(idx);
            var st = PackmasterCardModifiers.GetOrCreate(target);
            st.IsModified = true;
            st.ChannelFrostOnPlay += 1;
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 4. Discombobulate — 1E Uncommon Attack (All): Deal 7 (+3) dmg to ALL enemies. If a Modified card is in hand, deal it twice.
public sealed class Discombobulate : PackmasterCard
{
    public Discombobulate() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }

    private bool HasModifiedInHand =>
        Owner?.PlayerCombatState?.Hand.Cards.Any(PackmasterCardModifiers.IsModified) == true;

    protected override bool ShouldGlowGoldInternal => HasModifiedInHand;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(7m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        int hits = HasModifiedInHand ? 2 : 1;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(hits)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 5. Enhance — 2E Uncommon Attack: Deal 14 (+3) dmg. Modify a card in hand: "Gain 6 (+2) Block".
public sealed class Enhance : PackmasterCard
{
    public Enhance() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(14m, ValueProp.Move),
        new DynamicVar("BlockMod", 6m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        static bool Eligible(CardModel c) =>
            !PackmasterCardModifiers.IsModified(c) && !c.Keywords.Contains(CardKeyword.Unplayable);

        if (!pcs.Hand.Cards.Any(Eligible))
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, Eligible, this)).FirstOrDefault();
        if (chosen is not null)
        {
            var st = PackmasterCardModifiers.GetOrCreate(chosen);
            st.IsModified = true;
            st.BonusBlockOnPlay += DynamicVars["BlockMod"].IntValue;
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
        DynamicVars["BlockMod"].UpgradeValueBy(2m);
    }
}

// 6. Expand — 1E (0E) Uncommon Skill: Modify a card in hand: "Costs +1E and Play again." Exhaust.
public sealed class Expand : PackmasterCard
{
    public Expand() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        static bool Eligible(CardModel c) => !PackmasterCardModifiers.IsModified(c);
        if (!pcs.Hand.Cards.Any(Eligible))
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, Eligible, this)).FirstOrDefault();
        if (chosen is not null)
        {
            chosen.EnergyCost.AddThisCombat(1);
            var st = PackmasterCardModifiers.GetOrCreate(chosen);
            st.IsModified = true;
            st.ExtraPlayCount += 1;
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 7. Improve — 1E Uncommon Skill: Draw 2 cards. Modify a random (chosen if+) card in hand: "Draw 1 card". Exhaust.
public sealed class Improve : PackmasterCard
{
    public Improve() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        static bool Eligible(CardModel c) =>
            !PackmasterCardModifiers.IsModified(c) && !c.Keywords.Contains(CardKeyword.Unplayable);

        var candidates = pcs.Hand.Cards.Where(Eligible).ToList();
        if (candidates.Count == 0)
            return;

        CardModel? chosen;
        if (IsUpgraded)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
            chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, Eligible, this)).FirstOrDefault();
        }
        else
        {
            chosen = candidates[Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count)];
        }

        if (chosen is not null)
        {
            var st = PackmasterCardModifiers.GetOrCreate(chosen);
            st.IsModified = true;
            st.DrawCardsOnPlay += 1;
        }
    }

    protected override void OnUpgrade() { }
}

// 8. Attach — 1E (0E) Rare Skill: Absorb a non-Power in hand into a discarded card; Modify it: "Play the Absorbed card". Exhaust.
public sealed class Attach : PackmasterCard
{
    public Attach() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        static bool HandEligible(CardModel c) =>
            !PackmasterCardModifiers.IsModified(c) && !c.Keywords.Contains(CardKeyword.Unplayable) && c.Type != CardType.Power;
        static bool DiscardEligible(CardModel c) =>
            !PackmasterCardModifiers.IsModified(c) && !c.Keywords.Contains(CardKeyword.Unplayable);

        var handCands = pcs.Hand.Cards.Where(HandEligible).ToList();
        var discardCands = pcs.DiscardPile.Cards.Where(DiscardEligible).ToList();
        if (handCands.Count == 0 || discardCands.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var toAbsorb = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, HandEligible, this)).FirstOrDefault();
        if (toAbsorb is null)
            return;

        await CardCmd.Exhaust(choiceContext, toAbsorb);
        var host = (await CardSelectCmd.FromSimpleGrid(choiceContext, discardCands, Owner, prefs)).FirstOrDefault();
        if (host is not null)
        {
            var st = PackmasterCardModifiers.GetOrCreate(host);
            st.IsModified = true;
            st.AbsorbedCard = toAbsorb;
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 9. Cheapen — 1E Rare Skill: Modify a random (chosen if+) card in Draw pile: "Costs 0". Amplify [1E]: Don't Exhaust.
public sealed class Cheapen : PackmasterCard
{
    private bool _exhaustThisPlay;

    public Cheapen() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override bool ShouldGlowGoldInternal =>
        AmplifyHelper.CanAmplify(Owner, EnergyCost.GetResolved(), 1);

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool amplified = await AmplifyHelper.TryPayAmplifyAsync(Owner, 1);
        _exhaustThisPlay = !amplified;

        if (Owner.PlayerCombatState is not { } pcs)
            return;

        var candidates = pcs.DrawPile.Cards
            .Where(c => !PackmasterCardModifiers.IsModified(c) && c.EnergyCost.GetResolved() > 0)
            .ToList();

        if (candidates.Count == 0)
            return;

        CardModel? chosen;
        if (IsUpgraded)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
            chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, candidates, Owner, prefs)).FirstOrDefault();
        }
        else
        {
            chosen = candidates[Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count)];
        }

        if (chosen is not null)
        {
            chosen.EnergyCost.SetThisCombat(0);
            PackmasterCardModifiers.MarkModified(chosen);
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this && _exhaustThisPlay)
        {
            _exhaustThisPlay = false;
            await CardCmd.Exhaust(choiceContext, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 10. Piratify — 2E Rare Power: Start of turn, Modify a random card in hand: "Gain a Cannonball(+)".
public sealed class Piratify : PackmasterCard
{
    public Piratify() : base(2, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsUpgraded)
        {
            await PowerCmd.Apply<PiratifyPowerUpp>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
        else
        {
            await PowerCmd.Apply<PiratifyPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() { }
}
