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
using Packmaster.Cards.Summons;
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
}
