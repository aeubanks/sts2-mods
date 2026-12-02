using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using Packmaster.Cards;
using Packmaster.Cards.Aggression;
using Packmaster.Cards.Alignment;
using Packmaster.Cards.Arcana;
using Packmaster.Cards.Blacksmiths;
using Packmaster.Cards.BoardGame;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    private static void RegisterWave2Tests(List<(string Name, Func<Task> Run)> tests)
    {
        tests.Add(("AggressionPackInCombat", TestAggressionPackInCombat));
        tests.Add(("AlignmentPackInCombat", TestAlignmentPackInCombat));
        tests.Add(("ArcanaPackInCombat", TestArcanaPackInCombat));
        tests.Add(("BlacksmithsPackInCombat", TestBlacksmithsPackInCombat));
        tests.Add(("BoardGamePackInCombat", TestBoardGamePackInCombat));
    }

    private static async Task TestAggressionPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_AGGR_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. Animosity + InnerFury -> InnerFury enters Aggression -> triggers BOTH Animosity (+1 Str) & InnerFury (+4 TempStr, +4 Block)!
        var anim = combatState.CreateCard<Animosity>(player);
        await CardPileCmd.Add(anim, PileType.Hand);
        AutoTestAssert.True(anim.TryManualPlay(null), "Play Animosity");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        int blkBefore = player.Creature.Block;
        var fury = combatState.CreateCard<InnerFury>(player);
        await CardPileCmd.Add(fury, PileType.Hand);
        AutoTestAssert.True(fury.TryManualPlay(null), "Play InnerFury (enters Aggression)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(StanceHelper.IsInStance<AggressionStancePower>(player.Creature), "In Aggression Stance");
        AutoTestAssert.Equal(blkBefore + 4, player.Creature.Block, "InnerFury +4 Block on entering Aggression");
        AutoTestAssert.Equal(5, player.Creature.GetPowerAmount<StrengthPower>(), "Animosity (+1) + InnerFury TempStr (+4) = 5 Str");

        // 2. DarkLance draws 2 cards because we changed stances this turn!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var lance = combatState.CreateCard<DarkLance>(player);
        await CardPileCmd.Add(lance, PileType.Hand);
        AutoTestAssert.True(lance.TryManualPlay(enemy), "Play DarkLance");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, pcs.Hand.Cards.Count, "DarkLance drew 2 cards after stance change");

        // 3. Epiphany exits Aggression -> +2 Str (exit) + 1 (Animosity) + 4 (InnerFury TempStr) + 3 cards drawn!
        var ep = combatState.CreateCard<Epiphany>(player);
        await CardPileCmd.Add(ep, PileType.Hand);
        AutoTestAssert.True(ep.TryManualPlay(null), "Play Epiphany (exits Aggression)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(!StanceHelper.IsInStance<AggressionStancePower>(player.Creature), "Epiphany exited Aggression");

        // 4. FuriousAssault (3 hits + enters Aggression), Slam (Block = unblocked dmg), Vindicate (Rage), Decapitate (-4 Str this turn), TitansStrength, LunaticRage.
        var fa = combatState.CreateCard<FuriousAssault>(player);
        await CardPileCmd.Add(fa, PileType.Hand);
        AutoTestAssert.True(fa.TryManualPlay(enemy), "Play FuriousAssault");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(StanceHelper.IsInStance<AggressionStancePower>(player.Creature), "FuriousAssault entered Aggression");

        int blkBeforeSlam = player.Creature.Block;
        var slam = combatState.CreateCard<Slam>(player);
        await CardPileCmd.Add(slam, PileType.Hand);
        AutoTestAssert.True(slam.TryManualPlay(enemy), "Play Slam");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(player.Creature.Block > blkBeforeSlam, "Slam gained Block equal to unblocked damage");

        var vind = combatState.CreateCard<Vindicate>(player);
        await CardPileCmd.Add(vind, PileType.Hand);
        AutoTestAssert.True(vind.TryManualPlay(enemy), "Play Vindicate");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(3, player.Creature.GetPowerAmount<RagePower>(), "Vindicate applied Rage(3)");

        var decap = combatState.CreateCard<Decapitate>(player);
        await CardPileCmd.Add(decap, PileType.Hand);
        AutoTestAssert.True(decap.TryManualPlay(enemy), "Play Decapitate");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(-4, enemy.GetPowerAmount<StrengthPower>(), "Decapitate reduced enemy Str by 4");

        var titan = combatState.CreateCard<TitansStrength>(player);
        await CardPileCmd.Add(titan, PileType.Hand);
        AutoTestAssert.True(titan.TryManualPlay(null), "Play TitansStrength");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var lunatic = combatState.CreateCard<LunaticRage>(player);
        await CardPileCmd.Add(lunatic, PileType.Hand);
        AutoTestAssert.True(lunatic.TryManualPlay(null), "Play LunaticRage");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
    }

    private static async Task TestAlignmentPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_ALIGN_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. Glimpse (+3 Block per Ethereal drawn) + drawing Conjunction (8 Blk), Opposition (13 HP loss), Quincunx (-4 Str), Novile (+1 E), Square (draw 2), Trine (double next play)!
        var glimpse = combatState.CreateCard<Glimpse>(player);
        await CardPileCmd.Add(glimpse, PileType.Hand);
        AutoTestAssert.True(glimpse.TryManualPlay(null), "Play Glimpse");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Discard);

        await CardPileCmd.Add(combatState.CreateCard<Trine>(player), PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Add(combatState.CreateCard<Novile>(player), PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Add(combatState.CreateCard<Quincunx>(player), PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Add(combatState.CreateCard<Opposition>(player), PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Add(combatState.CreateCard<Conjunction>(player), PileType.Draw, CardPilePosition.Top);

        int blkBefore = player.Creature.Block;
        int hpBefore = enemy.CurrentHp;
        int energyBefore = pcs.Energy;
        await CardPileCmd.Draw(new ThrowingPlayerChoiceContext(), 5m, player);
        // 5 Ethereal cards drawn -> Glimpse gives 5*3=15 Block + Conjunction gives 8 Block = +23 Block!
        AutoTestAssert.Equal(blkBefore + 23, player.Creature.Block, "Conjunction (8) + 5x Glimpse (15) = +23 Block");
        AutoTestAssert.Equal(hpBefore - 13, enemy.CurrentHp, "Opposition dealt 13 HP loss on draw");
        AutoTestAssert.Equal(-4, enemy.GetPowerAmount<StrengthPower>(), "Quincunx reduced enemy Str by 4");
        AutoTestAssert.Equal(energyBefore + 1, pcs.Energy, "Novile granted +1 Energy on draw");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<TrinePower>(), "Trine granted TrinePower(1) on draw");

        // 2. TrinePower doubles next card played!
        var strike = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(strike, PileType.Hand);
        int hpBeforeTrine = enemy.CurrentHp;
        AutoTestAssert.True(strike.TryManualPlay(enemy), "Play Strike doubled by TrinePower");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeTrine - 12, enemy.CurrentHp, "TrinePower played Strike twice (12 dmg)");
        AutoTestAssert.Equal(0, player.Creature.GetPowerAmount<TrinePower>(), "TrinePower consumed");

        // 3. Square (draw 2 on draw), Divination, Remember, Alignment (X draw + discount).
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        await CardPileCmd.Add(combatState.CreateCard<Square>(player), PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Draw(new ThrowingPlayerChoiceContext(), 1m, player);
        AutoTestAssert.Equal(3, pcs.Hand.Cards.Count, "Drawing Square drew 2 additional cards (3 total)");

        var div = combatState.CreateCard<Divination>(player);
        await CardPileCmd.Add(div, PileType.Hand);
        AutoTestAssert.True(div.TryManualPlay(null), "Play Divination");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var rem = combatState.CreateCard<Remember>(player);
        await CardPileCmd.Add(rem, PileType.Hand);
        AutoTestAssert.True(rem.TryManualPlay(null), "Play Remember");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        if (pcs.Energy > 2) await PlayerCmd.LoseEnergy(pcs.Energy - 2, player);
        else if (pcs.Energy < 2) await PlayerCmd.GainEnergy(2 - pcs.Energy, player);
        var align = combatState.CreateCard<Packmaster.Cards.Alignment.Alignment>(player);
        await CardPileCmd.Add(align, PileType.Hand);
        AutoTestAssert.True(align.TryManualPlay(null), "Play Alignment at X=2");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(align), "Alignment exhausted");
    }

    private static async Task TestArcanaPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_ARCANA_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. TheFool (3 dmg + 3 Weak), Justice (7 Block per enemy), TheChariot (+4 Vigor on discard) + TheHermit (discard -> draw cost).
        var fool = combatState.CreateCard<TheFool>(player);
        await CardPileCmd.Add(fool, PileType.Hand);
        AutoTestAssert.True(fool.TryManualPlay(enemy), "Play TheFool");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(3, enemy.GetPowerAmount<WeakPower>(), "TheFool applied 3 Weak");

        var chariot = combatState.CreateCard<TheChariot>(player);
        await CardPileCmd.Add(chariot, PileType.Hand);
        AutoTestAssert.True(chariot.TryManualPlay(null), "Play TheChariot");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var cost2 = combatState.CreateCard<Packmaster.Cards.Rummage>(player);
        await CardPileCmd.Add(cost2, PileType.Hand);
        var hermit = combatState.CreateCard<TheHermit>(player);
        await CardPileCmd.Add(hermit, PileType.Hand);
        AutoTestAssert.True(hermit.TryManualPlay(null), "Play TheHermit discarding 2-cost card");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(4, player.Creature.GetPowerAmount<VigorPower>(), "TheChariot granted 4 Vigor on discard");
        AutoTestAssert.Equal(2, pcs.Hand.Cards.Count, "TheHermit drew 2 cards for discarding 2-cost card");

        // 2. TheHangedMan (4 HP loss per draw this turn) + Temperance (draw per exhausted card).
        var hanged = combatState.CreateCard<TheHangedMan>(player);
        await CardPileCmd.Add(hanged, PileType.Hand);
        AutoTestAssert.True(hanged.TryManualPlay(null), "Play TheHangedMan");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        int hpBeforeTemp = enemy.CurrentHp;
        int exhCount = pcs.ExhaustPile.Cards.Count; // TheFool + TheHermit = 2
        var temp = combatState.CreateCard<Temperance>(player);
        await CardPileCmd.Add(temp, PileType.Hand);
        AutoTestAssert.True(temp.TryManualPlay(null), "Play Temperance");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeTemp - 4 * exhCount, enemy.CurrentHp, "HangedPower dealt 4 HP loss per card drawn by Temperance");

        // 3. TheHierophant removes debuffs!
        await PowerCmd.Apply<WeakPower>(new ThrowingPlayerChoiceContext(), player.Creature, 2m, enemy, null);
        var hiero = combatState.CreateCard<TheHierophant>(player);
        await CardPileCmd.Add(hiero, PileType.Hand);
        AutoTestAssert.True(hiero.TryManualPlay(null), "Play TheHierophant");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(0, player.Creature.GetPowerAmount<WeakPower>(), "TheHierophant cleared Weak debuff");

        // 4. TheSun + Justice + Death (<= 10% MaxHp execute!) + TheTower (replays on kill!).
        var enemy2 = await CreatureCmd.Add<MegaCrit.Sts2.Core.Models.Monsters.Nibbit>(combatState);
        await CreatureCmd.SetMaxAndCurrentHp(enemy2, 100);
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), enemy2, 85m, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unblockable | MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, null, null, null);
        // enemy2 now at 15/100 HP -> Death (6 dmg -> 9/100 <= 10%) executes it!
        var death = combatState.CreateCard<Death>(player);
        await CardPileCmd.Add(death, PileType.Hand);
        AutoTestAssert.True(death.TryManualPlay(enemy2), "Play Death executing <=10% HP enemy");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(!enemy2.IsAlive, "Death executed enemy at <=10% Max HP");

        var enemy3 = await CreatureCmd.Add<MegaCrit.Sts2.Core.Models.Monsters.Nibbit>(combatState);
        await CreatureCmd.SetMaxAndCurrentHp(enemy3, 15);
        int hpMainBeforeTower = enemy.CurrentHp;
        var tower = combatState.CreateCard<TheTower>(player);
        await CardPileCmd.Add(tower, PileType.Hand);
        AutoTestAssert.True(tower.TryManualPlay(enemy3), "Play TheTower killing enemy3 and chaining onto main enemy");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(!enemy3.IsAlive, "TheTower killed enemy3");
        AutoTestAssert.True(enemy.CurrentHp < hpMainBeforeTower, "TheTower replayed a copy onto remaining enemy");

        var justice = combatState.CreateCard<Justice>(player);
        await CardPileCmd.Add(justice, PileType.Hand);
        AutoTestAssert.True(justice.TryManualPlay(null), "Play Justice");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var sun = combatState.CreateCard<TheSun>(player);
        await CardPileCmd.Add(sun, PileType.Hand);
        AutoTestAssert.True(sun.TryManualPlay(null), "Play TheSun");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(99, enemy.GetPowerAmount<VulnerablePower>(), "TheSun applied 99 Vulnerable to highest HP enemy");
    }

    private static async Task TestBlacksmithsPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_SMITH_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. BlacksmithsShield + Masterwork (super-upgrades a card 2 times!) + RedHotHammer (multi-upgradeable).
        var shield = combatState.CreateCard<BlacksmithsShield>(player);
        await CardPileCmd.Add(shield, PileType.Hand);
        AutoTestAssert.True(shield.TryManualPlay(null), "Play BlacksmithsShield");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var hammer = combatState.CreateCard<RedHotHammer>(player);
        await CardPileCmd.Add(hammer, PileType.Hand);
        var mw = combatState.CreateCard<Masterwork>(player);
        await CardPileCmd.Add(mw, PileType.Hand);
        AutoTestAssert.True(mw.TryManualPlay(null), "Play Masterwork on RedHotHammer");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, hammer.CurrentUpgradeLevel, "Masterwork upgraded RedHotHammer twice to +2");
        AutoTestAssert.Equal(16m, hammer.DynamicVars.Damage.BaseValue, "RedHotHammer+2 deals 16 dmg");

        int blkBeforeHammer = player.Creature.Block;
        AutoTestAssert.True(hammer.TryManualPlay(enemy), "Play RedHotHammer+2 triggering BlacksmithsShield");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blkBeforeHammer + 2, player.Creature.Block, "BlacksmithsShield granted 2 Block for +2 card");

        // 2. QuickFix, SharpeningSheath, CarelessSwing, SetUpShop, MastersStrike, ScrapMetal, HeartOfTheForge (Retain upgrades it!).
        var qf = combatState.CreateCard<QuickFix>(player);
        await CardPileCmd.Add(qf, PileType.Hand);
        AutoTestAssert.True(qf.TryManualPlay(null), "Play QuickFix");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var sheath = combatState.CreateCard<SharpeningSheath>(player);
        await CardPileCmd.Add(sheath, PileType.Hand);
        AutoTestAssert.True(sheath.TryManualPlay(null), "Play SharpeningSheath");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var careless = combatState.CreateCard<CarelessSwing>(player);
        await CardPileCmd.Add(careless, PileType.Hand);
        AutoTestAssert.True(careless.TryManualPlay(enemy), "Play CarelessSwing");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var shop = combatState.CreateCard<SetUpShop>(player);
        await CardPileCmd.Add(shop, PileType.Hand);
        AutoTestAssert.True(shop.TryManualPlay(null), "Play SetUpShop");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var scrap = combatState.CreateCard<ScrapMetal>(player);
        await CardPileCmd.Add(scrap, PileType.Hand);
        AutoTestAssert.True(scrap.TryManualPlay(null), "Play ScrapMetal");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var ms = combatState.CreateCard<MastersStrike>(player);
        await CardPileCmd.Add(ms, PileType.Hand);
        int hpBeforeMs = enemy.CurrentHp;
        AutoTestAssert.True(ms.TryManualPlay(enemy), "Play MastersStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.CurrentHp <= hpBeforeMs - 14, "MastersStrike scaled with upgrades across all piles");

        var forge = combatState.CreateCard<HeartOfTheForge>(player);
        await CardPileCmd.Add(forge, PileType.Hand);
        await EndTurnAndWaitForRoundAsync(player, 2);
        AutoTestAssert.Equal(1, forge.CurrentUpgradeLevel, "HeartOfTheForge upgraded when Retained at end of Turn 1");
        AutoTestAssert.Equal(2m, forge.DynamicVars.Energy.BaseValue, "HeartOfTheForge+1 grants 2 Energy");
    }

    private static async Task TestBoardGamePackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_BOARD_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. LevelUp (Advantage + 2D6 DicePower) + Reroller (benefits from Dice without consuming!) + FlickDice (consumes Dice then rolls D6!).
        var lvl = combatState.CreateCard<LevelUp>(player);
        await CardPileCmd.Add(lvl, PileType.Hand);
        AutoTestAssert.True(lvl.TryManualPlay(null), "Play LevelUp");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<AdvantagePower>(), "LevelUp Advantage(1)");
        int diceAfterLvl = player.Creature.GetPowerAmount<DicePower>();
        AutoTestAssert.True(diceAfterLvl is >= 2 and <= 12, $"LevelUp rolled 2D6 in [2,12], got {diceAfterLvl}");

        int hpBeforeReroll = enemy.CurrentHp;
        var reroller = combatState.CreateCard<Reroller>(player);
        await CardPileCmd.Add(reroller, PileType.Hand);
        AutoTestAssert.True(reroller.TryManualPlay(enemy), "Play Reroller (keeps DicePower)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeReroll - (8 + diceAfterLvl), enemy.CurrentHp, "Reroller dealt 8 + Dice damage");
        AutoTestAssert.Equal(diceAfterLvl, player.Creature.GetPowerAmount<DicePower>(), "Reroller did NOT consume DicePower");

        var flick = combatState.CreateCard<FlickDice>(player);
        await CardPileCmd.Add(flick, PileType.Hand);
        AutoTestAssert.True(flick.TryManualPlay(enemy), "Play FlickDice");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(player.Creature.GetPowerAmount<DicePower>() >= 1, "FlickDice rolled a new D6");

        // 2. RollToMove, D20, ThrowChips, PocketAce, PerceptionCheck.
        var rtm = combatState.CreateCard<RollToMove>(player);
        await CardPileCmd.Add(rtm, PileType.Hand);
        AutoTestAssert.True(rtm.TryManualPlay(null), "Play RollToMove");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var d20 = combatState.CreateCard<D20>(player);
        await CardPileCmd.Add(d20, PileType.Hand);
        AutoTestAssert.True(d20.TryManualPlay(null), "Play D20");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var pace = combatState.CreateCard<PocketAce>(player);
        await CardPileCmd.Add(pace, PileType.Hand);
        AutoTestAssert.True(pace.TryManualPlay(null), "Play PocketAce");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var pcheck = combatState.CreateCard<PerceptionCheck>(player);
        await CardPileCmd.Add(pcheck, PileType.Hand);
        AutoTestAssert.True(pcheck.TryManualPlay(null), "Play PerceptionCheck");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        if (pcs.Energy > 2) await PlayerCmd.LoseEnergy(pcs.Energy - 2, player);
        else if (pcs.Energy < 2) await PlayerCmd.GainEnergy(2 - pcs.Energy, player);
        var chips = combatState.CreateCard<ThrowChips>(player);
        await CardPileCmd.Add(chips, PileType.Hand);
        AutoTestAssert.True(chips.TryManualPlay(null), "Play ThrowChips at X=2");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        // 3. GoToJail+ (when drawn: JailPower(1) + 20 Gold + Exhaust; blocks Attacks!).
        int goldBeforeJail = player.Gold;
        var jail = combatState.CreateCard<GoToJail>(player);
        CardCmd.Upgrade(jail);
        await CardPileCmd.Add(jail, PileType.Draw, CardPilePosition.Top);
        await CardPileCmd.Draw(new ThrowingPlayerChoiceContext(), 1m, player);
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<JailPower>(), "GoToJail+ applied JailPower(1)");
        AutoTestAssert.Equal(goldBeforeJail + 20, player.Gold, "GoToJail+ granted 20 Gold");
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(jail), "GoToJail+ exhausted on draw");

        var blockedStrike = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(blockedStrike, PileType.Hand);
        AutoTestAssert.True(!blockedStrike.CanPlay(), "JailPower prevented playing Attacks");

        // 4. Remove JailPower & test AllIn (30 dmg + draw 3 + 3 Energy + SkipNextTurnPower -> skips Turn 2!).
        await PowerCmd.Remove(player.Creature.GetPower<JailPower>()!);
        await PlayerCmd.GainEnergy(5, player);
        var allIn = combatState.CreateCard<AllIn>(player);
        await CardPileCmd.Add(allIn, PileType.Hand);
        AutoTestAssert.True(allIn.TryManualPlay(enemy), "Play AllIn");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<SkipNextTurnPower>(), "AllIn applied SkipNextTurnPower(1)");
    }
}
