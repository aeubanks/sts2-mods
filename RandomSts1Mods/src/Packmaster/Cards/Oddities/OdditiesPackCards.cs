using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Packs;
using Packmaster.Powers;

namespace Packmaster.Cards.Oddities;

// 1. Auto Battler — 1E Rare Power: Gain 5 (+1) Strength, 5 (+1) Dexterity, 2 (+1) Focus. Auto-play cards.
public sealed class AutoBattler : PackmasterCard
{
    public AutoBattler() : base(1, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("StatGain", 5m),
        new PowerVar<FocusPower>(2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal stat = DynamicVars["StatGain"].BaseValue;
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, stat, Owner.Creature, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, stat, Owner.Creature, this);
        await PowerCmd.Apply<FocusPower>(choiceContext, Owner.Creature, DynamicVars["FocusPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<AutoBattlerPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["StatGain"].UpgradeValueBy(1m);
        DynamicVars["FocusPower"].UpgradeValueBy(1m);
    }
}

// 2. Beacon — 0E Common Skill: (Retain.) Choose 1 card in hand: Upgrade it and give it Retain.
public sealed class Beacon : PackmasterCard
{
    public Beacon() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || pcs.Hand.Cards.Count == 0)
            return;

        var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
        var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        if (chosen is not null)
        {
            if (chosen.IsUpgradable)
            {
                CardCmd.Upgrade(chosen);
            }
            chosen.AddKeyword(CardKeyword.Retain);
        }
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Retain);
}

// 3. This Isn't Even My... (FinalForm) — 3E Rare Power: Ethereal. Exhaust 1 random (chosen) card; next 5 turns play & Exhaust a copy.
public sealed class FinalForm : PackmasterCard
{
    public FinalForm() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is not { } pcs || CombatState is null)
            return;

        var candidates = pcs.Hand.Cards.Where(c => c != this).ToList();
        if (candidates.Count == 0)
            return;

        CardModel? picked;
        if (IsUpgraded)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
            picked = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, null, this)).FirstOrDefault();
        }
        else
        {
            picked = candidates[Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count)];
        }

        if (picked is not null)
        {
            var stored = CombatState.CloneCard(picked);
            await CardCmd.Exhaust(choiceContext, picked);
            await PowerCmd.Apply<FinalFormPower>(choiceContext, Owner.Creature, 5m, Owner.Creature, this);
            Owner.Creature.GetPower<FinalFormPower>()?.StoreCard(stored);
        }
    }

    protected override void OnUpgrade() { }
}

// 4. Let's Draft! — 1E Common Attack: Deal 9 (+3) dmg. Choose 1 of 3 random cards to shuffle into Draw pile.
public sealed class LetsDraft : PackmasterCard
{
    public LetsDraft() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (CombatState is null)
            return;

        var allTypes = PackRegistry.AllPacks.SelectMany(p => p.CardTypes).Distinct().ToList();
        var options = new List<CardModel>();
        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var seen = new HashSet<Type>();
        for (int i = 0; i < 20 && options.Count < 3 && allTypes.Count > 0; i++)
        {
            var t = allTypes[rng.NextInt(allTypes.Count)];
            if (!seen.Add(t))
                continue;
            var template = ModelDb.AllCards.FirstOrDefault(c => c.GetType() == t);
            if (template is not null)
                options.Add(CombatState.CreateCard(template, Owner));
        }

        if (options.Count == 0)
            return;

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, options, Owner, canSkip: false);
        if (chosen is not null)
        {
            await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 5. Let's Play 8 Ball! — 1E Uncommon Power: Shuffle an 8 Ball (9 Ball+) into your Draw pile.
public sealed class LetsPlay8Ball : PackmasterCard
{
    public LetsPlay8Ball() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var ball = CombatState.CreateCard<EightBall>(Owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(ball);
        }
        await CardPileCmd.AddGeneratedCardToCombat(ball, PileType.Draw, Owner, CardPilePosition.Random);
    }

    protected override void OnUpgrade() { }
}

