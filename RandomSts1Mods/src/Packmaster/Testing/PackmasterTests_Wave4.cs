using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using Packmaster.Cards;
using Packmaster.Cards.Anomaly;
using Packmaster.Cards.ContentCreator;
using Packmaster.Cards.CoreSet;
using Packmaster.Cards.DimensionGate;
using Packmaster.Cards.MonsterHunter;
using Packmaster.Core;
using Packmaster.Orbs;
using Packmaster.Powers;

namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    private static void RegisterWave4Tests(List<(string Name, Func<Task> Run)> tests)
    {
        tests.Add(("DimensionGatePackInCombat", TestDimensionGatePackInCombat));
        tests.Add(("AnomalyPackInCombat", TestAnomalyPackInCombat));
        tests.Add(("ContentCreatorPackInCombat", TestContentCreatorPackInCombat));
        tests.Add(("MonsterHunterPackInCombat", TestMonsterHunterPackInCombat));
    }

    private static async Task TestDimensionGatePackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_DG_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. BoosterShot (1 dmg + 8 Poison + enemy heals 10), BleedItOut (6 dmg + 4 Poison + triggers Poison!), Anemia (Block + Weak to Poisoned).
        var booster = combatState.CreateCard<BoosterShot>(player);
        var bleed = combatState.CreateCard<BleedItOut>(player);
        var anemia = combatState.CreateCard<Anemia>(player);
        await CardPileCmd.Add(booster, PileType.Hand);
        await CardPileCmd.Add(bleed, PileType.Hand);
        await CardPileCmd.Add(anemia, PileType.Hand);

        AutoTestAssert.True(booster.TryManualPlay(enemy), "Play BoosterShot");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(8, enemy.GetPowerAmount<PoisonPower>(), "BoosterShot applied 8 Poison");

        int hpBeforeBleed = enemy.CurrentHp;
        AutoTestAssert.True(bleed.TryManualPlay(enemy), "Play BleedItOut");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // 6 attack dmg + 12 poison trigger = 18 total HP lost; poison decremented 12 -> 11.
        AutoTestAssert.Equal(hpBeforeBleed - 18, enemy.CurrentHp, "BleedItOut dealt 6 + triggered 12 Poison");
        AutoTestAssert.Equal(11, enemy.GetPowerAmount<PoisonPower>(), "BleedItOut decremented Poison 12->11");

        AutoTestAssert.True(anemia.TryManualPlay(null), "Play Anemia");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, enemy.GetPowerAmount<WeakPower>(), "Anemia applied 1 Weak to Poisoned enemy");

        // 2. Sustenance (Persist 2: returns to Hand on 1st play, Discard on 2nd).
        var sust = combatState.CreateCard<Sustenance>(player);
        await CardPileCmd.Add(sust, PileType.Hand);
        AutoTestAssert.True(sust.TryManualPlay(null), "Play Sustenance (1st play)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Contains(sust), "Sustenance persisted in Hand after 1st play");
        AutoTestAssert.True(sust.TryManualPlay(null), "Play Sustenance (2nd play)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(sust), "Sustenance went to Discard after 2nd play");

        // 3. Scheme (Exhaustive 2), LethalShot, RangersSetup, TheEncyclopedia, TomeOfIntellect, Trace, ScrollOfIntellect.
        var scheme = combatState.CreateCard<Scheme>(player);
        await CardPileCmd.Add(scheme, PileType.Hand);
        AutoTestAssert.True(scheme.TryManualPlay(null), "Play Scheme (use 1/2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<SchemeNextTurnPower>(), "Scheme applied SchemeNextTurnPower");
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(scheme), "Scheme did not exhaust on use 1/2");

        await CardPileCmd.Add(scheme, PileType.Hand);
        AutoTestAssert.True(scheme.TryManualPlay(null), "Play Scheme (use 2/2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(scheme), "Scheme exhausted on use 2/2");

        var tome = combatState.CreateCard<TomeOfIntellect>(player);
        await CardPileCmd.Add(tome, PileType.Hand);
        AutoTestAssert.True(tome.TryManualPlay(null), "Play TomeOfIntellect");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DrawPile.Cards.Count(c => c is ScrollOfIntellect) >= 3, "TomeOfIntellect shuffled 3 Scrolls into Draw");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<LethalShot>(player),
            combatState.CreateCard<RangersSetup>(player),
            combatState.CreateCard<TheEncyclopedia>(player),
            combatState.CreateCard<Trace>(player),
            combatState.CreateCard<ScrollOfIntellect>(player),
        })
        {
            if (pcs.Energy < 5)
                await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestAnomalyPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_ANOM_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. GoldenGun (blocked when unloaded) + GoldenRound (loads GoldenGun -> deals 50 dmg).
        var gun = combatState.CreateCard<GoldenGun>(player);
        var round = combatState.CreateCard<GoldenRound>(player);
        await CardPileCmd.Add(gun, PileType.Hand);
        await CardPileCmd.Add(round, PileType.Hand);
        AutoTestAssert.True(!gun.CanPlay(), "Unloaded GoldenGun cannot be played");

        AutoTestAssert.True(round.TryManualPlay(null), "Play GoldenRound");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(gun.IsLoaded && gun.CanPlay(), "GoldenRound loaded GoldenGun");

        int hpBeforeGun = enemy.CurrentHp;
        AutoTestAssert.True(gun.TryManualPlay(enemy), "Play Loaded GoldenGun");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeGun - 50, enemy.CurrentHp, "GoldenGun dealt 50 dmg");
        AutoTestAssert.True(!gun.IsLoaded, "GoldenGun unloaded after firing");

        // 2. SealedSword (when exhausted shuffles SouleaterStrike into Draw) + RitualSight (exhausts + copies).
        var sealedSword = combatState.CreateCard<SealedSword>(player);
        await CardPileCmd.Add(sealedSword, PileType.Hand);
        await CardCmd.Exhaust(new MegaCrit.Sts2.Core.GameActions.Multiplayer.BlockingPlayerChoiceContext(), sealedSword);
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DrawPile.Cards.Any(c => c is SouleaterStrike), "Exhausting SealedSword shuffled SouleaterStrike into Draw");

        // 3. MindOverMatter + FreeSpace + MidnightOil + RitualSight + StrikeThroughFate + Thoughtweaving + VoraciousSigil + Wonder + SouleaterStrike.
        var mom = combatState.CreateCard<MindOverMatter>(player);
        await CardPileCmd.Add(mom, PileType.Hand);
        AutoTestAssert.True(mom.TryManualPlay(null), "Play MindOverMatter");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<MindOverMatterPower>(), "MindOverMatter applied power");

        var defend = combatState.CreateCard<PackmasterDefend>(player);
        var sigil = combatState.CreateCard<VoraciousSigil>(player);
        await CardPileCmd.Add(defend, PileType.Hand);
        await CardPileCmd.Add(sigil, PileType.Hand);
        int blkBeforeSigil = player.Creature.Block;
        AutoTestAssert.True(sigil.TryManualPlay(null), "Play VoraciousSigil");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(sigil.AbsorbedCount >= 1 && player.Creature.Block > blkBeforeSigil, "VoraciousSigil absorbed & played Defend");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<FreeSpace>(player),
            combatState.CreateCard<MidnightOil>(player),
            combatState.CreateCard<RitualSight>(player),
            combatState.CreateCard<StrikeThroughFate>(player),
            combatState.CreateCard<Thoughtweaving>(player),
            combatState.CreateCard<SouleaterStrike>(player),
            combatState.CreateCard<Wonder>(player),
        })
        {
            await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestContentCreatorPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_CC_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. OlexasCloak (Persist 3 + Hoard 3 -> 18 Block on 3rd play!).
        var cloak = combatState.CreateCard<OlexasCloak>(player);
        await CardPileCmd.Add(cloak, PileType.Hand);
        int blk0 = player.Creature.Block;
        AutoTestAssert.True(cloak.TryManualPlay(null), "Play OlexasCloak (1/3)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blk0, player.Creature.Block, "OlexasCloak play 1/3 gave 0 Block");
        AutoTestAssert.True(pcs.Hand.Cards.Contains(cloak), "OlexasCloak stayed in Hand after 1/3");

        AutoTestAssert.True(cloak.TryManualPlay(null), "Play OlexasCloak (2/3)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blk0, player.Creature.Block, "OlexasCloak play 2/3 gave 0 Block");
        AutoTestAssert.True(pcs.Hand.Cards.Contains(cloak), "OlexasCloak stayed in Hand after 2/3");

        AutoTestAssert.True(cloak.TryManualPlay(null), "Play OlexasCloak (3/3)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blk0 + 18, player.Creature.Block, "OlexasCloak play 3/3 gave 18 Block");
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(cloak), "OlexasCloak went to Discard after 3/3");

        // 2. Wanderbots channels WanderbotOrb; BaalorBash -> BaalorBlueprint -> TheCozyChair.
        var wb = combatState.CreateCard<Wanderbots>(player);
        await CardPileCmd.Add(wb, PileType.Hand);
        AutoTestAssert.True(wb.TryManualPlay(null), "Play Wanderbots");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.OrbQueue.Orbs.Any(o => o is WanderbotOrb), "Wanderbots channeled WanderbotOrb");

        var bash = combatState.CreateCard<BaalorBash>(player);
        await CardPileCmd.Add(bash, PileType.Hand);
        AutoTestAssert.True(bash.TryManualPlay(enemy), "Play BaalorBash");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        var blueprint = pcs.DiscardPile.Cards.OfType<BaalorBlueprint>().FirstOrDefault();
        AutoTestAssert.NotNull(blueprint, "BaalorBash added Comfy Blueprint to Discard");
        await CardPileCmd.Add(blueprint!, PileType.Hand);
        AutoTestAssert.True(blueprint!.TryManualPlay(null), "Play Comfy Blueprint");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DrawPile.Cards.Any(c => c is TheCozyChair), "Comfy Blueprint added The Cozy Chair to Draw");

        // 3. Play remaining ContentCreator cards + tokens.
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<Frostprime>(player),
            combatState.CreateCard<HuttsGamble>(player),
            combatState.CreateCard<OddOne>(player),
            combatState.CreateCard<Retromation>(player),
            combatState.CreateCard<Rhapsody>(player),
            combatState.CreateCard<SneakyteakStrike>(player),
            combatState.CreateCard<Tricky>(player),
            combatState.CreateCard<DarksideSlap>(player),
            combatState.CreateCard<TheCozyChair>(player),
        })
        {
            if (pcs.Energy < 5)
                await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestMonsterHunterPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_MH_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. HuntingContract applies 5 Hunted (+50% Attack damage).
        var contract = combatState.CreateCard<HuntingContract>(player);
        await CardPileCmd.Add(contract, PileType.Hand);
        AutoTestAssert.True(contract.TryManualPlay(enemy), "Play HuntingContract");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(5, enemy.GetPowerAmount<HuntersMarkPower>(), "HuntingContract applied 5 HuntersMark");

        int hpBeforeHunt = enemy.CurrentHp;
        var hStrike = combatState.CreateCard<HuntingStrike>(player);
        await CardPileCmd.Add(hStrike, PileType.Hand);
        AutoTestAssert.True(hStrike.TryManualPlay(enemy), "Play HuntingStrike vs Hunted enemy");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // 6 base * 1.5 (5 stacks of Hunter's Mark) = 9 dmg.
        AutoTestAssert.Equal(hpBeforeHunt - 9, enemy.CurrentHp, "HuntingStrike dealt 9 dmg (+50% from Hunted 5)");

        // 2. TranqBomb is non-lethal & reduces enemy Strength by 2.
        var tranq = combatState.CreateCard<TranqBomb>(player);
        await CardPileCmd.Add(tranq, PileType.Hand);
        AutoTestAssert.True(tranq.TryManualPlay(enemy), "Play TranqBomb");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.IsAlive && enemy.CurrentHp >= 1, "TranqBomb is non-lethal");
        AutoTestAssert.Equal(-2, enemy.GetPowerAmount<StrengthPower>(), "TranqBomb reduced enemy Strength by 2");

        // 3. Play remaining MonsterHunter cards + representative boss weapons.
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<CarvingKnife>(player),
            combatState.CreateCard<Greatsword>(player),
            combatState.CreateCard<MhFocus>(player),
            combatState.CreateCard<HuntingInstincts>(player),
            combatState.CreateCard<PerfectDodge>(player),
            combatState.CreateCard<HunterRank>(player),
            combatState.CreateCard<Paintball>(player),
            combatState.CreateCard<SkullClub>(player),
            combatState.CreateCard<CoreBlaster>(player),
            combatState.CreateCard<GuardianShield>(player),
            combatState.CreateCard<StabManual>(player),
            combatState.CreateCard<DonuAmulet>(player),
            combatState.CreateCard<DecaAmulet>(player),
            combatState.CreateCard<SpireShield>(player),
            combatState.CreateCard<SpireSpear>(player),
        })
        {
            if (pcs.Energy < 5)
                await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }
}
