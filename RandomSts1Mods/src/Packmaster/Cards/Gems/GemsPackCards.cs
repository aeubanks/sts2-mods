using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Runs;
using Packmaster.Core;
using Packmaster.Powers;

namespace Packmaster.Cards.Gems;

public abstract class PackmasterGemCard(int cost, CardRarity rarity)
    : PackmasterCard(cost, CardType.Skill, rarity, TargetType.Self)
{
    public abstract void ApplyGemModifier(CardModel target);

    protected override void OnUpgrade() { }
}

public sealed class PackmasterSocketGemRestSiteOption(Player owner) : RestSiteOption(owner)
{
    public const int GoldCost = 25;

    private CardModel? _lastSocketedCard;

    public override string OptionId => "PACKMASTER_SOCKET_GEM";

    public override IEnumerable<string> AssetPaths => base.AssetPaths.Concat(NCardSmithVfx.AssetPaths);

    public override bool IsEnabled =>
        Owner.Gold >= GoldCost && GetGems(Owner).Count > 0 && GetSocketableCards(Owner).Count > 0;

    internal static bool IsGem(CardModel card) => card is PackmasterGemCard;

    internal static bool IsSocketableTarget(CardModel card) =>
        card is not PackmasterGemCard
        && !PackmasterCardModifiers.IsModified(card)
        && card.EnergyCost.Canonical >= 1
        && !card.Keywords.Contains(CardKeyword.Unplayable);

    private static List<CardModel> GetGems(Player player) =>
        player.Deck.Cards.Where(IsGem).ToList();

    private static List<CardModel> GetSocketableCards(Player player) =>
        player.Deck.Cards.Where(IsSocketableTarget).ToList();

    public override async Task<bool> OnSelect()
    {
        _lastSocketedCard = null;
        if (!IsEnabled)
            return false;

        var gemPrompt = new LocString("rest_site_ui", "OPTION_PACKMASTER_SOCKET_GEM.selectGemPrompt");
        var gemPrefs = new CardSelectorPrefs(gemPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var chosenGem = (await CardSelectCmd.FromDeckGeneric(
            Owner, gemPrefs, IsGem)).FirstOrDefault() as PackmasterGemCard;
        if (chosenGem is null)
            return false;

        var targetPrompt = new LocString("rest_site_ui", "OPTION_PACKMASTER_SOCKET_GEM.selectTargetPrompt");
        var targetPrefs = new CardSelectorPrefs(targetPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true
        };
        var chosenTarget = (await CardSelectCmd.FromDeckGeneric(
            Owner, targetPrefs, IsSocketableTarget)).FirstOrDefault();
        if (chosenTarget is null)
            return false;

        await PlayerCmd.LoseGold(GoldCost, Owner);
        chosenGem.ApplyGemModifier(chosenTarget);
        _lastSocketedCard = chosenTarget;

        if (chosenGem.IsUpgraded)
        {
            // Upgraded Gems have 2 uses: downgrade to 1 use remaining instead of removing.
            CardCmd.Downgrade(chosenGem);
        }
        else
        {
            await CardPileCmd.RemoveFromDeck(chosenGem);
        }

        // Socket Gem is a free rest site action: do not disable remaining rest site options!
        PackmasterSocketGemRestSitePatches.MarkFreeRestSiteAction(Owner);
        return true;
    }

    public override async Task DoLocalPostSelectVfx(CancellationToken ct = default)
    {
        if (_lastSocketedCard is null)
            return;

        var vfx = NCardSmithVfx.Create([_lastSocketedCard]);
        if (vfx is not null)
        {
            NRun.Instance?.GlobalUi.CardPreviewContainer.AddChildSafely(vfx);
            await Cmd.CustomScaledWait(0.8f, 1.5f, ignoreCombatEnd: false, ct);
        }
    }
}

[HarmonyPatch]
internal static class PackmasterSocketGemRestSitePatches
{
    private static readonly HashSet<ulong> FreeRestSitePlayerNetIds = [];

    private static readonly FieldInfo? PlayerCollectionField =
        AccessTools.Field(typeof(RestSiteSynchronizer), "_playerCollection");
    private static readonly FieldInfo? RestSitesField =
        AccessTools.Field(typeof(RestSiteSynchronizer), "_restSites");