// 6. Midnight Strike — 1E Rare Attack: Deal 12 (+4) dmg. If 12th card played this combat, deal 36 (+12) dmg instead.
public sealed class MidnightStrike : PackmasterCard
{
    public MidnightStrike() : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        new DynamicVar("MidnightDmg", 36m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        int playedBefore = CombatManager.Instance.History.CardPlaysFinished
            .Count(e => e.CardPlay.Card.Owner == Owner);
        decimal dmg = (playedBefore + 1) == 12
            ? DynamicVars["MidnightDmg"].BaseValue
            : DynamicVars.Damage.BaseValue;

        await DamageCmd.Attack(dmg)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
        DynamicVars["MidnightDmg"].UpgradeValueBy(12m);
    }
}

// 7. Shining Style — 1E Uncommon Power: Gain 1 Strength and 1 Dexterity. Startup: Gain 8 (+4) Gold.
public sealed class ShiningStyle : PackmasterCard
{
    private bool _startupDone;

    public ShiningStyle() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("GoldGain", 8m)];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (!_startupDone && player == Owner && CombatState is { RoundNumber: 1 })
        {
            _startupDone = true;
            await PlayerCmd.GainGold(DynamicVars["GoldGain"].BaseValue, Owner);
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["GoldGain"].UpgradeValueBy(4m);
}

// 8. Sleeve Up — 1E Uncommon Skill: Draw 3 (+1) cards. Give a drawn card Retain this combat.
public sealed class SleeveUp : PackmasterCard
{
    public SleeveUp() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawn = (await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner)).ToList();
        if (drawn.Count > 0)
        {
            drawn[0].AddKeyword(CardKeyword.Retain);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 9. Style Points — 1E Uncommon Skill: Gain 8 (+3) Block. Remove your Weak. Add a random card from one of your active Packs to hand.
public sealed class StylePoints : PackmasterCard
{
    public StylePoints() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.GetPower<WeakPower>() is { } weak)
        {
            await PowerCmd.Remove(weak);
        }

        if (CombatState is not null)
        {
            var packs = PackRunState.GetActivePackDefinitions(Owner);
            var cardTypes = (packs.Count > 0 ? packs : PackRegistry.AllPacks)
                .SelectMany(p => p.CardTypes)
                .Distinct()
                .ToList();
            if (cardTypes.Count > 0)
            {
                var pickType = cardTypes[Owner.RunState.Rng.CombatCardGeneration.NextInt(cardTypes.Count)];
                var template = ModelDb.AllCards.FirstOrDefault(c => c.GetType() == pickType);
                if (template is not null)
                {
                    var generated = CombatState.CreateCard(template, Owner);
                    await CardPileCmd.AddGeneratedCardToCombat(generated, PileType.Hand, Owner);
                }
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 10. Za Hando — 1E Uncommon Attack: Deal 14 (+4) dmg. Exhaust the middle card(s) of your hand.
public sealed class ZaHando : PackmasterCard
{
    public ZaHando() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(14m, ValueProp.Move)];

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

        var hand = pcs.Hand.Cards.Where(c => c != this).ToList();
        if (hand.Count == 0)
            return;

        var toExhaust = new List<CardModel>();
        if (hand.Count % 2 == 0)
        {
            toExhaust.Add(hand[hand.Count / 2 - 1]);
            toExhaust.Add(hand[hand.Count / 2]);
        }
        else
        {
            toExhaust.Add(hand[hand.Count / 2]);
        }

        foreach (var c in toExhaust)
        {
            await CardCmd.Exhaust(choiceContext, c);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// Token: 8 Ball (9 Ball+) — 1E Token Attack: Deal 21 (+6) dmg.
[Pool(typeof(TokenCardPool))]
public sealed class EightBall : PackmasterCard
{
    public EightBall() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(21m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(6m);
}
