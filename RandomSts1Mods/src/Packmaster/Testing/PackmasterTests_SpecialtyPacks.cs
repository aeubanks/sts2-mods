using Packmaster.Cards;
using Packmaster.Cards.Anomaly;
using Packmaster.Cards.ContentCreator;
using Packmaster.Cards.CoreSet;
using Packmaster.Cards.DimensionGate;
using Packmaster.Cards.MonsterHunter;
using Packmaster.Cards.Oddities;
using Packmaster.Cards.Pinnacle;
using Packmaster.Cards.Pixie;
using Packmaster.Cards.Rimworld;
using Packmaster.Cards.Rip;
using Packmaster.Core;
using Packmaster.Orbs;
using Packmaster.Powers;

namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    private static void RegisterSpecialtyPackTests(List<(string Name, Func<Task> Run)> tests)
    {
        tests.Add(("DimensionGatePackInCombat", TestDimensionGatePackInCombat));
        tests.Add(("AnomalyPackInCombat", TestAnomalyPackInCombat));
        tests.Add(("ContentCreatorPackInCombat", TestContentCreatorPackInCombat));
        tests.Add(("MonsterHunterPackInCombat", TestMonsterHunterPackInCombat));
        tests.Add(("OdditiesPackInCombat", TestOdditiesPackInCombat));
        tests.Add(("PinnaclePackInCombat", TestPinnaclePackInCombat));
        tests.Add(("PixiePackInCombat", TestPixiePackInCombat));
        tests.Add(("RimworldPackInCombat", TestRimworldPackInCombat));
        tests.Add(("RipPackInCombat", TestRipPackInCombat));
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

    private static async Task TestOdditiesPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_ODD_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. LetsPlay8Ball shuffles EightBall; ZaHando exhausts middle card.
        var play8 = combatState.CreateCard<LetsPlay8Ball>(player);
        await CardPileCmd.Add(play8, PileType.Hand);
        AutoTestAssert.True(play8.TryManualPlay(null), "Play LetsPlay8Ball");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DrawPile.Cards.Any(c => c is EightBall), "LetsPlay8Ball shuffled EightBall into Draw");

        var s1 = combatState.CreateCard<PackmasterStrike>(player);
        var s2 = combatState.CreateCard<PackmasterDefend>(player);
        var s3 = combatState.CreateCard<PackmasterStrike>(player);
        var zahando = combatState.CreateCard<ZaHando>(player);
        await CardPileCmd.Add(s1, PileType.Hand);
        await CardPileCmd.Add(s2, PileType.Hand);
        await CardPileCmd.Add(s3, PileType.Hand);
        await CardPileCmd.Add(zahando, PileType.Hand);
        AutoTestAssert.True(zahando.TryManualPlay(enemy), "Play ZaHando");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(s2), "ZaHando exhausted middle card of 3-card hand");

        // 2. Remaining Oddities cards.
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<AutoBattler>(player),
            combatState.CreateCard<Beacon>(player),
            combatState.CreateCard<FinalForm>(player),
            combatState.CreateCard<LetsDraft>(player),
            combatState.CreateCard<MidnightStrike>(player),
            combatState.CreateCard<ShiningStyle>(player),
            combatState.CreateCard<SleeveUp>(player),
            combatState.CreateCard<StylePoints>(player),
            combatState.CreateCard<EightBall>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestPinnaclePackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_PINN_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. TopOfTheSky returns to hand on use 1/2, exhausts on use 2/2.
        var topSky = combatState.CreateCard<TopOfTheSky>(player);
        await CardPileCmd.Add(topSky, PileType.Hand);
        AutoTestAssert.True(topSky.TryManualPlay(enemy), "Play TopOfTheSky (1/2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Contains(topSky), "TopOfTheSky returned to Hand after 1/2");

        AutoTestAssert.True(topSky.TryManualPlay(enemy), "Play TopOfTheSky (2/2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(topSky), "TopOfTheSky exhausted on 2/2");

        // 2. Remaining Pinnacle cards + Croquettes.
        var bucket = combatState.CreateCard<BucketOfDregs>(player);
        await CardPileCmd.Add(bucket, PileType.Hand);
        AutoTestAssert.True(!bucket.CanPlay(), "BucketOfDregs is Unplayable");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<ArrowStorm>(player),
            combatState.CreateCard<DroneSwarm>(player),
            combatState.CreateCard<ElectromagneticBurst>(player),
            combatState.CreateCard<MarvelousFeast>(player),
            combatState.CreateCard<PocketTournament>(player),
            combatState.CreateCard<PinnacleReady>(player),
            combatState.CreateCard<StoneSword>(player),
            combatState.CreateCard<TheSuckamid>(player),
            combatState.CreateCard<FriendshipCroquettes>(player),
            combatState.CreateCard<FishyCroquettes>(player),
            combatState.CreateCard<MeatyCroquettes>(player),
            combatState.CreateCard<MysteryCroquettes>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestPixiePackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_PIXIE_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. Paintcan paints cards in hand foreign -> StarShower + NeutronStar trigger on playing painted Attack!
        var strike = combatState.CreateCard<PackmasterStrike>(player);
        var paint = combatState.CreateCard<Paintcan>(player);
        await CardPileCmd.Add(strike, PileType.Hand);
        await CardPileCmd.Add(paint, PileType.Hand);
        AutoTestAssert.True(paint.TryManualPlay(null), "Play Paintcan");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(PixieHelper.IsForeign(strike, player), "Paintcan painted Strike foreign");

        var neutron = combatState.CreateCard<NeutronStar>(player);
        var shower = combatState.CreateCard<StarShower>(player);
        await CardPileCmd.Add(neutron, PileType.Hand);
        await CardPileCmd.Add(shower, PileType.Hand);
        AutoTestAssert.True(neutron.TryManualPlay(null), "Play NeutronStar");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(shower.TryManualPlay(null), "Play StarShower");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        int strBefore = player.Creature.GetPowerAmount<StrengthPower>();
        AutoTestAssert.True(strike.TryManualPlay(enemy), "Play painted foreign Strike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(strBefore + 3, player.Creature.GetPowerAmount<StrengthPower>(), "NeutronStar triggered +3 Strength on foreign Attack");

        // 2. Play remaining Pixie cards.
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<BoosterPack>(player),
            combatState.CreateCard<CosmicConverter>(player),
            combatState.CreateCard<EnchantedRift>(player),
            combatState.CreateCard<FastHands>(player),
            combatState.CreateCard<Fetch>(player),
            combatState.CreateCard<PortalPunch>(player),
            combatState.CreateCard<DimensionBreach>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            foreach (var c in pcs.Hand.Cards.ToList())
                await CardPileCmd.Add(c, PileType.Draw);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestRimworldPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_RIM_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. KillThirst doubles damage & shuffles Despair on non-fatal; TaintedWeapon lodges in enemy.
        var kt = combatState.CreateCard<KillThirst>(player);
        await CardPileCmd.Add(kt, PileType.Hand);
        AutoTestAssert.True(kt.TryManualPlay(enemy), "Play KillThirst");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(16m, kt.DynamicVars.Damage.BaseValue, "KillThirst doubled base damage 8->16");
        AutoTestAssert.True(pcs.DrawPile.Cards.Any(c => c is Despair), "KillThirst shuffled Despair into Draw");

        var tw = combatState.CreateCard<TaintedWeapon>(player);
        await CardPileCmd.Add(tw, PileType.Hand);
        AutoTestAssert.True(tw.TryManualPlay(enemy), "Play TaintedWeapon");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, enemy.GetPowerAmount<HoldCardPower>(), "TaintedWeapon applied HoldCardPower to surviving enemy");

        // 2. Remaining Rimworld cards.
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<EatWithoutTable>(player),
            combatState.CreateCard<Luciferium>(player),
            combatState.CreateCard<SpikeTrap>(player),
            combatState.CreateCard<TradeBeacon>(player),
            combatState.CreateCard<Pyromaniac>(player),
            combatState.CreateCard<ChainShotgun>(player),
            combatState.CreateCard<Catharsis>(player),
            combatState.CreateCard<BurningPassion>(player),
            combatState.CreateCard<Despair>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestRipPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_RIP_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. Playing a whole Rippable card normally does NOT rip or exhaust it!
        var wholeBash = combatState.CreateCard<FlimsyBash>(player);
        await CardPileCmd.Add(wholeBash, PileType.Hand);
        AutoTestAssert.True(wholeBash.TryManualPlay(enemy), "Play FlimsyBash whole");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(0, PackmasterCombatTrackers.GetCardsRippedThisTurn(player), "Playing whole Rippable card did NOT rip it");
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(wholeBash), "Whole FlimsyBash went to Discard (not Exhaust)");
        AutoTestAssert.True(!pcs.Hand.Cards.Any(c => c is IRipArtCard), "Playing whole FlimsyBash spawned no Art card");
        await PowerCmd.Remove<VulnerablePower>(enemy);

        // 2. Right-click ripping ArtAttack splits it into 0-cost Exhaust Text half + 1-cost Exhaust ArtAttackArtCard (12 HP loss)!
        var art = combatState.CreateCard<ArtAttack>(player);
        await CardPileCmd.Add(art, PileType.Hand);
        AutoTestAssert.True(RipCardSync.TryRequestRip(player, art), "Request rip on ArtAttack");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(!pcs.Hand.Cards.Contains(art), "Original ArtAttack removed from Hand after rip");
        AutoTestAssert.Equal(1, PackmasterCombatTrackers.GetCardsRippedThisTurn(player), "1 card ripped this turn");

        var artText = AutoTestAssert.NotNull(
            pcs.Hand.Cards.FirstOrDefault(c => c is ArtAttack && PackmasterCardModifiers.IsRipTextHalf(c)),
            "ArtAttack Text half added to Hand");
        var artHalf = AutoTestAssert.NotNull(
            pcs.Hand.Cards.OfType<ArtAttackArtCard>().FirstOrDefault(),
            "ArtAttack Art half added to Hand");
        AutoTestAssert.Equal(0, artText.EnergyCost.GetAmountToSpend(), "ArtAttack Text half costs 0");
        AutoTestAssert.True(artText.Keywords.Contains(CardKeyword.Exhaust), "ArtAttack Text half has Exhaust");
        AutoTestAssert.True(!PackmasterCardModifiers.IsRippableCard(artText), "Text half cannot be ripped again");
        AutoTestAssert.True(artText.Title.EndsWith(" (Text)", StringComparison.Ordinal), "Text half title ends with (Text)");
        AutoTestAssert.Equal(1, artHalf.EnergyCost.GetAmountToSpend(), "ArtAttack Art half keeps original cost 1");
        AutoTestAssert.True(artHalf.Keywords.Contains(CardKeyword.Exhaust), "ArtAttack Art half has Exhaust");
        AutoTestAssert.True(!artHalf.Keywords.Contains(CardKeyword.Ethereal), "Art half is NOT Ethereal");
        AutoTestAssert.Equal("Art Attack (Art)", artHalf.Title, "Art half mirrors source title");

        // Playing Text half deals 12 dmg for 0 Energy and Exhausts!
        int energyBeforeText = pcs.Energy;
        AutoTestAssert.True(artText.TryManualPlay(enemy), "Play ArtAttack Text half");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(energyBeforeText, pcs.Energy, "ArtAttack Text half cost 0 Energy");
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(artText), "ArtAttack Text half Exhausted");

        // Playing ArtAttackArtCard deals 12 unblockable HP loss and Exhausts!
        int hpBeforeArtHalf = enemy.CurrentHp;
        AutoTestAssert.True(artHalf.TryManualPlay(enemy), "Play ArtAttack Art half");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeArtHalf - 12, enemy.CurrentHp, "ArtAttack Art half caused 12 HP loss");
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(artHalf), "ArtAttack Art half Exhausted");

        // 3. Ripping FragileShrug draws 1 immediately + SurprisePack gains Energy immediately + ViciousCycle scales off rips!
        var shrug = combatState.CreateCard<FragileShrug>(player);
        var surprise = combatState.CreateCard<SurprisePack>(player);
        var cycle = combatState.CreateCard<ViciousCycle>(player);
        await CardPileCmd.Add(shrug, PileType.Hand);
        await CardPileCmd.Add(surprise, PileType.Hand);
        await CardPileCmd.Add(cycle, PileType.Hand);

        int handBeforeShrugRip = pcs.Hand.Cards.Count;
        AutoTestAssert.True(RipCardSync.TryRequestRip(player, shrug), "Rip FragileShrug");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // Removed 1, drew 1, added Text + Art (+2) => net +2
        AutoTestAssert.Equal(handBeforeShrugRip + 2, pcs.Hand.Cards.Count, "Ripping FragileShrug drew 1 card and added Text + Art halves");

        int energyBeforeSurpriseRip = pcs.Energy;
        AutoTestAssert.True(RipCardSync.TryRequestRip(player, surprise), "Rip SurprisePack");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(energyBeforeSurpriseRip + 1, pcs.Energy, "Ripping SurprisePack gained 1 Energy immediately");

        // Ripping ViciousCycle itself brings ripped count to 4 -> its 0-cost Text half hits 1 + 4 = 5 times!
        AutoTestAssert.True(RipCardSync.TryRequestRip(player, cycle), "Rip ViciousCycle");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(4, PackmasterCombatTrackers.GetCardsRippedThisTurn(player), "4 cards ripped this turn");

        var cycleText = AutoTestAssert.NotNull(
            pcs.Hand.Cards.FirstOrDefault(c => c is ViciousCycle && PackmasterCardModifiers.IsRipTextHalf(c)),
            "ViciousCycle Text half in Hand");
        int hpBeforeCycle = enemy.CurrentHp;
        AutoTestAssert.True(cycleText.TryManualPlay(enemy), "Play ViciousCycle Text half (5 hits)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeCycle - 30, enemy.CurrentHp, "ViciousCycle Text half dealt 6 * 5 = 30 dmg");

        // 4. Ripping HazardousStrike exhausts 2 random non-Art cards before adding its 0-cost Text half + 3-cost Art half!
        var haz = combatState.CreateCard<HazardousStrike>(player);
        var fodder1 = combatState.CreateCard<PackmasterStrike>(player);
        var fodder2 = combatState.CreateCard<PackmasterDefend>(player);
        await CardPileCmd.Add(haz, PileType.Hand);
        await CardPileCmd.Add(fodder1, PileType.Hand);
        await CardPileCmd.Add(fodder2, PileType.Hand);
        int exhaustBeforeHaz = pcs.ExhaustPile.Cards.Count;
        AutoTestAssert.True(RipCardSync.TryRequestRip(player, haz), "Rip HazardousStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(exhaustBeforeHaz + 2, pcs.ExhaustPile.Cards.Count, "Ripping HazardousStrike exhausted 2 non-Art cards");
        var hazText = AutoTestAssert.NotNull(
            pcs.Hand.Cards.FirstOrDefault(c => c is HazardousStrike && PackmasterCardModifiers.IsRipTextHalf(c)),
            "HazardousStrike Text half survived its own OnRipped exhaust");
        var hazArt = AutoTestAssert.NotNull(
            pcs.Hand.Cards.OfType<RipArtCard>().FirstOrDefault(c => c.Title == "Hazardous Strike (Art)"),
            "HazardousStrike Art half keeps 3-cost");
        AutoTestAssert.Equal(3, hazArt.EnergyCost.GetAmountToSpend(), "HazardousStrike Art half costs 3");
        AutoTestAssert.Equal(0, hazText.EnergyCost.GetAmountToSpend(), "HazardousStrike Text half costs 0");

        // 5. DividedFury makes a non-Rip card (and even an Unplayable Status!) Rippable -> splits into 0-cost playable Text + Art!
        var statusCard = combatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Burn>(player);
        await CardPileCmd.Add(statusCard, PileType.Hand);
        PackmasterCardModifiers.MarkRippable(statusCard);
        AutoTestAssert.True(RipCardSync.TryRequestRip(player, statusCard), "Rip Rippable Burn");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        var burnText = AutoTestAssert.NotNull(
            pcs.Hand.Cards.FirstOrDefault(c => c is MegaCrit.Sts2.Core.Models.Cards.Burn && PackmasterCardModifiers.IsRipTextHalf(c)),
            "Burn Text half added to Hand");
        AutoTestAssert.True(burnText.CanPlay(), "Ripped Status Text half is playable for 0 Energy to Exhaust");
        AutoTestAssert.True(burnText.TryManualPlay(null), "Play Burn Text half");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(burnText), "Burn Text half Exhausted");

        // 6. LeftBrain exhausts all Art/Status cards for Strength + RipInspiration draws based on Exhausted Art/Status count!
        var lb = combatState.CreateCard<LeftBrain>(player);
        await CardPileCmd.Add(lb, PileType.Hand);
        int artCountBeforeLb = pcs.Hand.Cards.Concat(pcs.DrawPile.Cards).Concat(pcs.DiscardPile.Cards).Count(RipHelper.IsArtOrStatus);
        AutoTestAssert.True(artCountBeforeLb >= 3, $"At least 3 Art/Status cards waiting for LeftBrain (got {artCountBeforeLb})");
        int strBeforeLb = player.Creature.GetPowerAmount<StrengthPower>();
        AutoTestAssert.True(lb.TryManualPlay(null), "Play LeftBrain");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(strBeforeLb + artCountBeforeLb, player.Creature.GetPowerAmount<StrengthPower>(), "LeftBrain granted +1 Strength per Art/Status card exhausted");

        // 7. Remaining Rip cards.
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<DividedFury>(player),
            combatState.CreateCard<RipInspiration>(player),
            combatState.CreateCard<TotalWeakness>(player),
        })
        {
            if (pcs.Energy < 5) await PlayerCmd.GainEnergy(10, player);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }
}
