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
using Packmaster.Character;
using Packmaster.Powers;

namespace Packmaster.Cards.WomanInBlue;

// Helper base for Exhaustive 2 on upgrade vials
public abstract class ExhaustiveOnUpgradeVial(int cost, CardRarity rarity, TargetType target)
    : PackmasterCard(cost, CardType.Skill, rarity, target)
{
    private int _usesLeft = 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation location)
    {
        if (card == this && IsUpgraded && _usesLeft > 1)
        {
            location.pileType = PileType.Discard;
        }
        return location;
    }

    protected void ConsumeUse()
    {
        if (IsUpgraded)
        {
            _usesLeft = Math.Max(0, _usesLeft - 1);
            if (_usesLeft <= 0)
            {
                AddKeyword(CardKeyword.Exhaust);
            }
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Exhaust);
        _usesLeft = 2;
    }
}

// 1. Fire Vial — 2E Common Attack: Deal 20 dmg. (Apply 4 Ignite.) Exhaust.
public sealed class FireVial : PackmasterCard
{
    public FireVial() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(20m, ValueProp.Move),
        new DynamicVar("IgniteAmt", 4m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (IsUpgraded && cardPlay.Target.IsAlive)
        {
            await PowerCmd.Apply<IgnitePower>(choiceContext, cardPlay.Target, DynamicVars["IgniteAmt"].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade() { }
}

// 2. Explosive Vial — 1E Common Attack (All): Deal 10 dmg to ALL. (Apply 2 Ignite to ALL.) Exhaust.
public sealed class ExplosiveVial : PackmasterCard
{
    public ExplosiveVial() : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new DynamicVar("IgniteAmt", 2m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(CombatState)
            .WithHitFx("vfx/vfx_attack_blunt")
            .Execute(choiceContext);

        if (IsUpgraded)
        {
            foreach (var e in CombatState.HittableEnemies.ToList())
            {
                await PowerCmd.Apply<IgnitePower>(choiceContext, e, DynamicVars["IgniteAmt"].BaseValue, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade() { }
}

// 3. Block Vial — 1E Uncommon Skill: Gain 12 Block. (Gain Block-6 Block next turn.) Exhaust.
public sealed class BlockVial : PackmasterCard
{
    public BlockVial() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override bool GainsBlock => true;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move),
        new DynamicVar("NextTurnBlock", 6m),
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal gained = DynamicVars.Block.PreviewValue;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        if (IsUpgraded)
        {
            decimal nextBlk = Math.Max(0m, gained - 6m);
            if (nextBlk > 0m)
            {
                await PowerCmd.Apply<BlockNextTurnPower>(choiceContext, Owner.Creature, nextBlk, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade() { }
}

// 4. Attack Vial — 2E Uncommon Skill: Choose 1 of 3 Attacks to add to hand (costs 0 until played). Exhaust (Exhaustive 2 if+).
public sealed class AttackVial : ExhaustiveOnUpgradeVial
{
    public AttackVial() : base(2, CardRarity.Uncommon, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            var pool = ModelDb.CardPool<PackmasterCardPool>().AllCards
                .Where(c => c.CanBeGeneratedInCombat
                    && c.Type == CardType.Attack
                    && c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
                .ToList();
            var rng = Owner.RunState.Rng.CombatCardGeneration;
            var choices = new List<CardModel>();
            int count = Math.Min(3, pool.Count);
            for (int i = 0; i < count; i++)
            {
                int idx = rng.NextInt(pool.Count);
                choices.Add(CombatState.CreateCard(pool[idx], Owner));
                pool.RemoveAt(idx);
            }

            if (choices.Count > 0)
            {
                var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
                if (chosen is not null)
                {
                    chosen.EnergyCost.SetThisTurnOrUntilPlayed(0);
                    await CardPileCmd.AddGeneratedCardToCombat(chosen, PileType.Hand, Owner);
                }
            }
        }
        ConsumeUse();
    }
}

// 5. Dynamic Vial — 1E (0E) Uncommon Skill: Choose: Gain 2E or Draw 3 cards. Exhaust.
public sealed class DynamicVial : PackmasterCard
{
    public DynamicVial() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        var choices = new CardModel[]
        {
            CombatState.CreateCard<VialChoiceEnergy>(Owner),
            CombatState.CreateCard<VialChoiceDraw>(Owner),
        };
        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        if (chosen is VialChoiceEnergy)
        {
            await PlayerCmd.GainEnergy(2, Owner);
        }
        else if (chosen is VialChoiceDraw)
        {
            await CardPileCmd.Draw(choiceContext, 3m, Owner);
        }
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 6. Quick Brew — 1E Uncommon Power: Choose: Gain 2 Str, (2 Dex if+,) or 2 Focus.
public sealed class QuickBrew : PackmasterCard
{
    public QuickBrew() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Amount", 2m)];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null)
            return;
        var choices = new List<CardModel> { CombatState.CreateCard<VialChoiceStrength>(Owner) };
        if (IsUpgraded)
        {
            choices.Add(CombatState.CreateCard<VialChoiceDexterity>(Owner));
        }
        choices.Add(CombatState.CreateCard<VialChoiceFocus>(Owner));

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        decimal amt = DynamicVars["Amount"].BaseValue;
        switch (chosen)
        {
            case VialChoiceStrength:
                await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
                break;
            case VialChoiceDexterity:
                await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
                break;
            case VialChoiceFocus:
                await PowerCmd.Apply<FocusPower>(choiceContext, Owner.Creature, amt, Owner.Creature, this);
                break;
        }
    }

    protected override void OnUpgrade() { }
}

// 7. Toxic Vial — 1E Uncommon Skill: Choose: (3 Vulnerable if+,) 3 Weak, or 8 Poison. Exhaust.
public sealed class ToxicVial : PackmasterCard
{
    public ToxicVial() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (CombatState is null)
            return;

        var choices = new List<CardModel>();
        if (IsUpgraded)
        {
            choices.Add(CombatState.CreateCard<VialChoiceVulnerable>(Owner));
        }
        choices.Add(CombatState.CreateCard<VialChoiceWeak>(Owner));
        choices.Add(CombatState.CreateCard<VialChoicePoison>(Owner));

        var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
        switch (chosen)
        {
            case VialChoiceVulnerable:
                await PowerCmd.Apply<VulnerablePower>(choiceContext, cardPlay.Target, 3m, Owner.Creature, this);
                break;
            case VialChoiceWeak:
                await PowerCmd.Apply<WeakPower>(choiceContext, cardPlay.Target, 3m, Owner.Creature, this);
                break;
            case VialChoicePoison:
                await PowerCmd.Apply<PoisonPower>(choiceContext, cardPlay.Target, 8m, Owner.Creature, this);
                break;
        }
    }

    protected override void OnUpgrade() { }
}

// 8. Chaos Vial — 3E (2E) Rare Skill: Play the top 3 cards of your Draw pile. Exhaust.
public sealed class ChaosVial : PackmasterCard
{
    public ChaosVial() : base(3, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.AutoPlayFromDrawPile(choiceContext, Owner, 3, CardPilePosition.Top, forceExhaust: false);
    }

    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}

// 9. Metallic Vial — 1E Rare Skill: Choose: 4 Plating, 3 Thorns, or 2 Artifact. Exhaust (Exhaustive 2 if+).
public sealed class MetallicVial : ExhaustiveOnUpgradeVial
{
    public MetallicVial() : base(1, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not null)
        {
            var choices = new CardModel[]
            {
                CombatState.CreateCard<VialChoicePlating>(Owner),
                CombatState.CreateCard<VialChoiceThorns>(Owner),
                CombatState.CreateCard<VialChoiceArtifact>(Owner),
            };
            var chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);
            switch (chosen)
            {
                case VialChoicePlating:
                    await PowerCmd.Apply<PlatingPower>(choiceContext, Owner.Creature, 4m, Owner.Creature, this);
                    break;
                case VialChoiceThorns:
                    await PowerCmd.Apply<ThornsPower>(choiceContext, Owner.Creature, 3m, Owner.Creature, this);
                    break;
                case VialChoiceArtifact:
                    await PowerCmd.Apply<ArtifactPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
                    break;
            }
        }
        ConsumeUse();
    }
}

// 10. Vial of Memory — 2E Rare Skill: Choose a card in Discard and put it in Hand (costs 0 until played). Exhaust (Exhaustive 2 if+).
public sealed class VialOfMemory : ExhaustiveOnUpgradeVial
{
    public VialOfMemory() : base(2, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.PlayerCombatState is { } pcs && pcs.DiscardPile.Cards.Count > 0)
        {
            var prefs = new CardSelectorPrefs(new LocString("cards", $"{Id.Entry}.title"), 1);
            var chosen = (await CardSelectCmd.FromSimpleGrid(choiceContext, pcs.DiscardPile.Cards.ToList(), Owner, prefs)).FirstOrDefault();
            if (chosen is not null)
            {
                chosen.EnergyCost.SetThisTurnOrUntilPlayed(0);
                await CardPileCmd.Add(chosen, PileType.Hand);
            }
        }
        ConsumeUse();
    }
}

// Modal Choice Tokens (11)
public abstract class VialChoiceCard() : PackmasterCard(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
{
    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
    protected override void OnUpgrade() { }
}

[Pool(typeof(TokenCardPool))] public sealed class VialChoiceEnergy : VialChoiceCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2)];
}
[Pool(typeof(TokenCardPool))] public sealed class VialChoiceDraw : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoicePlating : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoiceThorns : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoiceArtifact : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoiceStrength : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoiceDexterity : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoiceFocus : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoiceVulnerable : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoiceWeak : VialChoiceCard;
[Pool(typeof(TokenCardPool))] public sealed class VialChoicePoison : VialChoiceCard;
