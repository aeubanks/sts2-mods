using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using Packmaster.Cards;
using Packmaster.Cards.Dragonwrath;
using Packmaster.Cards.Gems;
using Packmaster.Cards.Legacy;
using Packmaster.Cards.MadScience;
using Packmaster.Cards.Orb;
using Packmaster.Cards.Psychic;
using Packmaster.Cards.RingOfPain;
using Packmaster.Cards.Summons;
using Packmaster.Cards.Transmutation;
using Packmaster.Cards.Weapons;
using Packmaster.Cards.WomanInBlue;
using Packmaster.Core;
using Packmaster.Orbs;
using Packmaster.Powers;

namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    private static void RegisterWave3Tests(List<(string Name, Func<Task> Run)> tests)
    {
        tests.Add(("MadSciencePackInCombat", TestMadSciencePackInCombat));
        tests.Add(("GemsPackInCombat", TestGemsPackInCombat));
        tests.Add(("OrbPackInCombat", TestOrbPackInCombat));
        tests.Add(("SummonsPackInCombat", TestSummonsPackInCombat));
        tests.Add(("DragonwrathPackInCombat", TestDragonwrathPackInCombat));
        tests.Add(("PsychicPackInCombat", TestPsychicPackInCombat));
        tests.Add(("RingOfPainPackInCombat", TestRingOfPainPackInCombat));
        tests.Add(("TransmutationPackInCombat", TestTransmutationPackInCombat));
        tests.Add(("WeaponsPackInCombat", TestWeaponsPackInCombat));
        tests.Add(("WomanInBluePackInCombat", TestWomanInBluePackInCombat));
    }

    private static async Task TestMadSciencePackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_MADS_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. Sharpen modifies a Strike in hand (+5 dmg) + marks Modified -> Discombobulate hits TWICE!
        var targetStrike = combatState.CreateCard<PackmasterStrike>(player);
        var sharpen = combatState.CreateCard<Sharpen>(player);
        await CardPileCmd.Add(targetStrike, PileType.Hand);
        await CardPileCmd.Add(sharpen, PileType.Hand);
        AutoTestAssert.True(sharpen.TryManualPlay(enemy), "Play Sharpen");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(11m, targetStrike.DynamicVars.Damage.BaseValue, "Sharpen buffed Strike 6->11");
        AutoTestAssert.True(PackmasterCardModifiers.IsModified(targetStrike), "Sharpen marked Strike Modified");

        int hpBeforeDis = enemy.CurrentHp;
        var dis = combatState.CreateCard<Discombobulate>(player);
        await CardPileCmd.Add(dis, PileType.Hand);
        AutoTestAssert.True(dis.TryManualPlay(null), "Play Discombobulate with Modified card in hand");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeDis - 14, enemy.CurrentHp, "Discombobulate dealt 7*2=14 dmg");

        // 2. Fortify modifies Defend (+4 Block), Enhance modifies a card (+6 Block on play), Expand (+1E & play twice!).
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var defend = combatState.CreateCard<PackmasterDefend>(player);
        var fortify = combatState.CreateCard<Fortify>(player);
        await CardPileCmd.Add(defend, PileType.Hand);
        await CardPileCmd.Add(fortify, PileType.Hand);
        AutoTestAssert.True(fortify.TryManualPlay(null), "Play Fortify");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(9m, defend.DynamicVars.Block.BaseValue, "Fortify buffed Defend 5->9");

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var expandTarget = combatState.CreateCard<PackmasterStrike>(player);
        var expand = combatState.CreateCard<Expand>(player);
        await CardPileCmd.Add(expandTarget, PileType.Hand);
        await CardPileCmd.Add(expand, PileType.Hand);
        AutoTestAssert.True(expand.TryManualPlay(null), "Play Expand");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, expandTarget.EnergyCost.GetResolved(), "Expand increased cost 1->2");
        int hpBeforeExp = enemy.CurrentHp;
        AutoTestAssert.True(expandTarget.TryManualPlay(enemy), "Play Expanded Strike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeExp - 12, enemy.CurrentHp, "Expanded Strike played twice (12 dmg)");

        // 3. Winterize channels 3 Frost & modifies 2 draw cards; Improve, Enhance, Attach, Cheapen (amplified -> Discard!), Piratify.
        var winterize = combatState.CreateCard<Winterize>(player);
        await CardPileCmd.Add(winterize, PileType.Hand);
        AutoTestAssert.True(winterize.TryManualPlay(null), "Play Winterize");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(3, pcs.OrbQueue.Orbs.OfType<FrostOrb>().Count(), "Winterize channeled 3 Frost orbs");

        var cheapen = combatState.CreateCard<Cheapen>(player);
        await CardPileCmd.Add(cheapen, PileType.Hand);
        AutoTestAssert.True(cheapen.TryManualPlay(null), "Play Cheapen (amplified -> does not Exhaust)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(cheapen), "Amplified Cheapen went to Discard");

        var piratify = combatState.CreateCard<Piratify>(player);
        await CardPileCmd.Add(piratify, PileType.Hand);
        AutoTestAssert.True(piratify.TryManualPlay(null), "Play Piratify");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<PiratifyPower>(), "PiratifyPower(1) applied");

        var enhance = combatState.CreateCard<Enhance>(player);
        var improve = combatState.CreateCard<Improve>(player);
        await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
        await CardPileCmd.Add(enhance, PileType.Hand);
        AutoTestAssert.True(enhance.TryManualPlay(enemy), "Play Enhance");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        await CardPileCmd.Add(improve, PileType.Hand);
        AutoTestAssert.True(improve.TryManualPlay(null), "Play Improve");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        // 4. Attach absorbs a Strike in Hand into a Discard card; playing the host auto-plays the Strike!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        foreach (var c in pcs.DiscardPile.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var absorbStrike = combatState.CreateCard<PackmasterStrike>(player);
        var hostDefend = combatState.CreateCard<PackmasterDefend>(player);
        var attach = combatState.CreateCard<Attach>(player);
        await CardPileCmd.Add(absorbStrike, PileType.Hand);
        await CardPileCmd.Add(hostDefend, PileType.Discard);
        await CardPileCmd.Add(attach, PileType.Hand);
        AutoTestAssert.True(attach.TryManualPlay(null), "Play Attach");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(absorbStrike), "Attach absorbed/exhausted Strike");
        AutoTestAssert.True(PackmasterCardModifiers.TryGet(hostDefend, out var hostSt) && hostSt?.AbsorbedCard == absorbStrike, "Host Defend carries absorbed Strike");

        await CardPileCmd.Add(hostDefend, PileType.Hand);
        int hpBeforeHost = enemy.CurrentHp;
        AutoTestAssert.True(hostDefend.TryManualPlay(null), "Play Host Defend with attached Strike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeHost - 6, enemy.CurrentHp, "Playing Host Defend auto-played absorbed Strike for 6 dmg");
    }

    private static async Task TestGemsPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_GEMS_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. Test Rest Site Option (`PackmasterSocketGemRestSiteOption`) via HandyHaversack!
        var deckGem = player.RunState.CreateCard<TempStrengthGem>(player);
        CardCmd.Upgrade(deckGem); // 2 uses!
        await CardPileCmd.Add(deckGem, PileType.Deck);
        var restOptions = RestSiteOption.Generate(player);
        var socketOpt = AutoTestAssert.NotNull(restOptions.OfType<PackmasterSocketGemRestSiteOption>().FirstOrDefault(), "HandyHaversack added PackmasterSocketGemRestSiteOption");
        AutoTestAssert.True(socketOpt.IsEnabled, "SocketGemRestSiteOption enabled");
        AutoTestAssert.True(socketOpt.Title.Exists(), "SocketGemRestSiteOption title loc exists");
        int goldBefore = player.Gold;
        AutoTestAssert.True(await socketOpt.OnSelect(), "SocketGemRestSiteOption OnSelect succeeded");
        AutoTestAssert.Equal(goldBefore - PackmasterSocketGemRestSiteOption.GoldCost, player.Gold, "Spent 25 Gold socketing Gem");
        AutoTestAssert.True(player.Deck.Cards.Contains(deckGem) && !deckGem.IsUpgraded, "Upgraded 2-use Gem downgraded to 1-use instead of removing");

        // 2. Test PersistGem modifier in combat (card returns to Hand on 1st play, Discard on 2nd play!).
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var persistGem = combatState.CreateCard<PersistGem>(player);
        var strike = combatState.CreateCard<PackmasterStrike>(player);
        persistGem.ApplyGemModifier(strike);
        await CardPileCmd.Add(strike, PileType.Hand);
        AutoTestAssert.True(strike.TryManualPlay(enemy), "Play Persist-socketed Strike (play 1/2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Contains(strike), "Persist returned Strike to Hand after 1st play");
        AutoTestAssert.True(strike.TryManualPlay(enemy), "Play Persist-socketed Strike (play 2/2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(strike), "Persist sent Strike to Discard after 2nd play");

        // 3. Play playable 0-cost Gems directly in combat!
        await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(), player.Creature, 2m, enemy, null);
        var cleanse = combatState.CreateCard<CleanseGem>(player);
        var dice = combatState.CreateCard<DiceGem>(player);
        var frost = combatState.CreateCard<FrostGem>(player);
        var light = combatState.CreateCard<LightningGem>(player);
        var energy = combatState.CreateCard<EnergyGem>(player);
        var draw = combatState.CreateCard<DrawGem>(player);
        var strGem = combatState.CreateCard<TempStrengthGem>(player);

        foreach (var g in new PackmasterGemCard[] { cleanse, dice, frost, light, energy, draw, strGem })
        {
            await CardPileCmd.Add(g, PileType.Hand);
            AutoTestAssert.True(g.TryManualPlay(null), $"Play {g.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }

        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<WeakPower>(), "CleanseGem reduced Weak 2->1");
        AutoTestAssert.True(player.Creature.GetPowerAmount<DicePower>() >= 1, "DiceGem rolled D6");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<EnergyNextTurnPower>(), "EnergyGem applied EnergyNextTurn(1)");
        AutoTestAssert.True(pcs.OrbQueue.Orbs.OfType<FrostOrb>().Any(), "FrostGem channeled Frost");
        AutoTestAssert.True(pcs.OrbQueue.Orbs.OfType<LightningOrb>().Any(), "LightningGem channeled Lightning");
    }

    private static async Task TestOrbPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_ORBP_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        AutoTestAssert.Equal(3, pcs.OrbQueue.Capacity, "ThePackmaster starts with 3 Orb slots");

        // 1. Emptiness discards 1 card and channels OblivionOrb; discarding again triggers Oblivion passive (+2 evoke)!
        var emptiness = combatState.CreateCard<Emptiness>(player);
        await CardPileCmd.Add(emptiness, PileType.Hand);
        AutoTestAssert.True(emptiness.TryManualPlay(null), "Play Emptiness");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        var oblivion = pcs.OrbQueue.Orbs.OfType<OblivionOrb>().FirstOrDefault();
        AutoTestAssert.NotNull(oblivion, "Emptiness channeled OblivionOrb");

        // 2. Charge triggers Oblivion passive (4 -> 6) -> MaterialBoost discards & evokes Oblivion -> applies Ruin!
        var charge = combatState.CreateCard<Charge>(player);
        await CardPileCmd.Add(charge, PileType.Hand);
        AutoTestAssert.True(charge.TryManualPlay(enemy), "Play Charge");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(6m, oblivion!.EvokeVal, "Charge triggered Oblivion passive (4->6)");

        _activeCardSelector = new SelectMaxCardsSelector();
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
        var mBoost = combatState.CreateCard<MaterialBoost>(player);
        await CardPileCmd.Add(mBoost, PileType.Hand);
        AutoTestAssert.True(mBoost.TryManualPlay(null), "Play MaterialBoost (discards 1 -> Oblivion 6->8, then Evokes -> 8 Ruin!)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.GetPowerAmount<RuinPower>() >= 6, $"Oblivion evoke applied Ruin, got {enemy.GetPowerAmount<RuinPower>()}");

        // 3. Allocate (+1 slot/enemy), IcicleCrash (fills empty slots with Frost), Augment (+1 slot when full), PmConsume (+2 Focus, -1 slot), Thunderstruck, Fear, Stockpile.
        int capBefore = pcs.OrbQueue.Capacity;
        var alloc = combatState.CreateCard<Allocate>(player);
        await CardPileCmd.Add(alloc, PileType.Hand);
        AutoTestAssert.True(alloc.TryManualPlay(null), "Play Allocate");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(capBefore + combatState.HittableEnemies.Count, pcs.OrbQueue.Capacity, "Allocate added 1 slot per enemy");

        var icicle = combatState.CreateCard<IcicleCrash>(player);
        await CardPileCmd.Add(icicle, PileType.Hand);
        AutoTestAssert.True(icicle.TryManualPlay(enemy), "Play IcicleCrash");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(pcs.OrbQueue.Capacity, pcs.OrbQueue.Orbs.Count, "IcicleCrash filled all empty slots with Frost");

        int fullCap = pcs.OrbQueue.Capacity;
        var augment = combatState.CreateCard<Augment>(player);
        await CardPileCmd.Add(augment, PileType.Hand);
        AutoTestAssert.True(augment.TryManualPlay(null), "Play Augment with full orbs");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(fullCap + 1, pcs.OrbQueue.Capacity, "Augment added +1 Orb slot when no empty slots");

        var consume = combatState.CreateCard<PmConsume>(player);
        await CardPileCmd.Add(consume, PileType.Hand);
        AutoTestAssert.True(consume.TryManualPlay(null), "Play PmConsume");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<FocusPower>(), "PmConsume granted 2 Focus");
        AutoTestAssert.Equal(fullCap, pcs.OrbQueue.Capacity, "PmConsume removed 1 Orb slot");

        var tStruck = combatState.CreateCard<Thunderstruck>(player);
        var fear = combatState.CreateCard<Fear>(player);
        var stock = combatState.CreateCard<Stockpile>(player);
        await CardPileCmd.Add(tStruck, PileType.Hand);
        AutoTestAssert.True(tStruck.TryManualPlay(null), "Play Thunderstruck");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        var s = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(s, PileType.Hand);
        AutoTestAssert.True(s.TryManualPlay(enemy), "Play Strike to trigger Thunderstruck");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.OrbQueue.Orbs.OfType<LightningOrb>().Any(), "Thunderstruck channeled Lightning on Strike");

        await CardPileCmd.Add(fear, PileType.Hand);
        AutoTestAssert.True(fear.TryManualPlay(null), "Play Fear");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.OrbQueue.Orbs.OfType<DarkOrb>().Any(), "Fear channeled Dark");

        await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
        await CardPileCmd.Add(stock, PileType.Hand);
        AutoTestAssert.True(stock.TryManualPlay(null), "Play Stockpile");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
    }

    private static async Task TestSummonsPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_SUMM_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. Ambush -> every orb channeled immediately evokes without removing!
        var ambush = combatState.CreateCard<Ambush>(player);
        await CardPileCmd.Add(ambush, PileType.Hand);
        AutoTestAssert.True(ambush.TryManualPlay(null), "Play Ambush");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<AmbushPower>(), "AmbushPower(1) applied");

        // 2. Leprechaun -> channels LeprechaunOrb, Ambush evokes it -> applies Jinx(3) to enemy!
        var lep = combatState.CreateCard<Leprechaun>(player);
        await CardPileCmd.Add(lep, PileType.Hand);
        AutoTestAssert.True(lep.TryManualPlay(null), "Play Leprechaun");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(3, enemy.GetPowerAmount<JinxPower>(), "Ambush evoked Leprechaun -> Jinx(3) on enemy");

        // Applying another debuff triggers Jinx HP loss!
        int hpBeforeJinx = enemy.CurrentHp;
        await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(), enemy, 1m, player.Creature, null);
        AutoTestAssert.Equal(hpBeforeJinx - 3, enemy.CurrentHp, "Jinx dealt 3 HP loss when Weak was applied");

        // 3. FireSpirit (evoke -> +1 Focus), Wolves (evoke -> +1 Orb slot), Porcupine (adds 2 Quills + evoke -> Thorns), SwarmOfBees, RainbowLouse, Pandas, Elephant, Specialist.
        var fs = combatState.CreateCard<FireSpirit>(player);
        var wolves = combatState.CreateCard<Wolves>(player);
        var porc = combatState.CreateCard<Porcupine>(player);
        await CardPileCmd.Add(fs, PileType.Hand);
        AutoTestAssert.True(fs.TryManualPlay(null), "Play FireSpirit");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<FocusPower>(), "FireSpirit Ambush evoke granted +1 Focus");

        int capBeforeWolf = pcs.OrbQueue.Capacity;
        await CardPileCmd.Add(wolves, PileType.Hand);
        AutoTestAssert.True(wolves.TryManualPlay(enemy), "Play Wolves");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(capBeforeWolf + 1, pcs.OrbQueue.Capacity, "Wolf Ambush evoke added +1 Orb slot");

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        await CardPileCmd.Add(porc, PileType.Hand);
        AutoTestAssert.True(porc.TryManualPlay(null), "Play Porcupine");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, pcs.Hand.Cards.OfType<Quill>().Count(), "Porcupine added 2 Quills");
        AutoTestAssert.True(player.Creature.GetPowerAmount<ThornsPower>() >= 1, "Porcupine Ambush evoke granted Thorns");

        var bees = combatState.CreateCard<SwarmOfBees>(player);
        var louse = combatState.CreateCard<RainbowLouse>(player);
        var elephant = combatState.CreateCard<Elephant>(player);
        var spec = combatState.CreateCard<Specialist>(player);
        await CardPileCmd.Add(bees, PileType.Hand);
        AutoTestAssert.True(bees.TryManualPlay(null), "Play SwarmOfBees");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        await CardPileCmd.Add(louse, PileType.Hand);
        AutoTestAssert.True(louse.TryManualPlay(null), "Play RainbowLouse");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        await CardPileCmd.Add(elephant, PileType.Hand);
        AutoTestAssert.True(elephant.TryManualPlay(null), "Play Elephant");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        int focusBeforeSpec = player.Creature.GetPowerAmount<FocusPower>();
        await CardPileCmd.Add(spec, PileType.Hand);
        AutoTestAssert.True(spec.TryManualPlay(null), "Play Specialist");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(focusBeforeSpec + 2, player.Creature.GetPowerAmount<FocusPower>(), "Specialist added +2 Focus");

        if (pcs.Energy > 2) await PlayerCmd.LoseEnergy(pcs.Energy - 2, player);
        else if (pcs.Energy < 2) await PlayerCmd.GainEnergy(2 - pcs.Energy, player);
        var pandas = combatState.CreateCard<Pandas>(player);
        await CardPileCmd.Add(pandas, PileType.Hand);
        AutoTestAssert.True(pandas.TryManualPlay(null), "Play Pandas at X=2");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
    }

    private static async Task TestDragonwrathPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_DRAG_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. WeightOfContrition (+2 Penance, +4 Penance damage -> 24) + Absolution (+5 Penance, AbsolutionPower(2)) + PenanceShock (+2 Penance -> total 9 >= 8 -> EXPLODES for 24 HP loss & applies 2 Weak & leaves 1 Penance!)
        var woc = combatState.CreateCard<WeightOfContrition>(player);
        var abs = combatState.CreateCard<Absolution>(player);
        var pShock = combatState.CreateCard<PenanceShock>(player);
        await CardPileCmd.Add(woc, PileType.Hand);
        await CardPileCmd.Add(abs, PileType.Hand);
        await CardPileCmd.Add(pShock, PileType.Hand);

        AutoTestAssert.True(woc.TryManualPlay(enemy), "Play WeightOfContrition");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, enemy.GetPowerAmount<PenancePower>(), "Penance(2) applied");

        AutoTestAssert.True(abs.TryManualPlay(enemy), "Play Absolution");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(7, enemy.GetPowerAmount<PenancePower>(), "Penance(7) applied");

        int hpBeforeExplode = enemy.CurrentHp;
        AutoTestAssert.True(pShock.TryManualPlay(enemy), "Play PenanceShock (triggers 8-stack Penance explosion!)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // 5 attack dmg + 24 Penance HP loss = 29 total HP lost!
        AutoTestAssert.Equal(hpBeforeExplode - 29, enemy.CurrentHp, "PenanceShock (5) + Penance explosion (24) = 29 dmg");
        AutoTestAssert.Equal(1, enemy.GetPowerAmount<PenancePower>(), "Penance reduced 9->1 after explosion");
        AutoTestAssert.Equal(2, enemy.GetPowerAmount<WeakPower>(), "Absolution applied 2 Weak on Penance HP loss");

        // 2. Put HolyWrath in Discard -> RazorWind gains 4 Confession & deals 2 self-dmg -> Confession triggers AoE 4 dmg AND HolyWrath returns to Hand!
        var holyWrath = combatState.CreateCard<HolyWrath>(player);
        await CardPileCmd.Add(holyWrath, PileType.Discard);
        int hpBeforeRW = enemy.CurrentHp;
        var razor = combatState.CreateCard<RazorWind>(player);
        await CardPileCmd.Add(razor, PileType.Hand);
        AutoTestAssert.True(razor.TryManualPlay(null), "Play RazorWind");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(4, player.Creature.GetPowerAmount<ConfessionPower>(), "RazorWind granted 4 Confession");
        AutoTestAssert.Equal(hpBeforeRW - 4, enemy.CurrentHp, "Confession triggered AoE 4 dmg from RazorWind self-dmg");
        AutoTestAssert.True(pcs.Hand.Cards.Contains(holyWrath), "HolyWrath returned from Discard to Hand on Confession gain");

        // 3. Play HolyWrath -> 1 self-dmg triggers Confession again!
        int hpBeforeHW = enemy.CurrentHp;
        AutoTestAssert.True(holyWrath.TryManualPlay(null), "Play HolyWrath");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeHW - 4, enemy.CurrentHp, "HolyWrath triggered Confession for 4 AoE dmg");

        // 4. SearingLight (channels LightOrb), JudgementDay (+2 slots, +2 Lightning, JudgementDayPower -> Charge triggers Lightning passive -> +Confession!), Condemn, ChainsOfTruth, SacredTrial.
        var sLight = combatState.CreateCard<SearingLight>(player);
        var jDay = combatState.CreateCard<JudgementDay>(player);
        await CardPileCmd.Add(sLight, PileType.Hand);
        await CardPileCmd.Add(jDay, PileType.Hand);
        AutoTestAssert.True(sLight.TryManualPlay(null), "Play SearingLight");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.OrbQueue.Orbs.OfType<LightOrb>().Any(), "SearingLight channeled LightOrb");

        AutoTestAssert.True(jDay.TryManualPlay(null), "Play JudgementDay");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<JudgementDayPower>(), "JudgementDayPower(2) applied");

        int confBeforeCharge = player.Creature.GetPowerAmount<ConfessionPower>();
        var chargeOrb = combatState.CreateCard<Charge>(player);
        await CardPileCmd.Add(chargeOrb, PileType.Hand);
        AutoTestAssert.True(chargeOrb.TryManualPlay(enemy), "Play Charge to trigger Light + Lightning passives");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(player.Creature.GetPowerAmount<ConfessionPower>() > confBeforeCharge, "Light + JudgementDay Lightning passives increased Confession");

        var condemn = combatState.CreateCard<Condemn>(player);
        var chains = combatState.CreateCard<ChainsOfTruth>(player);
        var trial = combatState.CreateCard<SacredTrial>(player);
        await CardPileCmd.Add(condemn, PileType.Hand);
        await CardPileCmd.Add(chains, PileType.Hand);
        await CardPileCmd.Add(trial, PileType.Hand);
        AutoTestAssert.True(condemn.TryManualPlay(enemy), "Play Condemn");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(chains.TryManualPlay(null), "Play ChainsOfTruth");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(trial.TryManualPlay(null), "Play SacredTrial");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
    }

    private static async Task TestPsychicPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_PSYC_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. TelephonePole locks itself after play -> cannot be played normally!
        var pole = combatState.CreateCard<TelephonePole>(player);
        await CardPileCmd.Add(pole, PileType.Hand);
        AutoTestAssert.True(pole.TryManualPlay(enemy), "Play TelephonePole");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(PackmasterCardModifiers.IsLocked(pole), "TelephonePole is Locked");
        await CardPileCmd.Add(pole, PileType.Hand);
        AutoTestAssert.True(!pole.CanPlay(), "Locked TelephonePole cannot be played normally");

        // 2. RuleCancel makes Locked TelephonePole Occult -> now playable AND Exhausts when played via Occult!
        var rCancel = combatState.CreateCard<RuleCancel>(player);
        await CardPileCmd.Add(rCancel, PileType.Hand);
        AutoTestAssert.True(rCancel.TryManualPlay(null), "Play RuleCancel on Locked TelephonePole");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(PackmasterCardModifiers.IsOccult(pole), "TelephonePole is now Occult");
        AutoTestAssert.True(pole.CanPlay(), "Occult Locked TelephonePole IS playable");
        AutoTestAssert.True(pole.TryManualPlay(enemy), "Play Occult Locked TelephonePole");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(pole), "Card played via Occult Exhausted");

        // 3. Gravity draws a card whenever a Locked/Unplayable card is drawn!
        var grav = combatState.CreateCard<Gravity>(player);
        await CardPileCmd.Add(grav, PileType.Hand);
        AutoTestAssert.True(grav.TryManualPlay(null), "Play Gravity");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        var lockedRepel = combatState.CreateCard<Repel>(player);
        PackmasterCardModifiers.LockCard(lockedRepel);
        await CardPileCmd.Add(lockedRepel, PileType.Draw, CardPilePosition.Top);
        int handBeforeDraw = pcs.Hand.Cards.Count;
        await CardPileCmd.Draw(new ThrowingPlayerChoiceContext(), 1m, player);
        AutoTestAssert.Equal(handBeforeDraw + 2, pcs.Hand.Cards.Count, "Gravity drew an extra card on drawing Locked Repel");

        // 4. MalleableFire at X=3 adds MoldedFire costing 3 to Draw -> play MoldedFire at 0 Energy -> deals 11*3=33 dmg!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        if (pcs.Energy > 3) await PlayerCmd.LoseEnergy(pcs.Energy - 3, player);
        else if (pcs.Energy < 3) await PlayerCmd.GainEnergy(3 - pcs.Energy, player);
        var mFire = combatState.CreateCard<MalleableFire>(player);
        await CardPileCmd.Add(mFire, PileType.Hand);
        AutoTestAssert.True(mFire.TryManualPlay(enemy), "Play MalleableFire at X=3");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        var molded = pcs.DrawPile.Cards.OfType<MoldedFire>().FirstOrDefault();
        AutoTestAssert.NotNull(molded, "MalleableFire shuffled MoldedFire into Draw");
        AutoTestAssert.Equal(3, molded!.EnergyCost.GetResolved(), "MoldedFire costs 3");
        AutoTestAssert.Equal(0, pcs.Energy, "At 0 Energy after MalleableFire");
        await CardPileCmd.Add(molded, PileType.Hand);
        AutoTestAssert.True(molded.CanPlay(), "Occult MoldedFire playable at 0 Energy");
        int hpBeforeMolded = enemy.CurrentHp;
        AutoTestAssert.True(molded.TryManualPlay(enemy), "Play MoldedFire at 0 Energy (gap=3 -> 33 dmg + Vulnerable!)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(hpBeforeMolded - enemy.CurrentHp >= 33, $"MoldedFire dealt >=33 dmg, actual={hpBeforeMolded - enemy.CurrentHp}");

        // 5. Brainwave, OneIsEnough, PhantomStep, PsychicCurse, DeepDream.
        await PlayerCmd.GainEnergy(10, player);
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<DeepDream>(player),
            combatState.CreateCard<Brainwave>(player),
            combatState.CreateCard<OneIsEnough>(player),
            combatState.CreateCard<PhantomStep>(player),
            combatState.CreateCard<PsychicCurse>(player),
        })
        {
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestRingOfPainPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_ROPP_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. Hound evolves in hand when we play 3 Attacks -> reaches +3 (7 dmg + applies 1 Weak to ALL)!
        var hound = combatState.CreateCard<Hound>(player);
        await CardPileCmd.Add(hound, PileType.Hand);
        for (int i = 0; i < 3; i++)
        {
            var s = combatState.CreateCard<PackmasterStrike>(player);
            await CardPileCmd.Add(s, PileType.Hand);
            AutoTestAssert.True(s.TryManualPlay(enemy), $"Play Strike #{i + 1} to evolve Hound");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
        AutoTestAssert.Equal(3, hound.CurrentUpgradeLevel, "Hound evolved to +3");
        AutoTestAssert.True(hound.TryManualPlay(null), "Play evolved Hound+3");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, enemy.GetPowerAmount<WeakPower>(), "Evolved Hound+3 applied 1 Weak");

        // 2. Loombird applies Rend(3) -> next Strike deals 6 + 3 = 9 dmg!
        var loom = combatState.CreateCard<Loombird>(player);
        await CardPileCmd.Add(loom, PileType.Hand);
        AutoTestAssert.True(loom.TryManualPlay(enemy), "Play Loombird");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(3, enemy.GetPowerAmount<RendPower>(), "Loombird applied Rend(3)");
        int hpBeforeRendStrike = enemy.CurrentHp;
        var rendStrike = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(rendStrike, PileType.Hand);
        AutoTestAssert.True(rendStrike.TryManualPlay(enemy), "Play Strike against Rend(3)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeRendStrike - 9, enemy.CurrentHp, "Rend(3) boosted Strike 6->9 dmg");

        // 3. Connection upgrades played card AND all copies!
        var conn = combatState.CreateCard<Connection>(player);
        var copy1 = combatState.CreateCard<PackmasterDefend>(player);
        var copy2 = combatState.CreateCard<PackmasterDefend>(player);
        await CardPileCmd.Add(conn, PileType.Hand);
        await CardPileCmd.Add(copy1, PileType.Hand);
        await CardPileCmd.Add(copy2, PileType.Draw);
        AutoTestAssert.True(conn.TryManualPlay(null), "Play Connection");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(copy1.TryManualPlay(null), "Play Defend under Connection");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(copy1.IsUpgraded && copy2.IsUpgraded, "Connection upgraded played Defend AND copy in Draw");

        // 4. Play remaining RingOfPain cards: RingSlime, Shackles, IceBeast, Owl, Fright, Hollower, Vision.
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<RingSlime>(player),
            combatState.CreateCard<Shackles>(player),
            combatState.CreateCard<IceBeast>(player),
            combatState.CreateCard<Owl>(player),
            combatState.CreateCard<Fright>(player),
            combatState.CreateCard<Hollower>(player),
            combatState.CreateCard<Vision>(player),
        })
        {
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<RetainHandPower>(), "Vision applied RetainHandPower(1)");
    }

    private static async Task TestTransmutationPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_TRAN_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. CrystalResonance -> every Transmute grants +1 Strength!
        var res = combatState.CreateCard<CrystalResonance>(player);
        await CardPileCmd.Add(res, PileType.Hand);
        AutoTestAssert.True(res.TryManualPlay(null), "Play CrystalResonance");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        // 2. GlacialSynthesis transmutes FrozenCapsule in hand -> draws 1 card (Mutable!) + +1 Str from CrystalResonance!
        var capsule = combatState.CreateCard<FrozenCapsule>(player);
        var glacial = combatState.CreateCard<GlacialSynthesis>(player);
        await CardPileCmd.Add(capsule, PileType.Hand);
        await CardPileCmd.Add(glacial, PileType.Hand);
        AutoTestAssert.True(glacial.TryManualPlay(null), "Play GlacialSynthesis (transmutes FrozenCapsule)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<StrengthPower>(), "CrystalResonance granted +1 Str on Transmute");
        AutoTestAssert.True(!pcs.Hand.Cards.Contains(capsule), "FrozenCapsule was transmuted");

        // 3. DimensionalIcicles with Dexterity(+2) -> Block preview is 2+2=4 -> hits 4 times!
        await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), player.Creature, 2m, player.Creature, null);
        int hpBeforeIcicles = enemy.CurrentHp;
        var icicles = combatState.CreateCard<DimensionalIcicles>(player);
        await CardPileCmd.Add(icicles, PileType.Hand);
        AutoTestAssert.True(icicles.TryManualPlay(enemy), "Play DimensionalIcicles (4 hits at 3+1 Str = 16 dmg)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeIcicles - 16, enemy.CurrentHp, "DimensionalIcicles scaled hit count with Dexterity (4 * 4 = 16)");

        // 4. Play SearingSynthesis, ViscousShell, Drench, GhostlyMist, CrystalLattice, AmalgamateWaters.
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        await CardPileCmd.Add(combatState.CreateCard<Drench>(player), PileType.Draw);
        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<ViscousShell>(player),
            combatState.CreateCard<GhostlyMist>(player),
            combatState.CreateCard<Drench>(player),
            combatState.CreateCard<SearingSynthesis>(player),
            combatState.CreateCard<CrystalLattice>(player),
            combatState.CreateCard<AmalgamateWaters>(player),
        })
        {
            await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
            foreach (var c in pcs.Hand.Cards.ToList())
                await CardPileCmd.Add(c, PileType.Draw);
        }
        AutoTestAssert.True(player.Creature.GetPowerAmount<StrengthPower>() >= 4, "Multiple Transmutes stacked Strength via CrystalResonance");
    }

    private static async Task TestWeaponsPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_WEAP_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. Salvager (+1E on weapon destroy) + ArmorUp (+2 Block when single-target Attack deals >= base+3) + PowderKeg (0/1, 15 AoE on destroy).
        var salv = combatState.CreateCard<Salvager>(player);
        var armorUp = combatState.CreateCard<ArmorUp>(player);
        var keg = combatState.CreateCard<PowderKeg>(player);
        await CardPileCmd.Add(salv, PileType.Hand);
        await CardPileCmd.Add(armorUp, PileType.Hand);
        await CardPileCmd.Add(keg, PileType.Hand);
        AutoTestAssert.True(salv.TryManualPlay(null), "Play Salvager");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(armorUp.TryManualPlay(null), "Play ArmorUp");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(keg.TryManualPlay(null), "Play PowderKeg");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.OrbQueue.Orbs.OfType<PowderKegOrb>().Any(), "PowderKegOrb equipped");

        // Attacking breaks PowderKeg (durability 1->0 -> explodes for 15 AoE dmg + Salvager grants +1E!).
        int hpBeforeKeg = enemy.CurrentHp;
        int eBeforeKeg = pcs.Energy;
        var s1 = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(s1, PileType.Hand);
        AutoTestAssert.True(s1.TryManualPlay(enemy), "Play Strike to trigger PowderKeg explosion");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeKeg - 21, enemy.CurrentHp, "Strike (6) + PowderKeg explosion (15) = 21 dmg");
        AutoTestAssert.Equal(eBeforeKeg, pcs.Energy, "Salvager refunded 1E on PowderKeg destroy");

        // 2. RearmingStrike (equips 4/2 Cutlass without consuming durability on itself) -> PirateHook deals 7+4=11 >= 10 -> hits TWICE (22 dmg) AND triggers ArmorUp!
        var rearm = combatState.CreateCard<RearmingStrike>(player);
        await CardPileCmd.Add(rearm, PileType.Hand);
        AutoTestAssert.True(rearm.TryManualPlay(enemy), "Play RearmingStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        var cutlass = pcs.OrbQueue.Orbs.OfType<CutlassOrb>().FirstOrDefault();
        AutoTestAssert.NotNull(cutlass, "Cutlass equipped");
        AutoTestAssert.Equal(2, cutlass!.Durability, "RearmingStrike did NOT consume Cutlass durability");

        int blkBeforeHook = player.Creature.Block;
        int hpBeforeHook = enemy.CurrentHp;
        var hook = combatState.CreateCard<PirateHook>(player);
        await CardPileCmd.Add(hook, PileType.Hand);
        AutoTestAssert.True(hook.TryManualPlay(enemy), "Play PirateHook with Cutlass (+4 -> 11 dmg x2!)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeHook - 22, enemy.CurrentHp, "PirateHook dealt (7+4)*2 = 22 dmg");
        AutoTestAssert.True(player.Creature.Block >= blkBeforeHook + 2, "ArmorUp granted Block on boosted single-target Attack");

        // 3. MegaUpgrade (+3/+3 to all weapons), CatONineTails, ReapersScythe, Sword, DeadlyArsenal.
        var mega = combatState.CreateCard<MegaUpgrade>(player);
        await CardPileCmd.Add(mega, PileType.Hand);
        AutoTestAssert.True(mega.TryManualPlay(null), "Play MegaUpgrade");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(7, cutlass.Attack, "MegaUpgrade buffed Cutlass Attack 4->7");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<CatONineTails>(player),
            combatState.CreateCard<ReapersScythe>(player),
            combatState.CreateCard<Sword>(player),
            combatState.CreateCard<DeadlyArsenal>(player),
        })
        {
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }

    private static async Task TestWomanInBluePackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_WIBP_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. FireVial+ (20 dmg + 4 Ignite), ExplosiveVial+ (10 AoE + 2 Ignite), BlockVial+ (12 Block + 6 BlockNextTurn).
        var fVial = combatState.CreateCard<FireVial>(player);
        CardCmd.Upgrade(fVial);
        var eVial = combatState.CreateCard<ExplosiveVial>(player);
        CardCmd.Upgrade(eVial);
        var bVial = combatState.CreateCard<BlockVial>(player);
        CardCmd.Upgrade(bVial);
        await CardPileCmd.Add(fVial, PileType.Hand);
        await CardPileCmd.Add(eVial, PileType.Hand);
        await CardPileCmd.Add(bVial, PileType.Hand);

        int hpBeforeVials = enemy.CurrentHp;
        AutoTestAssert.True(fVial.TryManualPlay(enemy), "Play FireVial+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(eVial.TryManualPlay(null), "Play ExplosiveVial+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeVials - 30, enemy.CurrentHp, "FireVial+ (20) + ExplosiveVial+ (10) = 30 dmg");
        AutoTestAssert.Equal(6, enemy.GetPowerAmount<IgnitePower>(), "FireVial+ (4) + ExplosiveVial+ (2) = 6 Ignite");

        int blockBeforeVial = player.Creature.Block;
        AutoTestAssert.True(bVial.TryManualPlay(null), "Play BlockVial+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blockBeforeVial + 12, player.Creature.Block, "BlockVial+ granted 12 Block");
        AutoTestAssert.Equal(6, player.Creature.GetPowerAmount<BlockNextTurnPower>(), "BlockVial+ applied 6 BlockNextTurn");

        // 2. Modal choice vials + Exhaustive 2 check on MetallicVial+: DynamicVial, QuickBrew+, ToxicVial+, MetallicVial+, AttackVial+, VialOfMemory+, ChaosVial.
        await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Discard);
        var mVial = combatState.CreateCard<MetallicVial>(player);
        CardCmd.Upgrade(mVial);
        await CardPileCmd.Add(mVial, PileType.Hand);
        AutoTestAssert.True(mVial.TryManualPlay(null), "Play MetallicVial+ (use 1/2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(mVial), "MetallicVial+ went to Discard on use 1/2");

        foreach (var card in new PackmasterCard[]
        {
            combatState.CreateCard<DynamicVial>(player),
            combatState.CreateCard<QuickBrew>(player),
            combatState.CreateCard<ToxicVial>(player),
            combatState.CreateCard<AttackVial>(player),
            combatState.CreateCard<VialOfMemory>(player),
            combatState.CreateCard<ChaosVial>(player),
        })
        {
            foreach (var c in pcs.Hand.Cards.ToList())
                await CardPileCmd.Add(c, PileType.Draw);
            await CardPileCmd.Add(card, PileType.Hand);
            AutoTestAssert.True(card.TryManualPlay(card.TargetType == TargetType.AnyEnemy ? enemy : null), $"Play {card.GetType().Name}");
            await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        }
    }
}
