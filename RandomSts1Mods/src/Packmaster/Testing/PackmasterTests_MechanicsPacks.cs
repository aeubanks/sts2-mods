using Downfall.Core;
using MegaCrit.Sts2.Core.AutoSlay.Helpers;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.TestSupport;
using Packmaster.Cards;
using Packmaster.Cards.Aggression;
using Packmaster.Cards.Alignment;
using Packmaster.Cards.Arcana;
using Packmaster.Cards.Blacksmiths;
using Packmaster.Cards.BoardGame;
using Packmaster.Cards.Creativity;
using Packmaster.Cards.GoWithTheFlow;
using Packmaster.Cards.Marisa;
using Packmaster.Cards.Prismatic;
using Packmaster.Cards.Replicators;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    private sealed class SelectMaxCardsSelector : ICardSelector
    {
        private readonly AutoSlayCardSelector _fallback = new(new Rng(1));

        public Task<IEnumerable<CardModel>> GetSelectedCards(
            IEnumerable<CardModel> options,
            int minSelect,
            int maxSelect)
        {
            return Task.FromResult<IEnumerable<CardModel>>(options.Take(maxSelect).ToList());
        }

        public CardRewardSelection GetSelectedCardReward(
            IReadOnlyList<CardCreationResult> options,
            IReadOnlyList<CardRewardAlternative> alternatives)
        {
            return _fallback.GetSelectedCardReward(options, alternatives);
        }
    }

    private static void RegisterMechanicsPackTests(List<(string Name, Func<Task> Run)> tests)
    {
        tests.Add(("AggressionPackInCombat", TestAggressionPackInCombat));
        tests.Add(("AlignmentPackInCombat", TestAlignmentPackInCombat));
        tests.Add(("ArcanaPackInCombat", TestArcanaPackInCombat));
        tests.Add(("BlacksmithsPackInCombat", TestBlacksmithsPackInCombat));
        tests.Add(("BoardGamePackInCombat", TestBoardGamePackInCombat));
        tests.Add(("CreativityPackInCombat", TestCreativityPackInCombat));
        tests.Add(("GoWithTheFlowPackInCombat", TestGoWithTheFlowPackInCombat));
        tests.Add(("MarisaPackInCombat", TestMarisaPackInCombat));
        tests.Add(("PrismaticPackInCombat", TestPrismaticPackInCombat));
        tests.Add(("ReplicatorsPackInCombat", TestReplicatorsPackInCombat));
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

        // 1b. Masterwork on already-upgraded MaxUpgradeLevel==1 card (MagnumOpus+):
        //     must NEVER exceed MaxUpgradeLevel (prevents MintySpire2/FromSerializable crash) while still applying upgrades + title!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var magnum = combatState.CreateCard<Packmaster.Cards.BardInspire.MagnumOpus>(player);
        CardCmd.Upgrade(magnum); // MagnumOpus+ (CurrentUpgradeLevel=1, MaxUpgradeLevel=1, Cost=1)
        await CardPileCmd.Add(magnum, PileType.Hand);
        var mw2 = combatState.CreateCard<Masterwork>(player);
        await CardPileCmd.Add(mw2, PileType.Hand);
        AutoTestAssert.True(mw2.TryManualPlay(null), "Play Masterwork on MagnumOpus+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, magnum.CurrentUpgradeLevel, "MagnumOpus+3 keeps CurrentUpgradeLevel <= MaxUpgradeLevel (1)");
        AutoTestAssert.Equal(3, PackmasterCardModifiers.GetEffectiveUpgradeLevel(magnum), "MagnumOpus+3 effective upgrade level is 3");
        AutoTestAssert.Equal("Magnum Opus+3", magnum.Title, "MagnumOpus+3 displays +3 title");
        AutoTestAssert.Equal(0, magnum.EnergyCost.GetAmountToSpend(), "MagnumOpus+3 cost reduced cleanly to 0");
        // Verify canonical clone can be upgraded CurrentUpgradeLevel times without throwing (MintySpire2 HighlightModifiedCardNames invariant).
        var canonicalClone = (CardModel)ModelDb.Card<Packmaster.Cards.BardInspire.MagnumOpus>().MutableClone();
        for (int u = 0; u < magnum.CurrentUpgradeLevel; u++)
        {
            canonicalClone.UpgradeInternal(silent: true);
            canonicalClone.FinalizeUpgradeInternal();
        }
        int blkBeforeMagnum = player.Creature.Block;
        AutoTestAssert.True(magnum.TryManualPlay(null), "Play Masterwork-upgraded MagnumOpus+3");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blkBeforeMagnum + 3, player.Creature.Block, "BlacksmithsShield granted 3 Block for effective +3 MagnumOpus");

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

    private static async Task TestCreativityPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_CREA_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // Clear initial hand for clean assertions.
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. MakeshiftShield (2 Block on create) + MakeshiftSword (3 Vigor on create) + Firewall (exhausts Status).
        var mShield = combatState.CreateCard<MakeshiftShield>(player);
        var mSword = combatState.CreateCard<MakeshiftSword>(player);
        var firewall = combatState.CreateCard<Firewall>(player);
        await CardPileCmd.Add(mShield, PileType.Hand);
        await CardPileCmd.Add(mSword, PileType.Hand);
        await CardPileCmd.Add(firewall, PileType.Hand);
        AutoTestAssert.True(mShield.TryManualPlay(null), "Play MakeshiftShield");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(mSword.TryManualPlay(null), "Play MakeshiftSword");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(firewall.TryManualPlay(null), "Play Firewall");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        // 2. BarrierBeacon -> 7 Block + creates another BarrierBeacon in hand -> triggers MakeshiftShield (+2 Block) & MakeshiftSword (+3 Vigor)!
        int blkBefore = player.Creature.Block;
        var beacon = combatState.CreateCard<BarrierBeacon>(player);
        await CardPileCmd.Add(beacon, PileType.Hand);
        AutoTestAssert.True(beacon.TryManualPlay(null), "Play BarrierBeacon");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blkBefore + 9, player.Creature.Block, "BarrierBeacon 7 + MakeshiftShield 2 Block");
        AutoTestAssert.Equal(3, player.Creature.GetPowerAmount<VigorPower>(), "MakeshiftSword granted 3 Vigor");
        AutoTestAssert.True(pcs.Hand.Cards.OfType<BarrierBeacon>().Any(), "BarrierBeacon created copy in Hand");
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(beacon), "Original BarrierBeacon exhausted");

        // 3. Firewall auto-exhausts newly created Status (Dazed).
        var dazed = combatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Dazed>(player);
        await CardPileCmd.AddGeneratedCardToCombat(dazed, PileType.Discard, player);
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(dazed), "Firewall auto-exhausted created Dazed");

        // 4. CraftyMove (card was created this turn -> +1 Energy, Draw 1).
        int handBeforeCrafty = pcs.Hand.Cards.Count;
        var crafty = combatState.CreateCard<CraftyMove>(player);
        await CardPileCmd.Add(crafty, PileType.Hand);
        int energyBeforeCrafty = pcs.Energy;
        AutoTestAssert.True(crafty.TryManualPlay(enemy), "Play CraftyMove");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // Paid 1E, gained 1E back!
        AutoTestAssert.Equal(energyBeforeCrafty, pcs.Energy, "CraftyMove refunded 1 Energy");
        AutoTestAssert.Equal(handBeforeCrafty + 1, pcs.Hand.Cards.Count, "CraftyMove drew 1 card");

        // Clear hand to stay well below 10.
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 5. AccumulativeStrike scales with created cards (2 created so far -> 8 + 2*2 = 12 dmg; note Vigor already spent on CraftyMove).
        int createdSoFar = PackmasterCombatTrackers.CountCreatedCardsThisCombat(player);
        AutoTestAssert.True(createdSoFar >= 2, $"Expected >=2 created cards, got {createdSoFar}");
        int hpBeforeAccum = enemy.CurrentHp;
        var accum = combatState.CreateCard<AccumulativeStrike>(player);
        await CardPileCmd.Add(accum, PileType.Hand);
        int vigorNow = player.Creature.GetPowerAmount<VigorPower>();
        AutoTestAssert.True(accum.TryManualPlay(enemy), "Play AccumulativeStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeAccum - (8 + 2 * createdSoFar + vigorNow), enemy.CurrentHp, "AccumulativeStrike scaled with created cards");

        // 6. Souvenirs, Mimicry, StrikingStrike, PaintBrush+.
        var souv = combatState.CreateCard<Souvenirs>(player);
        await CardPileCmd.Add(souv, PileType.Hand);
        AutoTestAssert.True(souv.TryManualPlay(null), "Play Souvenirs");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Any(c => c is PmSmite or PmSafety), "Souvenirs created PmSmite or PmSafety");

        var mimicry = combatState.CreateCard<Mimicry>(player);
        await CardPileCmd.Add(mimicry, PileType.Hand);
        AutoTestAssert.True(mimicry.TryManualPlay(null), "Play Mimicry");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var sStrike = combatState.CreateCard<StrikingStrike>(player);
        await CardPileCmd.Add(sStrike, PileType.Hand);
        AutoTestAssert.True(sStrike.TryManualPlay(enemy), "Play StrikingStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var brush = combatState.CreateCard<PaintBrush>(player);
        CardCmd.Upgrade(brush);
        await CardPileCmd.Add(brush, PileType.Hand);
        AutoTestAssert.True(brush.TryManualPlay(null), "Play PaintBrush+ (use 1/2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(brush), "PaintBrush+ went to Discard on use 1/2");
    }

    private static async Task TestGoWithTheFlowPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_FLOW_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // Force selector to discard all available cards during Flow tests.
        _activeCardSelector = new SelectMaxCardsSelector();

        // Clear hand and stage exact cards for Flow.
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. Aqueducts + ReleaseValve + HighTide in Discard.
        var aqueducts = combatState.CreateCard<Aqueducts>(player);
        var rValve = combatState.CreateCard<ReleaseValve>(player);
        var highTide = combatState.CreateCard<HighTide>(player);
        await CardPileCmd.Add(aqueducts, PileType.Hand);
        await CardPileCmd.Add(rValve, PileType.Hand);
        await CardPileCmd.Add(highTide, PileType.Discard);

        AutoTestAssert.True(aqueducts.TryManualPlay(null), "Play Aqueducts");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(rValve.TryManualPlay(enemy), "Play ReleaseValve");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(4, enemy.GetPowerAmount<ReleaseValvePower>(), "ReleaseValvePower(4) applied");

        // 2. Stage 2 cards in hand (Hail + StormFront), then play Cascade (Flow discards 2 -> +6 Block, ReleaseValve deals 2*4=8 dmg, FlowPower(1), Hail hits++ to 2, StormFront returns to Hand with 40 dmg, HighTide returns from Discard to Hand!).
        var hail = combatState.CreateCard<Hail>(player);
        var stormFront = combatState.CreateCard<StormFront>(player);
        var cascade = combatState.CreateCard<Cascade>(player);
        await CardPileCmd.Add(hail, PileType.Hand);
        await CardPileCmd.Add(stormFront, PileType.Hand);
        await CardPileCmd.Add(cascade, PileType.Hand);

        int blkBefore = player.Creature.Block;
        int hpBefore = enemy.CurrentHp;
        AutoTestAssert.True(cascade.TryManualPlay(null), "Play Cascade");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        AutoTestAssert.Equal(blkBefore + 6, player.Creature.Block, "Cascade gained 2*3=6 Block");
        AutoTestAssert.Equal(hpBefore - 8, enemy.CurrentHp, "ReleaseValve dealt 2*4=8 dmg on Flow");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<FlowPower>(), "FlowPower(1) from discarding 2 cards");
        AutoTestAssert.True(pcs.Hand.Cards.Contains(stormFront), "StormFront returned to Hand when discarded");
        AutoTestAssert.Equal(40m, stormFront.DynamicVars.Damage.BaseValue, "StormFront gained +10 dmg (30->40)");
        AutoTestAssert.True(pcs.Hand.Cards.Contains(highTide), "HighTide returned from Discard to Hand on Flow");
        AutoTestAssert.Equal(2, hail.DynamicVars.Repeat.IntValue, "Hail repeat incremented to 2 after discard");

        // 3. Play Hail from hand -> hits 2 times for 9*2=18 dmg!
        await CardPileCmd.Add(hail, PileType.Hand);
        int hpBeforeHail = enemy.CurrentHp;
        AutoTestAssert.True(hail.TryManualPlay(enemy), "Play Hail (2 hits)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeHail - 18, enemy.CurrentHp, "Hail dealt 9*2=18 dmg");

        // 4. Play Reservoir -> discards remaining cards and draws same count -> triggers AqueductsPower!
        int hpBeforeRes = enemy.CurrentHp;
        var res = combatState.CreateCard<Reservoir>(player);
        await CardPileCmd.Add(res, PileType.Hand);
        AutoTestAssert.True(res.TryManualPlay(null), "Play Reservoir");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.CurrentHp < hpBeforeRes, "Reservoir Flow + extra draws dealt ReleaseValve + Aqueducts dmg");

        // 5. Hydraulics, IcyFloe, Pneumatics -> verify EnergyNextTurnPower & PneumaticsPower.
        // Add one card at a time so Hydraulics' Flow does not discard IcyFloe/Pneumatics!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var hyd = combatState.CreateCard<Hydraulics>(player);
        await CardPileCmd.Add(hyd, PileType.Hand);
        AutoTestAssert.True(hyd.TryManualPlay(enemy), "Play Hydraulics");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var icy = combatState.CreateCard<IcyFloe>(player);
        await CardPileCmd.Add(icy, PileType.Hand);
        AutoTestAssert.True(icy.TryManualPlay(null), "Play IcyFloe");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<EnergyNextTurnPower>(), "IcyFloe applied EnergyNextTurnPower(2)");

        var pneu = combatState.CreateCard<Pneumatics>(player);
        await CardPileCmd.Add(pneu, PileType.Hand);
        AutoTestAssert.True(pneu.TryManualPlay(null), "Play Pneumatics");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<PneumaticsPower>(), "Pneumatics applied PneumaticsPower(1)");
    }

    private static async Task TestMarisaPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_MARI_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. BlazingStar (+2 TempStr, FreeAmplifyPower(1)) -> CasketOfStars amplified for FREE (+1 StarCasket, +3 Plating)!
        var blazing = combatState.CreateCard<BlazingStar>(player);
        var casket = combatState.CreateCard<CasketOfStars>(player);
        await CardPileCmd.Add(blazing, PileType.Hand);
        await CardPileCmd.Add(casket, PileType.Hand);

        AutoTestAssert.True(blazing.TryManualPlay(null), "Play BlazingStar");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<FreeAmplifyPower>(), "BlazingStar granted FreeAmplify(1)");

        int energyBeforeCasket = pcs.Energy;
        AutoTestAssert.True(casket.TryManualPlay(null), "Play CasketOfStars (free amplify)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(energyBeforeCasket - 1, pcs.Energy, "CasketOfStars only spent base 1E thanks to FreeAmplify");
        AutoTestAssert.Equal(0, player.Creature.GetPowerAmount<FreeAmplifyPower>(), "FreeAmplify consumed");
        AutoTestAssert.Equal(3, player.Creature.GetPowerAmount<PlatingPower>(), "CasketOfStars amplified for 3 Plating");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<StarCasketPower>(), "CasketOfStars applied StarCasketPower(1)");
        AutoTestAssert.True(PackmasterCombatTrackers.HasAmplifiedThisTurn(player), "Amplified tracked this turn");

        // 2. GrandCross costs 0 because we Amplified this turn!
        var gCross = combatState.CreateCard<GrandCross>(player);
        await CardPileCmd.Add(gCross, PileType.Hand);
        AutoTestAssert.Equal(0, gCross.EnergyCost.GetResolved(), "GrandCross costs 0 after Amplifying this turn");
        int energyBeforeGC = pcs.Energy;
        AutoTestAssert.True(gCross.TryManualPlay(enemy), "Play GrandCross for 0E");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(energyBeforeGC, pcs.Energy, "GrandCross spent 0E");

        // 3. GalacticHalo (3 ChargeUp + Amplify 2E -> 12 Block -> triggers StarCasketPower for +1 ChargeUp = 4) + RisingStrike + UltimateShortwave -> reach >=6 ChargeUp!
        // Put EscapeVelocity in Discard so consuming ChargeUp returns it to Hand!
        var escVel = combatState.CreateCard<EscapeVelocity>(player);
        await CardPileCmd.Add(escVel, PileType.Discard);

        var halo = combatState.CreateCard<GalacticHalo>(player);
        await CardPileCmd.Add(halo, PileType.Hand);
        AutoTestAssert.True(halo.TryManualPlay(null), "Play GalacticHalo (amplified)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(4, player.Creature.GetPowerAmount<ChargeUpPower>(), "GalacticHalo (3) + StarCasket (1) = 4 ChargeUp");

        var shortwave = combatState.CreateCard<UltimateShortwave>(player);
        CardCmd.Upgrade(shortwave); // +1E, +3 ChargeUp -> total 7 ChargeUp! Amplifies to scale +1/+1!
        await CardPileCmd.Add(shortwave, PileType.Hand);
        AutoTestAssert.True(shortwave.TryManualPlay(null), "Play UltimateShortwave+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(7, player.Creature.GetPowerAmount<ChargeUpPower>(), "Now at 7 ChargeUp (>=6)");
        AutoTestAssert.Equal(2, shortwave.DynamicVars["EnergyGain"].IntValue, "UltimateShortwave+ scaled EnergyGain to 2");

        // 4. MasterSpark amplified (17 base + 2 Str = 19, doubled by ChargeUp >= 6 -> 38 dmg!) & consumes 6 ChargeUp -> returns EscapeVelocity to Hand!
        int hpBeforeSpark = enemy.CurrentHp;
        var spark = combatState.CreateCard<MasterSpark>(player);
        await CardPileCmd.Add(spark, PileType.Hand);
        AutoTestAssert.True(spark.TryManualPlay(null), "Play MasterSpark (amplified + ChargeUp doubled)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeSpark - 38, enemy.CurrentHp, "MasterSpark dealt (17+2)*2 = 38 dmg");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<ChargeUpPower>(), "ChargeUp consumed 6 (7->1)");
        AutoTestAssert.True(pcs.Hand.Cards.Contains(escVel), "EscapeVelocity returned from Discard to Hand on ChargeUp consume");

        // 5. LuminousStrike (amplified -> applies Ignite), RisingStrike, EventHorizon.
        var lum = combatState.CreateCard<LuminousStrike>(player);
        var rising = combatState.CreateCard<RisingStrike>(player);
        var horizon = combatState.CreateCard<EventHorizon>(player);
        await CardPileCmd.Add(lum, PileType.Hand);
        await CardPileCmd.Add(rising, PileType.Hand);
        await CardPileCmd.Add(horizon, PileType.Hand);
        AutoTestAssert.True(lum.TryManualPlay(enemy), "Play LuminousStrike (amplified)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.GetPowerAmount<IgnitePower>() > 0, "LuminousStrike applied IgnitePower");
        AutoTestAssert.True(rising.TryManualPlay(enemy), "Play RisingStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<BuildingChargePower>(), "RisingStrike applied BuildingChargePower");
        AutoTestAssert.True(horizon.TryManualPlay(null), "Play EventHorizon");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(8, player.Creature.GetPowerAmount<EventHorizonPower>(), "EventHorizon applied EventHorizonPower(8)");
    }

    private static async Task TestPrismaticPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_PRIS_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. QuirionDryad -> playing Packmaster card (+1 Str/+1 Dex), then Shiv (+1 Str/+1 Dex -> 2/2)!
        var dryad = combatState.CreateCard<QuirionDryad>(player);
        await CardPileCmd.Add(dryad, PileType.Hand);
        AutoTestAssert.True(dryad.TryManualPlay(null), "Play QuirionDryad");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // Playing QuirionDryad itself triggers AfterCardPlayed on QuirionDryadPower (Packmaster pool -> +1/+1) OR SwordAndDagger does!
        var sad = combatState.CreateCard<SwordAndDagger>(player);
        await CardPileCmd.Add(sad, PileType.Hand);
        AutoTestAssert.True(sad.TryManualPlay(enemy), "Play SwordAndDagger");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        var shiv = pcs.Hand.Cards.OfType<MegaCrit.Sts2.Core.Models.Cards.Shiv>().FirstOrDefault();
        AutoTestAssert.NotNull(shiv, "SwordAndDagger created a Shiv in Hand");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<StrengthPower>(), "QuirionDryad triggered once for Packmaster pool");

        AutoTestAssert.True(shiv!.TryManualPlay(enemy), "Play Shiv (different color)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<StrengthPower>(), "QuirionDryad triggered again for Shiv's pool (+2 Str)");
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<DexterityPower>(), "QuirionDryad +2 Dex");
        AutoTestAssert.True(PrismaticHelper.HasPlayedDifferentColorThisTurn(player), "Different-color card tracked this turn");

        // 2. PrismaticBarrier -> gains Block + 2 Plating AND Exhausts because different color was played this turn!
        var pBar = combatState.CreateCard<PrismaticBarrier>(player);
        await CardPileCmd.Add(pBar, PileType.Hand);
        AutoTestAssert.True(pBar.TryManualPlay(null), "Play PrismaticBarrier");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<PlatingPower>(), "PrismaticBarrier granted 2 Plating");
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(pBar), "PrismaticBarrier exhausted after different-color bonus");

        // 3. ExoticKnowledge draws 2 + 2 = 4 cards!
        int handBeforeEK = pcs.Hand.Cards.Count;
        var ek = combatState.CreateCard<ExoticKnowledge>(player);
        await CardPileCmd.Add(ek, PileType.Hand);
        AutoTestAssert.True(ek.TryManualPlay(null), "Play ExoticKnowledge");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(handBeforeEK + 4, pcs.Hand.Cards.Count, "ExoticKnowledge drew 4 cards");

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 4. ShimmeringStrike scales with different-color cards played (1 so far -> 6 + 1 + 2 Str = 9 dmg).
        int hpBeforeShim = enemy.CurrentHp;
        var shim = combatState.CreateCard<ShimmeringStrike>(player);
        await CardPileCmd.Add(shim, PileType.Hand);
        AutoTestAssert.True(shim.TryManualPlay(enemy), "Play ShimmeringStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeShim - 9, enemy.CurrentHp, "ShimmeringStrike dealt 6 + 1 off-color + 2 Str = 9 dmg");

        // 5. ManyAsOne retrieves off-color card from Discard!
        var offColorDiscard = combatState.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Uppercut>(player);
        await CardPileCmd.Add(offColorDiscard, PileType.Discard);
        var mao = combatState.CreateCard<ManyAsOne>(player);
        await CardPileCmd.Add(mao, PileType.Hand);
        AutoTestAssert.True(mao.TryManualPlay(enemy), "Play ManyAsOne");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Contains(offColorDiscard), "ManyAsOne pulled off-color Uppercut from Discard to Hand");

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 6. GrabBag, ChoiceCut, PremiumSelection, FlawlessPrism.
        var grab = combatState.CreateCard<GrabBag>(player);
        await CardPileCmd.Add(grab, PileType.Hand);
        AutoTestAssert.True(grab.TryManualPlay(null), "Play GrabBag");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(4, pcs.Hand.Cards.Count, "GrabBag added 4 different-color cards");

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var cCut = combatState.CreateCard<ChoiceCut>(player);
        var prem = combatState.CreateCard<PremiumSelection>(player);
        var prism = combatState.CreateCard<FlawlessPrism>(player);
        await CardPileCmd.Add(cCut, PileType.Hand);
        await CardPileCmd.Add(prem, PileType.Hand);
        await CardPileCmd.Add(prism, PileType.Hand);
        AutoTestAssert.True(cCut.TryManualPlay(null), "Play ChoiceCut");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(prem.TryManualPlay(null), "Play PremiumSelection");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(prism.TryManualPlay(null), "Play FlawlessPrism");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<FlawlessPrismPower>(), "FlawlessPrismPower(1) applied");
    }

    private static async Task TestReplicatorsPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_REPL_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        // 1. IterativeDesign (+3 Block on created card or Duplication) + Preparation copies a Strike in Hand -> playing copy grants 3 Block!
        var iter = combatState.CreateCard<IterativeDesign>(player);
        await CardPileCmd.Add(iter, PileType.Hand);
        AutoTestAssert.True(iter.TryManualPlay(null), "Play IterativeDesign");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var origStrike = combatState.CreateCard<PackmasterStrike>(player);
        var prep = combatState.CreateCard<Preparation>(player);
        await CardPileCmd.Add(origStrike, PileType.Hand);
        await CardPileCmd.Add(prep, PileType.Hand);
        AutoTestAssert.True(prep.TryManualPlay(null), "Play Preparation");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, pcs.Hand.Cards.OfType<PackmasterStrike>().Count(), "Preparation copied Strike into Hand");

        var copiedStrike = pcs.Hand.Cards.OfType<PackmasterStrike>().First(c => c != origStrike);
        int blkBeforeCopy = player.Creature.Block;
        AutoTestAssert.True(copiedStrike.TryManualPlay(enemy), "Play created Strike copy");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blkBeforeCopy + 3, player.Creature.Block, "IterativeDesign granted 3 Block for created card");

        // 2. Xpansion at X=2 -> DuplicationPackmasterPower(2) -> next Strike plays twice!
        if (pcs.Energy > 2) await PlayerCmd.LoseEnergy(pcs.Energy - 2, player);
        else if (pcs.Energy < 2) await PlayerCmd.GainEnergy(2 - pcs.Energy, player);
        var xp = combatState.CreateCard<Xpansion>(player);
        await CardPileCmd.Add(xp, PileType.Hand);
        AutoTestAssert.True(xp.TryManualPlay(null), "Play Xpansion at X=2");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<DuplicationPackmasterPower>(), "Xpansion applied Duplication(2)");

        await PlayerCmd.GainEnergy(10, player);
        int hpBeforeDup = enemy.CurrentHp;
        AutoTestAssert.True(origStrike.TryManualPlay(enemy), "Play Strike with Duplication(2)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeDup - 12, enemy.CurrentHp, "Duplication played Strike twice (12 dmg)");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<DuplicationPackmasterPower>(), "Duplication decremented 2->1");
        // Remove remaining Duplication for clean arithmetic below.
        await PowerCmd.Remove(player.Creature.GetPower<DuplicationPackmasterPower>()!);

        // 3. EnergyDrink (+8 Temp HP + EnergyDrinkPower) + ExperimentalMerge (shuffles >=10 cards from Discard into Draw -> grants Duplication!).
        var eDrink = combatState.CreateCard<EnergyDrink>(player);
        await CardPileCmd.Add(eDrink, PileType.Hand);
        AutoTestAssert.True(eDrink.TryManualPlay(null), "Play EnergyDrink");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(8, player.Creature.GetPowerAmount<DownfallTempHpPower>(), "EnergyDrink granted 8 Temp HP");

        for (int i = 0; i < 10; i++)
            await CardPileCmd.Add(combatState.CreateCard<PackmasterDefend>(player), PileType.Discard);

        var merge = combatState.CreateCard<ExperimentalMerge>(player);
        await CardPileCmd.Add(merge, PileType.Hand);
        AutoTestAssert.True(merge.TryManualPlay(null), "Play ExperimentalMerge");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(player.Creature.GetPowerAmount<DuplicationPackmasterPower>() >= 1, "EnergyDrink triggered Duplication after shuffling 10+ cards");
        await PowerCmd.Remove(player.Creature.GetPower<DuplicationPackmasterPower>()!);

        // 4. FrontloadedBash (scales with DrawPile / 3).
        int expectedFB = 6 + pcs.DrawPile.Cards.Count / 3;
        int hpBeforeFB = enemy.CurrentHp;
        var fb = combatState.CreateCard<FrontloadedBash>(player);
        await CardPileCmd.Add(fb, PileType.Hand);
        AutoTestAssert.True(fb.TryManualPlay(enemy), "Play FrontloadedBash");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeFB - expectedFB, enemy.CurrentHp, $"FrontloadedBash dealt {expectedFB} dmg");

        // 5. SmallAdaptation, ExhaustiveWork, MagicHand, ReduceOverhead!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);

        var sAdapt = combatState.CreateCard<SmallAdaptation>(player);
        var eWork = combatState.CreateCard<ExhaustiveWork>(player);
        var mHand = combatState.CreateCard<MagicHand>(player);
        await CardPileCmd.Add(combatState.CreateCard<PackmasterStrike>(player), PileType.Hand);
        await CardPileCmd.Add(sAdapt, PileType.Hand);
        AutoTestAssert.True(sAdapt.TryManualPlay(null), "Play SmallAdaptation");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        await CardPileCmd.Add(eWork, PileType.Hand);
        AutoTestAssert.True(eWork.TryManualPlay(null), "Play ExhaustiveWork");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        await CardPileCmd.Add(mHand, PileType.Hand);
        AutoTestAssert.True(mHand.TryManualPlay(null), "Play MagicHand");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        // 6. ReduceOverhead exhausts ALL duplicates (we added 10+ Defends & multiple Strikes!) and deals 7 dmg each!
        int hpBeforeRO = enemy.CurrentHp;
        var ro = combatState.CreateCard<ReduceOverhead>(player);
        await CardPileCmd.Add(ro, PileType.Hand);
        AutoTestAssert.True(ro.TryManualPlay(enemy), "Play ReduceOverhead");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.CurrentHp <= hpBeforeRO - 70, $"ReduceOverhead dealt >=70 dmg for duplicates, hp delta={hpBeforeRO - enemy.CurrentHp}");
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(ro), "ReduceOverhead exhausted");
    }
}