    internal static void MarkFreeRestSiteAction(Player player)
    {
        FreeRestSitePlayerNetIds.Add(player.NetId);
    }

    [HarmonyPatch(typeof(RestSiteOption), nameof(RestSiteOption.Generate))]
    [HarmonyPostfix]
    private static void AddSocketGemOptionPostfix(Player player, List<RestSiteOption> __result)
    {
        if (!player.Deck.Cards.Any(PackmasterSocketGemRestSiteOption.IsGem))
            return;
        if (__result.OfType<PackmasterSocketGemRestSiteOption>().Any())
            return;

        __result.Add(new PackmasterSocketGemRestSiteOption(player));
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ShouldDisableRemainingRestSiteOptions))]
    [HarmonyPrefix]
    private static bool KeepRemainingOptionsForFreeSocketGem(Player player, ref bool __result)
    {
        if (FreeRestSitePlayerNetIds.Remove(player.NetId))
        {
            __result = false;
            return false;
        }
        return true;
    }

    [HarmonyPatch(typeof(RestSiteSynchronizer), "ChooseOption")]
    [HarmonyPrefix]
    private static void CaptureChosenOptionPrefix(
        RestSiteSynchronizer __instance,
        Player player,
        int optionIndex,
        out RestSiteOption? __state)
    {
        __state = null;
        var options = __instance.GetOptionsForPlayer(player);
        if (optionIndex >= 0 && optionIndex < options.Count && options[optionIndex] is PackmasterSocketGemRestSiteOption opt)
        {
            __state = opt;
        }
    }

    [HarmonyPatch(typeof(RestSiteSynchronizer), "ChooseOption")]
    [HarmonyPostfix]
    private static void ReAddFreeSocketGemIfStillAvailablePostfix(
        RestSiteSynchronizer __instance,
        Player player,
        RestSiteOption? __state,
        ref Task<bool> __result)
    {
        if (__state is not PackmasterSocketGemRestSiteOption socketOpt)
            return;

        __result = KeepSocketOptionAliveAsync(__instance, player, socketOpt, __result);
    }

    private static async Task<bool> KeepSocketOptionAliveAsync(
        RestSiteSynchronizer synchronizer,
        Player player,
        PackmasterSocketGemRestSiteOption socketOpt,
        Task<bool> originalTask)
    {
        bool succeeded = await originalTask;
        // Clear any leftover marker if OnSelect returned false or threw.
        FreeRestSitePlayerNetIds.Remove(player.NetId);

        if (!succeeded || !socketOpt.IsEnabled)
            return succeeded;

        // RestSiteSynchronizer removed the chosen option at optionIndex; re-add it at the end
        // while the player still has >= 25 Gold, a Gem, and a socketable card so they can socket multiple Gems!
        if (PlayerCollectionField?.GetValue(synchronizer) is IPlayerCollection collection
            && RestSitesField?.GetValue(synchronizer) is System.Collections.IList restSites)
        {
            int slot = collection.GetPlayerSlotIndex(player);
            if (slot >= 0 && slot < restSites.Count)
            {
                var entry = restSites[slot];
                var optionsField = entry?.GetType().GetField("options", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (optionsField?.GetValue(entry) is List<RestSiteOption> mutableOptions
                    && !mutableOptions.OfType<PackmasterSocketGemRestSiteOption>().Any())
                {
                    mutableOptions.Add(socketOpt);
                }
            }
        }

        return true;
    }
}

// 1. TempStrengthGem (Ruby) — 0E Common Skill: Gain 2 Temp Strength.
public sealed class TempStrengthGem : PackmasterGemCard
{
    public TempStrengthGem() : base(0, CardRarity.Common) { }

    public override void ApplyGemModifier(CardModel target)
    {
        var st = PackmasterCardModifiers.GetOrCreate(target);
        st.IsModified = true;
        st.TempStrengthOnPlay += 2;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<FlexPotionPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
    }
}

// 2. DiceGem (Tourmaline) — 0E Common Skill: Roll a D6.
public sealed class DiceGem : PackmasterGemCard
{
    public DiceGem() : base(0, CardRarity.Common) { }

