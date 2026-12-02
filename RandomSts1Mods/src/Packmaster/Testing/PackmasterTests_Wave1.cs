using Downfall.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using Packmaster.Cards;
using Packmaster.Cards.BardInspire;
using Packmaster.Cards.Basics;
using Packmaster.Cards.Bellord;
using Packmaster.Cards.Claw;
using Packmaster.Cards.Strikes;
using Packmaster.Core;
using Packmaster.Potions;
using Packmaster.Powers;
using PmMidnight = Packmaster.Cards.Bellord.Midnight;
using PmRummage = Packmaster.Cards.Rummage;

namespace Packmaster.Testing;

internal static partial class PackmasterAutoTestRunner
{
    private static void RegisterWave1Tests(List<(string Name, Func<Task> Run)> tests)
    {
        tests.Add(("BasicsPackInCombat", TestBasicsPackInCombat));
        tests.Add(("StrikesPackInCombat", TestStrikesPackInCombat));
        tests.Add(("ClawPackInCombat", TestClawPackInCombat));
        tests.Add(("BardInspirePackInCombat", TestBardInspirePackInCombat));
        tests.Add(("BellordPackInCombat", TestBellordPackInCombat));
    }

    private static async Task PrepCombatArenaAsync(
        MegaCrit.Sts2.Core.Entities.Players.Player player,
        MegaCrit.Sts2.Core.Combat.CombatState combatState,
        int minEnemyHp = 300,
        int energy = 20)
    {
        var pcs = player.PlayerCombatState!;
        if (pcs.Energy < energy)
            await PlayerCmd.GainEnergy(energy - pcs.Energy, player);
        await CreatureCmd.GainBlock(player.Creature, 40m, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, null);
        foreach (var e in combatState.HittableEnemies)
        {
            if (e.CurrentHp < minEnemyHp)
            {
                await CreatureCmd.SetMaxAndCurrentHp(e, minEnemyHp);
            }
        }
    }

    private static async Task TestBasicsPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_BASICS_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. FamiliarKit Pickup -> adds Bash, Survivor, Zap to Deck + playing grants 2 Str, 2 Dex, 1 Focus.
        int deckBefore = player.Deck.Cards.Count;
        var fkDeck = player.RunState.CreateCard<FamiliarKit>(player);
        await CardPileCmd.Add(fkDeck, PileType.Deck);
        AutoTestAssert.Equal(deckBefore + 4, player.Deck.Cards.Count, "FamiliarKit Pickup added FamiliarKit + Bash + Survivor + Zap");
        AutoTestAssert.True(player.Deck.Cards.Any(c => c is Bash), "FamiliarKit added Bash");
        AutoTestAssert.True(player.Deck.Cards.Any(c => c is Survivor), "FamiliarKit added Survivor");
        AutoTestAssert.True(player.Deck.Cards.Any(c => c is Zap), "FamiliarKit added Zap");

