using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.MonsterHunter;

// ============================================================================
// Main 10 Monster Hunter Pack Cards
// ============================================================================

// 1. Carving Knife — 1E Common Attack: Deal 6 (+3) dmg. If Fatal on Elite/Boss, gain its weapon/armor and remove this from Deck. Exhaust.
public sealed class CarvingKnife : PackmasterCard
{
    private static readonly Func<ICombatState, MegaCrit.Sts2.Core.Entities.Players.Player, CardModel>[] BossWeaponFactories =
    [
        (cs, p) => cs.CreateCard<SkullClub>(p),
        (cs, p) => cs.CreateCard<CoreBlaster>(p),
        (cs, p) => cs.CreateCard<ShellPauldrons>(p),
        (cs, p) => cs.CreateCard<GuardianShield>(p),
        (cs, p) => cs.CreateCard<InfernoDaggers>(p),
        (cs, p) => cs.CreateCard<SlimeHammer>(p),
        (cs, p) => cs.CreateCard<StabManual>(p),
        (cs, p) => cs.CreateCard<SlaverWhip>(p),
        (cs, p) => cs.CreateCard<GremlinLance>(p),
        (cs, p) => cs.CreateCard<ChampMail>(p),
        (cs, p) => cs.CreateCard<CursedBow>(p),
        (cs, p) => cs.CreateCard<HyperBlaster>(p),
        (cs, p) => cs.CreateCard<EphemeralShroud>(p),
        (cs, p) => cs.CreateCard<StoneHelm>(p),
        (cs, p) => cs.CreateCard<TimepieceTiara>(p),
        (cs, p) => cs.CreateCard<AwakenedRitualDagger>(p),
        (cs, p) => cs.CreateCard<DonuAmulet>(p),
        (cs, p) => cs.CreateCard<DecaAmulet>(p),
        (cs, p) => cs.CreateCard<SpireShield>(p),
        (cs, p) => cs.CreateCard<SpireSpear>(p),
        (cs, p) => cs.CreateCard<SerpentineDagger>(p),
        (cs, p) => cs.CreateCard<CorruptedBlade>(p),
    ];