    public override void ApplyGemModifier(CardModel target)
    {
        var st = PackmasterCardModifiers.GetOrCreate(target);
        st.IsModified = true;
        st.RollD6OnPlay += 1;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await DiceHelper.RollDiceAsync(choiceContext, Owner, 6, 1);
    }
}

// 3. CleanseGem (Onyx) — 0E Uncommon Skill: Reduce debuffs by 1.
public sealed class CleanseGem : PackmasterGemCard
{
    public CleanseGem() : base(0, CardRarity.Uncommon) { }

    public override void ApplyGemModifier(CardModel target)
    {
        var st = PackmasterCardModifiers.GetOrCreate(target);
        st.IsModified = true;
        st.ReduceDebuffsOnPlay += 1;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PackmasterCardModifiers.ReduceDebuffsAsync(choiceContext, Owner.Creature, 1);
    }
}

// 4. FrostGem (Aquamarine) — 0E Uncommon Skill: Channel 1 Frost.
public sealed class FrostGem : PackmasterGemCard
{
    public FrostGem() : base(0, CardRarity.Uncommon) { }

    public override void ApplyGemModifier(CardModel target)
    {
        var st = PackmasterCardModifiers.GetOrCreate(target);
        st.IsModified = true;
        st.ChannelFrostOnPlay += 1;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await OrbCmd.Channel<FrostOrb>(choiceContext, Owner);
    }
}

// 5. LightningGem (Fragmented Gem) — 0E Uncommon Skill: Channel 1 Lightning.
public sealed class LightningGem : PackmasterGemCard
{
    public LightningGem() : base(0, CardRarity.Uncommon) { }

    public override void ApplyGemModifier(CardModel target)
    {
        var st = PackmasterCardModifiers.GetOrCreate(target);
        st.IsModified = true;
        st.ChannelLightningOnPlay += 1;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await OrbCmd.Channel<LightningOrb>(choiceContext, Owner);
    }
}

// 6. RetainGem (Amber) — Unplayable Uncommon Skill: Socket gives Retain.
public sealed class RetainGem : PackmasterGemCard
{
    public RetainGem() : base(-1, CardRarity.Uncommon) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    public override void ApplyGemModifier(CardModel target)
    {
        target.AddKeyword(CardKeyword.Retain);
        PackmasterCardModifiers.MarkModified(target);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
}

// 7. DrawGem (Opal) — 0E Rare Skill: Draw 1 card.
public sealed class DrawGem : PackmasterGemCard
{
    public DrawGem() : base(0, CardRarity.Rare) { }

    public override void ApplyGemModifier(CardModel target)
    {
        var st = PackmasterCardModifiers.GetOrCreate(target);
        st.IsModified = true;
        st.DrawCardsOnPlay += 1;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }
}

// 8. EnergyGem (Citrine) — 0E Rare Skill: Gain 1 Energy next turn.
public sealed class EnergyGem : PackmasterGemCard
{
    public EnergyGem() : base(0, CardRarity.Rare) { }

    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(1)];

    public override void ApplyGemModifier(CardModel target)
    {
        var st = PackmasterCardModifiers.GetOrCreate(target);
        st.IsModified = true;
        st.EnergyNextTurnOnPlay += 1;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}

// 9. OccultGem (Lapis Lazuli) — Unplayable Rare Skill: Socket gives Innate.
public sealed class OccultGem : PackmasterGemCard
{
    public OccultGem() : base(-1, CardRarity.Rare) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable, CardKeyword.Innate];

    public override void ApplyGemModifier(CardModel target)
    {
        target.AddKeyword(CardKeyword.Innate);
        PackmasterCardModifiers.MarkModified(target);
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
}

// 10. PersistGem (Garnet) — Unplayable Rare Skill: Socket gives Persist 2.
public sealed class PersistGem : PackmasterGemCard
{
    public PersistGem() : base(-1, CardRarity.Rare) { }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    public override void ApplyGemModifier(CardModel target)
    {
        var st = PackmasterCardModifiers.GetOrCreate(target);
        st.IsModified = true;
        st.HasPersist = true;
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay) => Task.CompletedTask;
}
