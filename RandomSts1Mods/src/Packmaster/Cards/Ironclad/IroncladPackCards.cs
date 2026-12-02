using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Powers;
using VanillaCards = MegaCrit.Sts2.Core.Models.Cards;

namespace Packmaster.Cards.Ironclad;

// 1. Headbutt — 1E Common Attack: Deal 9 (+3) dmg. Put a card from Discard pile on top of Draw pile.
public sealed class PmHeadbutt : PackmasterCard
{
    public PmHeadbutt() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Headbutt>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (Owner.PlayerCombatState is { } pcs && pcs.DiscardPile.Cards.Count > 0)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
            var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DiscardPile.Cards.ToList(), Owner, prefs)).FirstOrDefault();
            if (chosen is not null)
            {
                await CardPileCmd.Add(chosen, PileType.Draw, CardPilePosition.Top);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 2. Shrug It Off — 1E Common Skill: Gain 8 (+3) Block. Draw 1 card.
public sealed class PmShrugItOff : PackmasterCard
{
    public PmShrugItOff() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.ShrugItOff>().PortraitPath;
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(8m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 3. Thunderclap — 1E Common Attack All: Deal 4 (+3) dmg and apply 1 Vulnerable to ALL enemies.
public sealed class PmThunderclap : PackmasterCard
{
    public PmThunderclap() : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Thunderclap>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4m, ValueProp.Move), new PowerVar<VulnerablePower>(1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        foreach (var e in CombatState.HittableEnemies.ToList())
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, e, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 4. Whirlwind — X-cost Uncommon Attack All: Deal 5 (+3) dmg to ALL enemies X times.
public sealed class PmWhirlwind : PackmasterCard
{
    public PmWhirlwind() : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Whirlwind>().PortraitPath;
    protected override bool HasEnergyCostX => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(5m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        int x = ResolveEnergyXValue();
        if (x > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(x)
                .FromCard(this, cardPlay)
                .TargetingAllOpponents(CombatState)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 5. Battle Trance — 0E Uncommon Skill: Draw 3 (+1) cards. You cannot draw additional cards this turn.
public sealed class PmBattleTrance : PackmasterCard
{
    public PmBattleTrance() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.BattleTrance>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new CardsVar(3)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        await PowerCmd.Apply<NoDrawPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Cards.UpgradeValueBy(1m);
}

// 6. Rampage — 1E Uncommon Attack: Deal 8 dmg. Increase this card's damage by 5 (+3) this combat.
public sealed class PmRampage : PackmasterCard
{
    public PmRampage() : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Rampage>().PortraitPath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar("RampAmt", 5m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        DynamicVars.Damage.BaseValue += DynamicVars["RampAmt"].BaseValue;
    }

    protected override void OnUpgrade() => DynamicVars["RampAmt"].UpgradeValueBy(3m);
}

// 7. Uppercut — 2E Uncommon Attack: Deal 13 dmg. Apply 1 (+1) Weak and 1 (+1) Vulnerable.
public sealed class PmUppercut : PackmasterCard
{
    public PmUppercut() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Uppercut>().PortraitPath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(13m, ValueProp.Move),
        new PowerVar<WeakPower>(1m),
        new PowerVar<VulnerablePower>(1m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, DynamicVars.Weak.BaseValue, Owner.Creature, this);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, DynamicVars.Vulnerable.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Weak.UpgradeValueBy(1m);
        DynamicVars.Vulnerable.UpgradeValueBy(1m);
    }
}

// 8. Inflame — 1E Uncommon Power: Gain 2 (+1) Strength.
public sealed class PmInflame : PackmasterCard
{
    public PmInflame() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Inflame>().PortraitPath;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Strength.UpgradeValueBy(1m);
}

// 9. Barricade — 3 (-1) E Rare Power: Block is not removed at the start of your turn.
public sealed class PmBarricade : PackmasterCard
{
    public PmBarricade() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self) { }
    protected override string? VanillaPortraitOverride => ModelDb.Card<VanillaCards.Barricade>().PortraitPath;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BarricadePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 10. Double Tap — 1E Rare Skill: This turn, your next 1 (+1) Attack(s) are played twice.
public sealed class PmDoubleTap : PackmasterCard
{
    public PmDoubleTap() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("TapCount", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PmDoubleTapPower>(choiceContext, Owner.Creature, DynamicVars["TapCount"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["TapCount"].UpgradeValueBy(1m);
}