    public CarvingKnife() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    public override bool CanBeGeneratedInCombat => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    public static CardModel CreateWeaponForMonster(ICombatState combatState, MegaCrit.Sts2.Core.Entities.Players.Player owner, Creature enemy)
    {
        string id = enemy.Monster?.Id.Entry ?? enemy.Name ?? "ELITE";
        int hash = 0;
        foreach (char ch in id)
        {
            hash = unchecked(hash * 31 + ch);
        }
        int idx = Math.Abs(hash) % BossWeaponFactories.Length;
        return BossWeaponFactories[idx](combatState, owner);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var target = cardPlay.Target;
        bool shouldTriggerFatal = target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (shouldTriggerFatal
            && attack.Results.SelectMany(r => r).Any(r => r.WasTargetKilled)
            && CombatState is not null
            && MonsterHunterHelper.IsEliteOrBossCombat(CombatState))
        {
            var weapon = CreateWeaponForMonster(CombatState, Owner, target);
            var deckWeapon = Owner.RunState.CreateCard(weapon.CanonicalInstance, Owner);
            await CardPileCmd.Add(deckWeapon, PileType.Deck);

            var deckKnife = Owner.Deck.Cards.FirstOrDefault(c => c is CarvingKnife);
            if (deckKnife is not null)
            {
                await CardPileCmd.RemoveFromDeck(deckKnife);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

// 2. Hunting Strike — 1E Common Attack: Deal 6 (+4) dmg (2x vs Elite/Boss). Draw 1 card.
public sealed class HuntingStrike : PackmasterCard
{
    public HuntingStrike() : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move)];

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (cardSource == this && MonsterHunterHelper.IsEliteOrBossCombat(CombatState))
        {
            return 2m;
        }
        return 1m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

// 3. Track (MhFocus) — 1E Common Skill: Gain 6 (+2) Block. Apply 3 (+1) Hunted.
public sealed class MhFocus : PackmasterCard
{
    public MhFocus() : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("HuntedAmt", 3m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is not null)
        {
            await MonsterHunterHelper.ApplyHuntedAsync(
                choiceContext, CombatState, cardPlay.Target, Owner.Creature, this, (int)DynamicVars["HuntedAmt"].BaseValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["HuntedAmt"].UpgradeValueBy(1m);
    }
}

// 4. Greatsword — 3E Uncommon Attack: Retain. Deal 28 (+8) dmg. End of turn while Retained: +8 dmg per unspent Energy.
public sealed class Greatsword : PackmasterCard
{
    public Greatsword() : base(3, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(28m, ValueProp.Move)];

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && Pile?.Type == PileType.Hand && Owner.PlayerCombatState is { Energy: > 0 } pcs)
        {
            DynamicVars.Damage.BaseValue += pcs.Energy * 8m;
        }
        return Task.CompletedTask;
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

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(8m);
}

// 5. Hunting Contract — 0E Uncommon Skill: Innate. Apply 5 (+2) Hunted. Exhaust.
public sealed class HuntingContract : PackmasterCard
{
    public HuntingContract() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Innate, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("HuntedAmt", 5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (CombatState is not null)
        {
            await MonsterHunterHelper.ApplyHuntedAsync(
                choiceContext, CombatState, cardPlay.Target, Owner.Creature, this, (int)DynamicVars["HuntedAmt"].BaseValue);
        }
    }

    protected override void OnUpgrade() => DynamicVars["HuntedAmt"].UpgradeValueBy(2m);
}

// 6. Hunter's Instincts — 0E Uncommon Skill: Gain 4 (+2) Block (2x if facing Elite or Boss).
public sealed class HuntingInstincts : PackmasterCard
{
    public HuntingInstincts() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(4m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal amt = DynamicVars.Block.BaseValue * (MonsterHunterHelper.IsEliteOrBossCombat(CombatState) ? 2m : 1m);
        await CreatureCmd.GainBlock(Owner.Creature, amt, ValueProp.Move, cardPlay);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(2m);
}

// 7. Perfect Dodge — 1E Uncommon Skill: Gain 7 (+3) Block. If Block is broken exactly this turn, gain 4 Strength.
public sealed class PerfectDodge : PackmasterCard
{
    public PerfectDodge() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move),
        new DynamicVar("StrGain", 4m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<PerfectGuardPower>(choiceContext, Owner.Creature, DynamicVars["StrGain"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(3m);
}

// 8. Hunter Rank — 3 (-1) E Rare Power: Gain Strength equal to 1 + Elites and Bosses defeated this run.
public sealed class HunterRank : PackmasterCard
{
    public HunterRank() : base(3, CardType.Power, CardRarity.Rare, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("RankStr", 1m)];

    private int ComputeStrengthGain()
    {
        var entries = Owner.RunState.MapPointHistory.SelectMany(act => act).ToList();
        int eliteOrBossCount = entries.Count(e => e.MapPointType is MapPointType.Elite or MapPointType.Boss);
        if (entries.Count > 0
            && entries[^1].MapPointType is MapPointType.Elite or MapPointType.Boss
            && MonsterHunterHelper.IsEliteOrBossCombat(CombatState))
        {
            eliteOrBossCount = Math.Max(0, eliteOrBossCount - 1);
        }
        return eliteOrBossCount + 1;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int str = ComputeStrengthGain();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, str, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 9. Paintball — 0E Rare Skill: Apply 3 (+1) Hunted. Retain 1 (+1) card this turn.
public sealed class Paintball : PackmasterCard
{
    public Paintball() : base(0, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy) { }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("HuntedAmt", 3m),
        new CardsVar(1),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (CombatState is not null)
        {
            await MonsterHunterHelper.ApplyHuntedAsync(
                choiceContext, CombatState, cardPlay.Target, Owner.Creature, this, (int)DynamicVars["HuntedAmt"].BaseValue);
        }

        if (Owner.PlayerCombatState is { } pcs)
        {
            var retainable = pcs.Hand.Cards.Where(c => c != this && !c.Keywords.Contains(CardKeyword.Retain)).ToList();
            if (retainable.Count > 0)
            {
                int count = Math.Min(DynamicVars.Cards.IntValue, retainable.Count);
                var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), count);
                var chosen = (await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => retainable.Contains(c), this)).ToList();
                foreach (var c in chosen)
                {
                    c.GiveSingleTurnRetain();
                }
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["HuntedAmt"].UpgradeValueBy(1m);
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}

// 10. Tranquilizer Bomb — 2E Rare Attack: Deal 20 (+2) Non-lethal dmg. Target loses 2 (+1) Strength. Exhaust.
public sealed class TranqBomb : PackmasterCard
{
    public TranqBomb() : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move),
        new DynamicVar("StrLoss", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        var target = cardPlay.Target;
        int maxNonLethal = Math.Max(0, target.Block + target.CurrentHp - 1);
        decimal dmg = Math.Min(DynamicVars.Damage.BaseValue, maxNonLethal);
        if (dmg > 0m)
        {
            await DamageCmd.Attack(dmg)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_blunt")
                .Execute(choiceContext);
        }

        if (target.IsAlive)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, target, -DynamicVars["StrLoss"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["StrLoss"].UpgradeValueBy(1m);
    }
}

// ============================================================================
// Boss & Elite Weapon / Armor Token Cards (23 tokens)
// ============================================================================

[Pool(typeof(TokenCardPool))]
public sealed class SkullClub : PackmasterCard
{
    public SkullClub() : base(2, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(20m, ValueProp.Move), new DynamicVar("EnrageAmt", 2m)];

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
            await PowerCmd.Apply<EnragePowerPlayer>(choiceContext, Owner.Creature, DynamicVars["EnrageAmt"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(6m);
}

[Pool(typeof(TokenCardPool))]
public sealed class CoreBlaster : PackmasterCard
{
    public CoreBlaster() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            var blinder = CombatState.CreateCard<CoreBlinder>(Owner);
            if (IsUpgraded) CardCmd.Upgrade(blinder);
            await CardPileCmd.AddGeneratedCardToCombat(blinder, PileType.Draw, Owner, CardPilePosition.Random);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[Pool(typeof(TokenCardPool))]
public sealed class CoreBlinder : PackmasterCard
{
    public CoreBlinder() : base(1, CardType.Skill, CardRarity.Token, TargetType.AllEnemies, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("DebuffAmt", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;

        var targets = IsUpgraded
            ? CombatState.HittableEnemies.ToList()
            : CombatState.HittableEnemies.Take(1).ToList();
        decimal amt = DynamicVars["DebuffAmt"].BaseValue;
        foreach (var e in targets)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, e, amt, Owner.Creature, this);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, e, amt, Owner.Creature, this);
        }

        var blaster = CombatState.CreateCard<CoreBlaster>(Owner);
        if (IsUpgraded) CardCmd.Upgrade(blaster);
        await CardPileCmd.AddGeneratedCardToCombat(blaster, PileType.Draw, Owner, CardPilePosition.Random);
    }

    protected override void OnUpgrade() => DynamicVars["DebuffAmt"].UpgradeValueBy(1m);
}

[Pool(typeof(TokenCardPool))]
public sealed class ShellPauldrons : PackmasterCard
{
    public ShellPauldrons() : base(1, CardType.Power, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("PlateAmt", 6m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(choiceContext, Owner.Creature, DynamicVars["PlateAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

[Pool(typeof(TokenCardPool))]
public sealed class GuardianShield : PackmasterCard
{
    public GuardianShield() : base(2, CardType.Power, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("ShieldAmt", 4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal amt = DynamicVars["ShieldAmt"].BaseValue;
        await PowerCmd.Apply<GuardianShieldPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
        await PowerCmd.Apply<ThornsPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["ShieldAmt"].UpgradeValueBy(1m);
}

[Pool(typeof(TokenCardPool))]
public sealed class InfernoDaggers : PackmasterCard
{
    public InfernoDaggers() : base(6, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(6m, ValueProp.Move), new DynamicVar("Hits", 6m)];

    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && Pile?.Type == PileType.Hand)
        {
            int next = Math.Max(0, EnergyCost.GetResolved() - 1);
            EnergyCost.SetThisCombat(next);
        }
        return Task.CompletedTask;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount((int)DynamicVars["Hits"].BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
        EnergyCost.SetThisCombat(6);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

[Pool(typeof(TokenCardPool))]
public sealed class SlimeHammer : PackmasterCard
{
    public SlimeHammer() : base(2, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(32m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (IsUpgraded)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
        }
        await PowerCmd.Apply<DelayedDamagePower>(choiceContext, cardPlay.Target, DynamicVars.Damage.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() { }
}

[Pool(typeof(TokenCardPool))]
public sealed class StabManual : PackmasterCard
{
    public StabManual() : base(1, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(6m, ValueProp.Move), new DynamicVar("ShivCount", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (CombatState is not null)
        {
            int count = (int)DynamicVars["ShivCount"].BaseValue;
            for (int i = 0; i < count; i++)
            {
                var shiv = CombatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Shiv>(Owner);
                await CardPileCmd.AddGeneratedCardToCombat(shiv, PileType.Hand, Owner);
            }
            DynamicVars["ShivCount"].BaseValue += 1m;
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["ShivCount"].UpgradeValueBy(1m);
    }
}

[Pool(typeof(TokenCardPool))]
public sealed class SlaverWhip : PackmasterCard
{
    private bool _returnFree;

    public SlaverWhip() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(12m, ValueProp.Move), new DynamicVar("DebuffAmt", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        _returnFree = false;
        bool shouldTriggerFatal = cardPlay.Target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            decimal amt = DynamicVars["DebuffAmt"].BaseValue;
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
        }
        else if (shouldTriggerFatal && attack.Results.SelectMany(r => r).Any(r => r.WasTargetKilled))
        {
            _returnFree = true;
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card == this && _returnFree)
        {
            _returnFree = false;
            EnergyCost.SetThisTurnOrUntilPlayed(0);
            await CardPileCmd.Add(this, PileType.Hand);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(3m);
}

[Pool(typeof(TokenCardPool))]
public sealed class GremlinLance : PackmasterCard
{
    public GremlinLance() : base(2, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(22m, ValueProp.Move), new EnergyVar(1)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool shouldTriggerFatal = cardPlay.Target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());
        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (shouldTriggerFatal && attack.Results.SelectMany(r => r).Any(r => r.WasTargetKilled))
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(4m);
}

[Pool(typeof(TokenCardPool))]
public sealed class ChampMail : PackmasterCard
{
    public ChampMail() : base(2, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(18m, ValueProp.Move), new PowerVar<StrengthPower>(2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (Owner.Creature.CurrentHp * 2 <= Owner.Creature.MaxHp)
        {
            foreach (var debuff in Owner.Creature.Powers.Where(p => p.Type == PowerType.Debuff).ToList())
            {
                await PowerCmd.Remove(debuff);
            }
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Exhaust);
}

[Pool(typeof(TokenCardPool))]
public sealed class CursedBow : PackmasterCard
{
    public CursedBow() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(10m, ValueProp.Move), new DynamicVar("DebuffAmt", 5m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (cardPlay.Target.IsAlive)
        {
            decimal amt = DynamicVars["DebuffAmt"].BaseValue;
            await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
            await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, amt, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() => DynamicVars["DebuffAmt"].UpgradeValueBy(3m);
}

[Pool(typeof(TokenCardPool))]
public sealed class HyperBlaster : PackmasterCard
{
    public HyperBlaster() : base(3, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(50m, ValueProp.Move), new DynamicVar("Voids", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            int count = (int)DynamicVars["Voids"].BaseValue;
            for (int i = 0; i < count; i++)
            {
                var v = CombatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Void>(Owner);
                await CardPileCmd.AddGeneratedCardToCombat(v, PileType.Draw, Owner, CardPilePosition.Random);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(12m);
}

[Pool(typeof(TokenCardPool))]
public sealed class EphemeralShroud : PackmasterCard
{
    public EphemeralShroud() : base(1, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("IntangibleAmt", 1m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<IntangiblePower>(choiceContext, Owner.Creature, DynamicVars["IntangibleAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

[Pool(typeof(TokenCardPool))]
public sealed class StoneHelm : PackmasterCard
{
    public StoneHelm() : base(2, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(26m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int playedBefore = CombatState is null
            ? 0
            : CombatManager.Instance.History.CardPlaysFinished
                .Count(e => e.CardPlay.Card.Owner == Owner && e.HappenedThisTurn(CombatState));
        decimal blk = Math.Max(0m, DynamicVars.Block.BaseValue - (playedBefore * 2m));
        if (blk > 0m)
        {
            await CreatureCmd.GainBlock(Owner.Creature, blk, ValueProp.Move, cardPlay);
        }
        PlayerCmd.EndTurn(Owner, canBackOut: false);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(4m);
}

[Pool(typeof(TokenCardPool))]
public sealed class TimepieceTiara : PackmasterCard
{
    public TimepieceTiara() : base(0, CardType.Power, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<TimePiecePower>(choiceContext, Owner.Creature, 3m, Owner.Creature, this);
    }

    protected override void OnUpgrade() => AddKeyword(CardKeyword.Innate);
}

[Pool(typeof(TokenCardPool))]
public sealed class AwakenedRitualDagger : PackmasterCard
{
    public AwakenedRitualDagger() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(45m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        bool shouldTriggerFatal = cardPlay.Target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());
        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (shouldTriggerFatal && attack.Results.SelectMany(r => r).Any(r => r.WasTargetKilled))
        {
            await CreatureCmd.Heal(Owner.Creature, Owner.Creature.MaxHp);
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(10m);
}

[Pool(typeof(TokenCardPool))]
public sealed class DonuAmulet : PackmasterCard
{
    public DonuAmulet() : base(1, CardType.Power, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<StrengthPower>(10m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, DynamicVars.Strength.BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars.Strength.UpgradeValueBy(2m);
}

[Pool(typeof(TokenCardPool))]
public sealed class DecaAmulet : PackmasterCard
{
    public DecaAmulet() : base(1, CardType.Power, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("PlateAmt", 10m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(choiceContext, Owner.Creature, DynamicVars["PlateAmt"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => DynamicVars["PlateAmt"].UpgradeValueBy(2m);
}

[Pool(typeof(TokenCardPool))]
public sealed class SpireShield : PackmasterCard
{
    public SpireShield() : base(1, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false) { }
    public override bool GainsBlock => true;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(30m, ValueProp.Move)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade() => DynamicVars.Block.UpgradeValueBy(10m);
}

[Pool(typeof(TokenCardPool))]
public sealed class SpireSpear : PackmasterCard
{
    public SpireSpear() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(9m, ValueProp.Move), new DynamicVar("Hits", 4m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount((int)DynamicVars["Hits"].BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(1m);
}

[Pool(typeof(TokenCardPool))]
public sealed class SerpentineDagger : PackmasterCard
{
    public SerpentineDagger() : base(1, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(8m, ValueProp.Move), new DynamicVar("Hits", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount((int)DynamicVars["Hits"].BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (CombatState is not null)
        {
            for (int i = 0; i < 2; i++)
            {
                var copy = CombatState.CreateCard<SerpentineDagger>(Owner);
                if (IsUpgraded) CardCmd.Upgrade(copy);
                await CardPileCmd.AddGeneratedCardToCombat(copy, PileType.Draw, Owner, CardPilePosition.Random);
            }
        }
    }

    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(2m);
}

[Pool(typeof(TokenCardPool))]
public sealed class CorruptedBlade : PackmasterCard
{
    public CorruptedBlade() : base(3, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy, showInCardLibrary: false) { }
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(4m, ValueProp.Move), new DynamicVar("InvincibleAmt", 10m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await PowerCmd.Apply<RitualPower>(choiceContext, Owner.Creature, 3m, Owner.Creature, this);
        await PowerCmd.Apply<MhInvinciblePower>(choiceContext, Owner.Creature, DynamicVars["InvincibleAmt"].BaseValue, Owner.Creature, this);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(15)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars["InvincibleAmt"].UpgradeValueBy(-5m);
    }
}
