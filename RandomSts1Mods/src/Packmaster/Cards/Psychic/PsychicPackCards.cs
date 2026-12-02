using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Psychic;

// 1. Rule Cancel — 1E Common Skill: Make a card in your hand Occult. Exhaust (removed on upgrade).
public sealed class RuleCancel : PackmasterCard
{
    public RuleCancel() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs)
            return;

        static bool Eligible(CardModel c) => !PackmasterCardModifiers.IsOccult(c);
        if (!pcs.Hand.Cards.Any(Eligible))
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, Eligible, this)).FirstOrDefault();
        if (chosen is not null)
        {
            PackmasterCardModifiers.MarkOccult(chosen);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

// 2. Brainwave — 2E Common Attack (All): Deal 10 (+4) dmg to ALL. Make a random Attack in hand Occult.
public sealed class Brainwave : PackmasterCard
{
    public Brainwave() : base(2, CardType.Attack, CardRarity.Common, TargetType.AllEnemies) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is { } pcs)
        {
            var attacks = pcs.Hand.Cards
                .Where(c => c.Type == CardType.Attack && !PackmasterCardModifiers.IsOccult(c))
                .ToList();
            if (attacks.Count > 0)
            {
                var pick = attacks[Owner.RunState.Rng.CombatCardSelection.NextInt(attacks.Count)];
                PackmasterCardModifiers.MarkOccult(pick);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 3. Telephone Pole — 1E Common Attack: Locking. Deal 15 (+4) dmg. Apply 2 Vulnerable.
public sealed class TelephonePole : PackmasterCard
{
    public TelephonePole() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move),
        new PowerVar<VulnerablePower>(2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        PackmasterCardModifiers.LockCard(this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 4. Gravity — 1E Uncommon Power: Ethereal (removed on upgrade). Whenever you draw a Locked or Unplayable card, draw 1 card.
public sealed class Gravity : PackmasterCard
{
    public Gravity() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<Packmaster.Powers.GravityPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Ethereal);
}

// 5. Repel — 1E Uncommon Attack: Locking. Gain 9 (+2) Block. Deal 9 (+2) dmg. Apply 2 Weak.
public sealed class Repel : PackmasterCard
{
    public Repel() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(9m, ValueProp.Move),
        new DamageVar(9m, ValueProp.Move),
        new PowerVar<WeakPower>(2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        PackmasterCardModifiers.LockCard(this);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}

// 6. One Is Enough — 0E Uncommon Skill: Draw 2 (+1) cards and choose one; you cannot play the others this turn.
public sealed class OneIsEnough : PackmasterCard
{
    public OneIsEnough() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawn = (await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner)).ToList();
        if (drawn.Count <= 1 || CombatState is null)
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var kept = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => drawn.Contains(c), this)).FirstOrDefault();
        int round = CombatState.RoundNumber;
        foreach (var c in drawn)
        {
            if (c != kept)
            {
                PackmasterCardModifiers.MarkUnplayableThisTurn(c, round);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 7. Phantom Step — 2E Uncommon Skill: Gain 14 (+4) Block. Make a card in your Draw pile Occult.
public sealed class PhantomStep : PackmasterCard
{
    public PhantomStep() : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(14m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.PlayerCombatState is not { } pcs || pcs.DrawPile.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DrawPile.Cards.ToList(), Owner, prefs)).FirstOrDefault();
        if (chosen is not null)
        {
            PackmasterCardModifiers.MarkOccult(chosen);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}

// 8. PsychicCurse (Curse) — 0E Rare Skill: Locking. (Retain.) Enemy loses 3 Strength.
public sealed class PsychicCurse : PackmasterCard
{
    public PsychicCurse() : base(0, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("StrLoss", 3m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        PackmasterCardModifiers.LockCard(this);
        await PowerCmd.Apply<StrengthPower>(choiceContext, cardPlay.Target, -DynamicVars["StrLoss"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}

// 9. Malleable Fire — X-cost Rare Attack: Deal 9 (+3) dmg X times. Add a Molded Fire(+) costing X to Draw pile. Exhaust.
public sealed class MalleableFire : PackmasterCard
{
    public MalleableFire() : base(0, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override bool HasEnergyCostX => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int x = ResolveEnergyXValue();
        if (x > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(x)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }

        if (CombatState is not null)
        {
            var molded = CombatState.CreateCard<MoldedFire>(Owner);
            molded.EnergyCost.SetThisCombat(x);
            PackmasterCardModifiers.MarkOccult(molded);
            if (IsUpgraded)
            {
                CardCmd.Upgrade(molded);
            }
            await CardPileCmd.AddGeneratedCardToCombat(molded, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 10. Deep Dream — 1E (0E) Rare Skill: Whenever you play a card this turn, make a random card in hand Occult. Exhaust.
public sealed class DeepDream : PackmasterCard
{
    public DeepDream() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DeepDreamPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// Token: Molded Fire — X-cost Occult Token Attack: Deal 11 (+4) dmg for each Energy more this costs than your current Energy.
[Pool(typeof(TokenCardPool))]
public sealed class MoldedFire : PackmasterCard
{
    private int _prePlayEnergy;

    public MoldedFire() : base(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false)
    {
        PackmasterCardModifiers.MarkOccult(this);
    }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(11m, ValueProp.Move)];

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card == this)
        {
            _prePlayEnergy = Owner.PlayerCombatState?.Energy ?? 0;
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int gap = EnergyCost.GetResolved() - _prePlayEnergy;
        if (gap > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(gap)
                .FromCard(this, cardPlay)
                .Targeting(cardPlay.Target)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}