        var fkCombat = combatState.CreateCard<FamiliarKit>(player);
        await CardPileCmd.Add(fkCombat, PileType.Hand);
        AutoTestAssert.True(fkCombat.TryManualPlay(null), "Play FamiliarKit");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<StrengthPower>(), "FamiliarKit +2 Str");
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<DexterityPower>(), "FamiliarKit +2 Dex");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<FocusPower>(), "FamiliarKit +1 Focus");

        // Reset Str/Dex to 0 for clean arithmetic on remaining cards.
        await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), player.Creature, -2m, player.Creature, null);
        await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), player.Creature, -2m, player.Creature, null);

        // 2. OckhamsRazor + BasicWave (counts as Basic -> triggers OckhamsPower AND plays Defend + Strike!).
        var ockham = combatState.CreateCard<OckhamsRazor>(player);
        await CardPileCmd.Add(ockham, PileType.Hand);
        AutoTestAssert.True(ockham.TryManualPlay(null), "Play OckhamsRazor");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<OckhamsPower>(), "OckhamsPower(2)");

        int blockBeforeWave = player.Creature.Block;
        int hpBeforeWave = enemy.CurrentHp;
        var basicWave = combatState.CreateCard<BasicWave>(player);
        CardCmd.Upgrade(basicWave);
        await CardPileCmd.Add(basicWave, PileType.Hand);
        AutoTestAssert.True(basicWave.TryManualPlay(enemy), "Play BasicWave+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // Defend+ (8 block), Strike+ (9 dmg), plus OckhamsPower triggered for Defend+, Strike+, AND BasicWave+ (3*2=6)!
        AutoTestAssert.Equal(blockBeforeWave + 8, player.Creature.Block, "BasicWave+ played Defend+ for 8 Block");
        AutoTestAssert.Equal(hpBeforeWave - 9 - 6, enemy.CurrentHp, "BasicWave+ played Strike+ (9) + 3x OckhamsPower (6)");

        // 3. BasicHit -> adds Strike+5 (6 + 5*3 = 21 damage) to Hand & Exhausts.
        var basicHit = combatState.CreateCard<BasicHit>(player);
        await CardPileCmd.Add(basicHit, PileType.Hand);
        AutoTestAssert.True(basicHit.TryManualPlay(null), "Play BasicHit");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(basicHit), "BasicHit exhausted");
        var buffedStrike = pcs.Hand.Cards.OfType<PackmasterStrike>().FirstOrDefault(s => s.CurrentUpgradeLevel >= 5);
        AutoTestAssert.NotNull(buffedStrike, "BasicHit added Strike+5 to Hand");
        AutoTestAssert.Equal(21m, buffedStrike!.DynamicVars.Damage.BaseValue, "BasicHit Strike+5 has 21 base damage");

        // 4. Simplify+ -> draws a Basic card and upgrades it 2 times (even beyond +1!).
        var targetStrike = combatState.CreateCard<PackmasterStrike>(player);
        CardCmd.Upgrade(targetStrike); // already +1 (9 dmg)
        await CardPileCmd.Add(targetStrike, PileType.Draw, CardPilePosition.Bottom);
        // Put Simplify+ in Hand and clear other basics from draw so targetStrike is picked if at top.
        await CardPileCmd.Add(targetStrike, PileType.Draw, CardPilePosition.Top);
        var simplify = combatState.CreateCard<Simplify>(player);
        CardCmd.Upgrade(simplify);
        await CardPileCmd.Add(simplify, PileType.Hand);
        AutoTestAssert.True(simplify.TryManualPlay(null), "Play Simplify+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Contains(targetStrike), "Simplify+ drew Basic card");
        AutoTestAssert.Equal(3, targetStrike.CurrentUpgradeLevel, "Simplify+ upgraded +1 Strike twice to +3");
        AutoTestAssert.Equal(15m, targetStrike.DynamicVars.Damage.BaseValue, "Strike+3 has 15 damage");

        // 5. LoseIt -> adds Rummage to hand and increases existing + created Rummages draw by +1.
        var existingRummage = combatState.CreateCard<PmRummage>(player);
        await CardPileCmd.Add(existingRummage, PileType.Hand);
        var loseIt = combatState.CreateCard<LoseIt>(player);
        await CardPileCmd.Add(loseIt, PileType.Hand);
        AutoTestAssert.True(loseIt.TryManualPlay(null), "Play LoseIt");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2m, existingRummage.DynamicVars.Cards.BaseValue, "LoseIt increased existing Rummage draw 1 -> 2");
        AutoTestAssert.True(pcs.Hand.Cards.OfType<PmRummage>().Count() >= 2, "LoseIt added a new Rummage to Hand");

        // 6. SimpleTrick -> adds Cardistry + SimpleTrickPower(2); playing Cardistry refunds +1 Energy!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var simpleTrick = combatState.CreateCard<SimpleTrick>(player);
        await CardPileCmd.Add(simpleTrick, PileType.Hand);
        AutoTestAssert.True(simpleTrick.TryManualPlay(null), "Play SimpleTrick");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<SimpleTrickPower>(), "SimpleTrickPower(2)");
        var cardistry = pcs.Hand.Cards.OfType<Cardistry>().Last();
        int energyBeforeCardistry = pcs.Energy;
        AutoTestAssert.True(cardistry.TryManualPlay(null), "Play Cardistry");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(energyBeforeCardistry + 1, pcs.Energy, "SimpleTrickPower granted +1 Energy on Cardistry");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<SimpleTrickPower>(), "SimpleTrickPower decremented to 1");

        // 7. ConjureDefends at X=3 -> refunds 1 Energy and adds Defend playing 3 times (+15 Block)!
        if (pcs.Energy > 3)
            await PlayerCmd.LoseEnergy(pcs.Energy - 3, player);
        else if (pcs.Energy < 3)
            await PlayerCmd.GainEnergy(3 - pcs.Energy, player);
        var conjure = combatState.CreateCard<ConjureDefends>(player);
        await CardPileCmd.Add(conjure, PileType.Hand);
        AutoTestAssert.True(conjure.TryManualPlay(null), "Play ConjureDefends at X=3");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, pcs.Energy, "ConjureDefends refunded 1 Energy");
        var multiDefend = pcs.Hand.Cards.OfType<PackmasterDefend>().Last();
        int blockBeforeMulti = player.Creature.Block;
        AutoTestAssert.True(multiDefend.TryManualPlay(null), "Play multi-play Defend (3x)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blockBeforeMulti + 15, player.Creature.Block, "ConjureDefends Defend played 3 times for 15 Block");

        // 8. BackToBasic -> fetching Basic card does NOT exhaust; fetching non-Basic card DOES exhaust!
        await PlayerCmd.GainEnergy(5, player);
        foreach (var c in pcs.DiscardPile.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var discardBasic = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(discardBasic, PileType.Discard);
        var btb1 = combatState.CreateCard<BackToBasic>(player);
        await CardPileCmd.Add(btb1, PileType.Hand);
        AutoTestAssert.True(btb1.TryManualPlay(null), "Play BackToBasic fetching Basic card");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Contains(discardBasic), "BackToBasic returned Basic card to Hand");
        AutoTestAssert.True(!pcs.ExhaustPile.Cards.Contains(btb1), "BackToBasic did NOT exhaust when fetching Basic card");

        foreach (var c in pcs.DiscardPile.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var discardNonBasic = combatState.CreateCard<Simplify>(player);
        await CardPileCmd.Add(discardNonBasic, PileType.Discard);
        var btb2 = combatState.CreateCard<BackToBasic>(player);
        await CardPileCmd.Add(btb2, PileType.Hand);
        AutoTestAssert.True(btb2.TryManualPlay(null), "Play BackToBasic fetching non-Basic card");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.ExhaustPile.Cards.Contains(btb2), "BackToBasic exhausted when fetching non-Basic card");

        // 9. SimplifiedStrike -> deals 3 * basicCardsPlayedThisCombat damage!
        var simpStrike = combatState.CreateCard<SimplifiedStrike>(player);
        await CardPileCmd.Add(simpStrike, PileType.Hand);
        int hpBeforeSimp = enemy.CurrentHp;
        AutoTestAssert.True(simpStrike.TryManualPlay(enemy), "Play SimplifiedStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.CurrentHp < hpBeforeSimp, "SimplifiedStrike dealt scaling damage based on Basic cards played");
    }

    private static async Task TestStrikesPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_STRIKES_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. Backstrike -> deals 6 dmg & tags non-Strike Attack in Hand as Strike!
        var nonStrikeAttack = combatState.CreateCard<PmRummage>(player);
        await CardPileCmd.Add(nonStrikeAttack, PileType.Hand);
        AutoTestAssert.True(!PackmasterCardModifiers.IsStrikeCard(nonStrikeAttack), "Rummage not Strike before Backstrike");
        var backstrike = combatState.CreateCard<Backstrike>(player);
        await CardPileCmd.Add(backstrike, PileType.Hand);
        AutoTestAssert.True(backstrike.TryManualPlay(enemy), "Play Backstrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(PackmasterCardModifiers.IsStrikeCard(nonStrikeAttack), "Rummage tagged as Strike by Backstrike");
        AutoTestAssert.True(nonStrikeAttack.Tags.Contains(CardTag.Strike), "CardModel.Tags postfix includes CardTag.Strike");

        // 2. StrikeDummyJr -> +1 Str + StrikeDummyJrPower(2); next Strike deals +3 bonus damage!
        var dummyJr = combatState.CreateCard<StrikeDummyJr>(player);
        await CardPileCmd.Add(dummyJr, PileType.Hand);
        AutoTestAssert.True(dummyJr.TryManualPlay(enemy), "Play StrikeDummyJr");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<StrengthPower>(), "StrikeDummyJr +1 Str");
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<StrikeDummyJrPower>(), "StrikeDummyJrPower(2)");

        // 3. StrikeOfGenius -> next Attack gains Block equal to unblocked damage dealt!
        var sog = combatState.CreateCard<StrikeOfGenius>(player);
        await CardPileCmd.Add(sog, PileType.Hand);
        int blockBeforeSog = player.Creature.Block;
        AutoTestAssert.True(sog.TryManualPlay(enemy), "Play StrikeOfGenius");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blockBeforeSog, player.Creature.Block, "StrikeOfGenius itself did not trigger StrikeOfGeniusPower");
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<StrikeOfGeniusPower>(), "StrikeOfGeniusPower(1)");

        var testStrike = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(testStrike, PileType.Hand);
        AutoTestAssert.True(testStrike.TryManualPlay(enemy), "Play Strike to trigger StrikeOfGeniusPower");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // 6 base + 1 Str + 2 DummyJr = 9 unblocked damage -> +9 Block!
        AutoTestAssert.Equal(blockBeforeSog + 9, player.Creature.Block, "StrikeOfGeniusPower granted Block equal to unblocked damage");
        AutoTestAssert.Equal(0, player.Creature.GetPowerAmount<StrikeOfGeniusPower>(), "StrikeOfGeniusPower consumed");

        // 4. LightningStrike (2 hits + 2 Lightning) & StrikeOfMidnight (1 hit + 1 Dark).
        await OrbCmd.AddSlots(player, 3);
        var ls = combatState.CreateCard<LightningStrike>(player);
        await CardPileCmd.Add(ls, PileType.Hand);
        AutoTestAssert.True(ls.TryManualPlay(enemy), "Play LightningStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, pcs.OrbQueue.Orbs.Count(o => o is LightningOrb), "LightningStrike channeled 2 Lightning");

        var som = combatState.CreateCard<StrikeOfMidnight>(player);
        await CardPileCmd.Add(som, PileType.Hand);
        AutoTestAssert.True(som.TryManualPlay(enemy), "Play StrikeOfMidnight");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, pcs.OrbQueue.Orbs.Count(o => o is DarkOrb), "StrikeOfMidnight channeled 1 Dark");

        // 5. PenaltyStrike -> 2 hits + enemy loses 4 Strength this turn (PiercingWailPower).
        var ps = combatState.CreateCard<PenaltyStrike>(player);
        await CardPileCmd.Add(ps, PileType.Hand);
        AutoTestAssert.True(ps.TryManualPlay(enemy), "Play PenaltyStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(-4, enemy.GetPowerAmount<StrengthPower>(), "PenaltyStrike reduced enemy Str by 4");

        // 6. WorkersStrike -> draws an Attack; if Strike, gains +1 Energy!
        foreach (var c in pcs.DrawPile.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Discard);
        var strikeInDraw = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(strikeInDraw, PileType.Draw);
        var ws = combatState.CreateCard<WorkersStrike>(player);
        await CardPileCmd.Add(ws, PileType.Hand);
        int energyBeforeWs = pcs.Energy;
        AutoTestAssert.True(ws.TryManualPlay(enemy), "Play WorkersStrike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.Contains(strikeInDraw), "WorkersStrike drew Strike");
        AutoTestAssert.Equal(energyBeforeWs, pcs.Energy, "WorkersStrike cost 1 and refunded 1 Energy for drawing a Strike");

        // 7. StrikeOfLuck (1-3 hits), DifferentStrikes (exhaust 1 + add discounted Exhaust Strike), StrikeABargain (0-cost Attacks in hand).
        var sol = combatState.CreateCard<StrikeOfLuck>(player);
        await CardPileCmd.Add(sol, PileType.Hand);
        int hpBeforeLuck = enemy.CurrentHp;
        AutoTestAssert.True(sol.TryManualPlay(null), "Play StrikeOfLuck");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.CurrentHp < hpBeforeLuck, "StrikeOfLuck dealt damage");

        var ds = combatState.CreateCard<DifferentStrikes>(player);
        CardCmd.Upgrade(ds);
        await CardPileCmd.Add(ds, PileType.Hand);
        int exhaustBeforeDs = pcs.ExhaustPile.Cards.Count;
        AutoTestAssert.True(ds.TryManualPlay(enemy), "Play DifferentStrikes+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(exhaustBeforeDs + 1, pcs.ExhaustPile.Cards.Count, "DifferentStrikes exhausted 1 card");
        AutoTestAssert.True(pcs.Hand.Cards.Any(c => c.Tags.Contains(CardTag.Strike) && c.Keywords.Contains(CardKeyword.Exhaust)), "DifferentStrikes+ added Exhaust Strike");

        var sab = combatState.CreateCard<StrikeABargain>(player);
        var costlyAttack = combatState.CreateCard<PmRummage>(player);
        await CardPileCmd.Add(costlyAttack, PileType.Hand);
        await CardPileCmd.Add(sab, PileType.Hand);
        AutoTestAssert.True(sab.TryManualPlay(enemy), "Play StrikeABargain");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(0, costlyAttack.EnergyCost.GetWithModifiers(CostModifiers.All), "StrikeABargain set Attack in Hand to 0 cost");
    }

    private static async Task TestClawPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_CLAW_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. PMClaw sharpens all Claws (+2).
        var claw1 = combatState.CreateCard<PMClaw>(player);
        var claw2 = combatState.CreateCard<PMClaw>(player);
        await CardPileCmd.Add(claw1, PileType.Hand);
        await CardPileCmd.Add(claw2, PileType.Hand);
        AutoTestAssert.True(claw1.TryManualPlay(enemy), "Play PMClaw 1");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(5m, claw2.DynamicVars.Damage.BaseValue, "PMClaw sharpened claw2 from 3 -> 5");

        // 2. TalkToTheClaw applies ReturnBlockOnClawPower(2); playing a Claw grants Block!
        var tttc = combatState.CreateCard<TalkToTheClaw>(player);
        await CardPileCmd.Add(tttc, PileType.Hand);
        AutoTestAssert.True(tttc.TryManualPlay(enemy), "Play TalkToTheClaw");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, enemy.GetPowerAmount<ReturnBlockOnClawPower>(), "ReturnBlockOnClawPower(2)");
        int blockBeforeClaw = player.Creature.Block;
        AutoTestAssert.True(claw2.TryManualPlay(enemy), "Play PMClaw 2 triggering TalkToTheClaw");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blockBeforeClaw + 2, player.Creature.Block, "ReturnBlockOnClawPower granted +2 Block on Claw hit");

        // 3. CloakAndClaw+ -> 6 Block + 2 Ghost Claws!
        var cloak = combatState.CreateCard<CloakAndClaw>(player);
        CardCmd.Upgrade(cloak);
        await CardPileCmd.Add(cloak, PileType.Hand);
        AutoTestAssert.True(cloak.TryManualPlay(null), "Play CloakAndClaw+");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, pcs.Hand.Cards.OfType<GhostClaw>().Count(), "CloakAndClaw+ added 2 Ghost Claws");

        // 4. SearingClaw -> multi-upgradeable (base 8/2 -> +1: 10/3 -> +2: 13/4 -> +3: 17/6).
        var searing = combatState.CreateCard<SearingClaw>(player);
        CardCmd.Upgrade(searing);
        AutoTestAssert.Equal(10m, searing.DynamicVars.Damage.BaseValue, "SearingClaw+1 dmg = 10");
        AutoTestAssert.Equal(3, searing.DynamicVars["Sharpen"].IntValue, "SearingClaw+1 sharpen = 3");
        CardCmd.Upgrade(searing);
        AutoTestAssert.Equal(13m, searing.DynamicVars.Damage.BaseValue, "SearingClaw+2 dmg = 13");
        AutoTestAssert.Equal(4, searing.DynamicVars["Sharpen"].IntValue, "SearingClaw+2 sharpen = 4");
        CardCmd.Upgrade(searing);
        AutoTestAssert.Equal(17m, searing.DynamicVars.Damage.BaseValue, "SearingClaw+3 dmg = 17");
        AutoTestAssert.Equal(6, searing.DynamicVars["Sharpen"].IntValue, "SearingClaw+3 sharpen = 6");

        // 5. TwinClaw (hits twice + sharpens) & ClawForOne (fetches all Claws from discard!).
        var twin = combatState.CreateCard<TwinClaw>(player);
        await CardPileCmd.Add(twin, PileType.Hand);
        AutoTestAssert.True(twin.TryManualPlay(enemy), "Play TwinClaw");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Draw);
        var cfo = combatState.CreateCard<ClawForOne>(player);
        await CardPileCmd.Add(cfo, PileType.Hand);
        int clawsInDiscardBefore = pcs.DiscardPile.Cards.Count(PackmasterCardModifiers.IsClawCard);
        AutoTestAssert.True(clawsInDiscardBefore >= 2, "Discard has Claws for ClawForOne");
        AutoTestAssert.True(cfo.TryManualPlay(enemy), "Play ClawForOne");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(0, pcs.DiscardPile.Cards.Count(c => c != cfo && PackmasterCardModifiers.IsClawCard(c)), "ClawForOne returned all other Claws from Discard to Hand");

        // 6. MutateClaw -> turns an Attack in Hand into a Claw that spawns a GhostClaw on play!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Discard);
        var plainStrike = combatState.CreateCard<PackmasterStrike>(player);
        await CardPileCmd.Add(plainStrike, PileType.Hand);
        var mutate = combatState.CreateCard<MutateClaw>(player);
        await CardPileCmd.Add(mutate, PileType.Hand);
        AutoTestAssert.True(mutate.TryManualPlay(null), "Play MutateClaw");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(PackmasterCardModifiers.IsClawCard(plainStrike), "MutateClaw added Claw tag");
        AutoTestAssert.True(plainStrike.TryManualPlay(enemy), "Play mutated Strike");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.Hand.Cards.OfType<GhostClaw>().Any(), "Mutated Attack generated GhostClaw on play");

        // 7. Alclawmize + Token Potions check (all 4 token potions have valid assets & loc).
        PotionModel[] clawPotions =
        [
            ModelDb.Potion<AttackPotionButClaw>(),
            ModelDb.Potion<ClawPowerPotion>(),
            ModelDb.Potion<DrawClawsPotion>(),
            ModelDb.Potion<GenerateClawsPotion>()
        ];
        foreach (var pot in clawPotions)
        {
            AutoTestAssert.True(pot.Title.Exists(), $"Missing potion title: {pot.Id}");
            AutoTestAssert.True(pot.DynamicDescription.Exists(), $"Missing potion desc: {pot.Id}");
            var text = pot.DynamicDescription.GetFormattedText();
            AutoTestAssert.True(!text.Contains('{') && !text.Contains('}'), $"Unresolved token in {pot.Id}: {text}");
        }
        int potionsBefore = player.Potions.Count();
        var alclaw = combatState.CreateCard<Alclawmize>(player);
        await CardPileCmd.Add(alclaw, PileType.Hand);
        AutoTestAssert.True(alclaw.TryManualPlay(null), "Play Alclawmize");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(potionsBefore + 1, player.Potions.Count(), "Alclawmize procured a Claw potion");

        // 8. InfiniteClaws + Conclawd (deals AoE dmg + sharpens + ends turn -> turn 2 gets GhostClaw!).
        var inf = combatState.CreateCard<InfiniteClaws>(player);
        await CardPileCmd.Add(inf, PileType.Hand);
        AutoTestAssert.True(inf.TryManualPlay(null), "Play InfiniteClaws");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var conclawd = combatState.CreateCard<Conclawd>(player);
        await CardPileCmd.Add(conclawd, PileType.Hand);
        var round2Started = new TaskCompletionSource();
        void OnTurn2(CombatState st)
        {
            if (st.RoundNumber >= 2 && st.CurrentSide == CombatSide.Player)
                round2Started.TrySetResult();
        }
        CombatManager.Instance.TurnStarted += OnTurn2;
        try
        {
            AutoTestAssert.True(conclawd.TryManualPlay(null), "Play Conclawd (ends turn)");
            await round2Started.Task.WaitAsync(TimeSpan.FromSeconds(15));
            await WaitUntilAsync(() => !CombatManager.Instance.PlayerActionsDisabled && !RunManager.Instance.ActionExecutor.IsRunning);
        }
        finally
        {
            CombatManager.Instance.TurnStarted -= OnTurn2;
        }
        AutoTestAssert.True(pcs.Hand.Cards.OfType<GhostClaw>().Any(), "InfiniteClawsPower added GhostClaw at start of Turn 2");
    }

    private static async Task TestBardInspirePackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_BARD_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. Heroism (5 Temp HP + 50% Inspiration for 1 card) + EnGarde (7 blk, 7 dmg, Inspiration 2x -> +100% -> 14 blk, 14 dmg!).
        var heroism = combatState.CreateCard<Heroism>(player);
        await CardPileCmd.Add(heroism, PileType.Hand);
        AutoTestAssert.True(heroism.TryManualPlay(null), "Play Heroism");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(5, player.Creature.GetPowerAmount<DownfallTempHpPower>(), "Heroism granted 5 Temp HP");
        AutoTestAssert.Equal(50, player.Creature.GetPowerAmount<InspirationPower>(), "Heroism granted 50% Inspiration");

        int blockBeforeEg = player.Creature.Block;
        int hpBeforeEg = enemy.CurrentHp;
        var enGarde = combatState.CreateCard<EnGarde>(player);
        await CardPileCmd.Add(enGarde, PileType.Hand);
        AutoTestAssert.True(enGarde.TryManualPlay(enemy), "Play EnGarde with 50% Inspiration (2x -> +100%)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(blockBeforeEg + 14, player.Creature.Block, "EnGarde doubled 50% Inspiration to +100% Block (7 -> 14)");
        AutoTestAssert.Equal(hpBeforeEg - 14, enemy.CurrentHp, "EnGarde doubled 50% Inspiration to +100% Damage (7 -> 14)");
        AutoTestAssert.Equal(0, player.Creature.GetPowerAmount<InspirationPower>(), "Inspiration consumed after EnGarde");

        // 2. InspiringSong -> channels 1 Frost and grants 50% Inspiration for N cards (N = channeled orbs).
        await OrbCmd.AddSlots(player, 2);
        await OrbCmd.Channel<FrostOrb>(new ThrowingPlayerChoiceContext(), player);
        var song = combatState.CreateCard<InspiringSong>(player);
        await CardPileCmd.Add(song, PileType.Hand);
        AutoTestAssert.True(song.TryManualPlay(null), "Play InspiringSong");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, pcs.OrbQueue.Orbs.Count, "2 Frost orbs channeled");
        var insp = player.Creature.GetPower<InspirationPower>();
        AutoTestAssert.NotNull(insp, "InspirationPower applied");
        AutoTestAssert.Equal(50, insp!.Amount, "Inspiration 50%");
        AutoTestAssert.Equal(2, insp.MaxCardsRemaining, "InspiringSong granted 2 cards of Inspiration for 2 orbs");

        // 3. EchoEcho (7 + 3 = 10 -> with 50% Inspiration: floor(10.5)+floor(4.5) = 10+4 = 14!) and decrements Inspiration 2 -> 1!
        int hpBeforeEcho = enemy.CurrentHp;
        var echo = combatState.CreateCard<EchoEcho>(player);
        await CardPileCmd.Add(echo, PileType.Hand);
        AutoTestAssert.True(echo.TryManualPlay(enemy), "Play EchoEcho");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeEcho - 14, enemy.CurrentHp, "EchoEcho dealt 10+4=14 with 50% Inspiration");
        AutoTestAssert.Equal(1, insp.MaxCardsRemaining, "Inspiration decremented to 1 card remaining");

        // 4. LifeDrain (8 dmg -> with 50% Inspiration = 12 dmg -> +6 Temp HP!).
        int tempBeforeDrain = player.Creature.GetPowerAmount<DownfallTempHpPower>();
        var drain = combatState.CreateCard<LifeDrain>(player);
        await CardPileCmd.Add(drain, PileType.Hand);
        AutoTestAssert.True(drain.TryManualPlay(enemy), "Play LifeDrain");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(tempBeforeDrain + 6, player.Creature.GetPowerAmount<DownfallTempHpPower>(), "LifeDrain gained half unblocked dmg (12/2=6) as Temp HP");

        // 5. MagnumOpus -> grants 25% Inspiration and permanently increases ExtraInspiration by +25!
        var magnum = combatState.CreateCard<MagnumOpus>(player);
        await CardPileCmd.Add(magnum, PileType.Hand);
        AutoTestAssert.True(magnum.TryManualPlay(null), "Play MagnumOpus");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(25, player.Creature.GetPowerAmount<InspirationPower>(), "MagnumOpus granted 25% Inspiration");
        AutoTestAssert.Equal(25, magnum.ExtraInspiration, "MagnumOpus permanently increased ExtraInspiration to +25 (total 50%)");
        await PowerCmd.Remove(player.Creature.GetPower<InspirationPower>()!);

        // 6. Sift -> draws top card (2-cost) and gains +2 Energy!
        var twoCostCard = combatState.CreateCard<PmRummage>(player);
        await CardPileCmd.Add(twoCostCard, PileType.Draw, CardPilePosition.Top);
        var sift = combatState.CreateCard<Sift>(player);
        await CardPileCmd.Add(sift, PileType.Hand);
        int energyBeforeSift = pcs.Energy;
        AutoTestAssert.True(sift.TryManualPlay(null), "Play Sift");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        // Paid 1 for Sift, drew 2-cost Rummage -> net +1 Energy!
        AutoTestAssert.Equal(energyBeforeSift + 1, pcs.Energy, "Sift gained 2 Energy from 2-cost Rummage (net +1)");

        // 7. ThickOfTheFight -> costs 3 - livingEnemies, hits livingEnemies times.
        var enemy2 = await CreatureCmd.Add<MegaCrit.Sts2.Core.Models.Monsters.Nibbit>(combatState);
        await CreatureCmd.SetMaxAndCurrentHp(enemy2, 200);
        int livingCount = combatState.HittableEnemies.Count;
        var totf = combatState.CreateCard<ThickOfTheFight>(player);
        await CardPileCmd.Add(totf, PileType.Hand);
        AutoTestAssert.Equal(Math.Max(0, 3 - livingCount), totf.EnergyCost.GetWithModifiers(CostModifiers.All), "ThickOfTheFight cost reduced by living enemies");
        int totalEnemyHpBefore = combatState.HittableEnemies.Sum(e => e.CurrentHp);
        AutoTestAssert.True(totf.TryManualPlay(null), "Play ThickOfTheFight");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(totalEnemyHpBefore - 12 * livingCount, combatState.HittableEnemies.Sum(e => e.CurrentHp), "ThickOfTheFight hit once per living enemy");

        // 8. Shifting (2 choices of Attack or Block) + SplendidForm (grants 100% Inspiration on Turn 2).
        var shifting = combatState.CreateCard<Shifting>(player);
        await CardPileCmd.Add(shifting, PileType.Hand);
        int hpBeforeShift = enemy.CurrentHp;
        int blkBeforeShift = player.Creature.Block;
        AutoTestAssert.True(shifting.TryManualPlay(enemy), "Play Shifting");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(enemy.CurrentHp < hpBeforeShift || player.Creature.Block > blkBeforeShift, "Shifting executed two chosen effects");

        var splendid = combatState.CreateCard<SplendidForm>(player);
        await CardPileCmd.Add(splendid, PileType.Hand);
        AutoTestAssert.True(splendid.TryManualPlay(null), "Play SplendidForm");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        await EndTurnAndWaitForRoundAsync(player, 2);
        AutoTestAssert.Equal(100, player.Creature.GetPowerAmount<InspirationPower>(), "SplendidForm granted 100% Inspiration at start of Turn 2");
    }

    private static async Task TestBellordPackInCombat()
    {
        var (player, _, combatState) = await StartCombatAsync("PM_BELLORD_01");
        var pcs = player.PlayerCombatState!;
        await PrepCombatArenaAsync(player, combatState);
        var enemy = combatState.HittableEnemies.First();

        // 1. Pickup checks: Midnight adds 1 CurseOfTheBell; SavedByTheBell adds 2 CursesOfTheBell!
        int cursesBefore = player.Deck.Cards.Count(c => c is CurseOfTheBell);
        await CardPileCmd.Add(player.RunState.CreateCard<PmMidnight>(player), PileType.Deck);
        await CardPileCmd.Add(player.RunState.CreateCard<SavedByTheBell>(player), PileType.Deck);
        AutoTestAssert.Equal(cursesBefore + 3, player.Deck.Cards.Count(c => c is CurseOfTheBell), "Midnight (+1) and SavedByTheBell (+2) added 3 Curses of the Bell");

        // 2. Clang -> unplayable without Curse/Status in Hand, playable WITH Curse in Hand!
        foreach (var c in pcs.Hand.Cards.ToList())
            await CardPileCmd.Add(c, PileType.Discard);
        var clang = combatState.CreateCard<Clang>(player);
        await CardPileCmd.Add(clang, PileType.Hand);
        AutoTestAssert.True(!clang.CanPlay(), "Clang unplayable without Curse/Status in Hand");
        var curse = combatState.CreateCard<CurseOfTheBell>(player);
        await CardPileCmd.Add(curse, PileType.Hand);
        AutoTestAssert.True(clang.CanPlay(), "Clang playable with Curse in Hand");
        int hpBeforeClang = enemy.CurrentHp;
        AutoTestAssert.True(clang.TryManualPlay(enemy), "Play Clang");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeClang - 14, enemy.CurrentHp, "Clang dealt 14 damage");

        // 3. Cuckoo + TimeOut (put Curse on top of Draw -> TimeOut draws Curse -> triggers Cuckoo 13 dmg + TimeOut -1 Str!).
        var cuckoo = combatState.CreateCard<Cuckoo>(player);
        await CardPileCmd.Add(cuckoo, PileType.Hand);
        AutoTestAssert.True(cuckoo.TryManualPlay(null), "Play Cuckoo");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var drawCurse = combatState.CreateCard<CurseOfTheBell>(player);
        await CardPileCmd.Add(drawCurse, PileType.Draw, CardPilePosition.Top);
        int hpBeforeTimeOut = enemy.CurrentHp;
        var timeOut = combatState.CreateCard<TimeOut>(player);
        await CardPileCmd.Add(timeOut, PileType.Hand);
        AutoTestAssert.True(timeOut.TryManualPlay(null), "Play TimeOut drawing a Curse");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeTimeOut - 13, enemy.CurrentHp, "Cuckoo dealt 13 damage on drawing Curse");
        AutoTestAssert.Equal(-1, enemy.GetPowerAmount<StrengthPower>(), "TimeOut reduced ALL enemies Strength by 1");

        // 4. VoDo (+2 Str self, -2 Str enemy), RingTheBell (13 HP loss + draw 1), Dong (20 dmg + 2 Weak + 2 Vuln), Midnight (10 blk + 10 dmg).
        var vodo = combatState.CreateCard<VoDo>(player);
        await CardPileCmd.Add(vodo, PileType.Hand);
        AutoTestAssert.True(vodo.TryManualPlay(enemy), "Play VoDo");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, player.Creature.GetPowerAmount<StrengthPower>(), "VoDo +2 Str");
        AutoTestAssert.Equal(-3, enemy.GetPowerAmount<StrengthPower>(), "VoDo -2 Str on enemy (-1 -> -3)");

        int hpBeforeRing = enemy.CurrentHp;
        var ring = combatState.CreateCard<RingTheBell>(player);
        await CardPileCmd.Add(ring, PileType.Hand);
        AutoTestAssert.True(ring.TryManualPlay(null), "Play RingTheBell");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(hpBeforeRing - 13, enemy.CurrentHp, "RingTheBell caused 13 HP loss");

        var dong = combatState.CreateCard<Dong>(player);
        await CardPileCmd.Add(dong, PileType.Hand);
        AutoTestAssert.True(dong.TryManualPlay(enemy), "Play Dong");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(2, enemy.GetPowerAmount<WeakPower>(), "Dong 2 Weak");
        AutoTestAssert.Equal(2, enemy.GetPowerAmount<VulnerablePower>(), "Dong 2 Vulnerable");

        var midnight = combatState.CreateCard<PmMidnight>(player);
        await CardPileCmd.Add(midnight, PileType.Hand);
        AutoTestAssert.True(midnight.TryManualPlay(enemy), "Play Midnight");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        // 5. SavedByTheBell (1 Intangible) + LikeClockwork (end-of-turn Block per Curse/Status in hand) + Reverberation (leaps from discard to hand on turn 2!).
        var saved = combatState.CreateCard<SavedByTheBell>(player);
        await CardPileCmd.Add(saved, PileType.Hand);
        AutoTestAssert.True(saved.TryManualPlay(null), "Play SavedByTheBell");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.Equal(1, player.Creature.GetPowerAmount<IntangiblePower>(), "SavedByTheBell granted 1 Intangible");

        var clockwork = combatState.CreateCard<LikeClockwork>(player);
        await CardPileCmd.Add(clockwork, PileType.Hand);
        AutoTestAssert.True(clockwork.TryManualPlay(null), "Play LikeClockwork");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();

        var reverb = combatState.CreateCard<Reverberation>(player);
        await CardPileCmd.Add(reverb, PileType.Hand);
        AutoTestAssert.True(reverb.TryManualPlay(null), "Play Reverberation (goes to Discard)");
        await RunManager.Instance.ActionExecutor.FinishedExecutingActions();
        AutoTestAssert.True(pcs.DiscardPile.Cards.Contains(reverb), "Reverberation in DiscardPile");

        int cursesInHand = pcs.Hand.Cards.Count(PackmasterCardModifiers.IsCurseOrStatus);
        AutoTestAssert.True(cursesInHand >= 2, "At least 2 Curses in Hand for LikeClockwork");
        int blockEntriesBefore = MegaCrit.Sts2.Core.Combat.CombatManager.Instance.History.Entries
            .OfType<MegaCrit.Sts2.Core.Combat.History.Entries.BlockGainedEntry>()
            .Count(e => e.Actor == player.Creature && e.Amount == 4);

        await EndTurnAndWaitForRoundAsync(player, 2);
        int blockEntriesAfter = MegaCrit.Sts2.Core.Combat.CombatManager.Instance.History.Entries
            .OfType<MegaCrit.Sts2.Core.Combat.History.Entries.BlockGainedEntry>()
            .Count(e => e.Actor == player.Creature && e.Amount == 4);
        AutoTestAssert.True(blockEntriesAfter >= blockEntriesBefore + cursesInHand, "LikeClockwork granted 4 Block per Curse/Status in Hand");
        AutoTestAssert.True(pcs.Hand.Cards.Contains(reverb), "Reverberation leaped from DiscardPile into Hand at start of Turn 2");
    }
}
