using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.addons.mega_text;
using Packmaster.Powers;

namespace Packmaster.UI;

/// <summary>
/// Displays Packmaster Ignite (Burn) next-turn HP loss on creature health bars just like Poison,
/// stacking cleanly alongside Poison and Doom without creating any custom GodotObject subclasses.
/// </summary>
[HarmonyPatch(typeof(NHealthBar))]
internal static class PackmasterBurnHealthBarPatch
{
    internal const string BurnNodeName = "PackmasterBurnForeground";

    private static readonly Color BurnBarColor = new("FF7A1A");
    private static readonly Color BurnLethalFontColor = new("FFAA33");
    private static readonly Color BurnLethalOutlineColor = new("5C1A00");
    private static readonly Color DoomLethalFontColor = new("FB8DFF");
    private static readonly Color DoomLethalOutlineColor = new("2D1263");

    private static readonly FieldInfo? CreatureField = AccessTools.Field(typeof(NHealthBar), "_creature");
    private static readonly FieldInfo? HpForegroundField = AccessTools.Field(typeof(NHealthBar), "_hpForeground");
    private static readonly FieldInfo? HpForegroundContainerField = AccessTools.Field(typeof(NHealthBar), "_hpForegroundContainer");
    private static readonly FieldInfo? PoisonForegroundField = AccessTools.Field(typeof(NHealthBar), "_poisonForeground");
    private static readonly FieldInfo? DoomForegroundField = AccessTools.Field(typeof(NHealthBar), "_doomForeground");
    private static readonly FieldInfo? HpMiddlegroundField = AccessTools.Field(typeof(NHealthBar), "_hpMiddleground");
    private static readonly FieldInfo? MiddlegroundTweenField = AccessTools.Field(typeof(NHealthBar), "_middlegroundTween");
    private static readonly FieldInfo? HpLabelField = AccessTools.Field(typeof(NHealthBar), "_hpLabel");
    private static readonly FieldInfo? ExpectedMaxFgWidthField = AccessTools.Field(typeof(NHealthBar), "_expectedMaxFgWidth");
    private static readonly FieldInfo? CurrentHpOnLastRefreshField = AccessTools.Field(typeof(NHealthBar), "_currentHpOnLastRefresh");
    private static readonly FieldInfo? MaxHpOnLastRefreshField = AccessTools.Field(typeof(NHealthBar), "_maxHpOnLastRefresh");

    internal static NinePatchRect? GetBurnForeground(NHealthBar bar)
    {
        if (PoisonForegroundField?.GetValue(bar) is Control poisonFg)
        {
            return poisonFg.GetParent()?.GetNodeOrNull<NinePatchRect>(BurnNodeName);
        }
        return null;
    }

    private static NinePatchRect? EnsureBurnForeground(NHealthBar bar)
    {
        if (PoisonForegroundField?.GetValue(bar) is not NinePatchRect poisonFg)
            return null;

        var parent = poisonFg.GetParent();
        if (parent is null)
            return null;

        var existing = parent.GetNodeOrNull<NinePatchRect>(BurnNodeName);
        if (existing is not null)
            return existing;

        var burnFg = new NinePatchRect
        {
            Name = BurnNodeName,
            Visible = false,
            SelfModulate = BurnBarColor,
            ClipContents = true,
            TextureFilter = poisonFg.TextureFilter,
            TextureRepeat = poisonFg.TextureRepeat,
            Texture = poisonFg.Texture,
            PatchMarginLeft = poisonFg.PatchMarginLeft,
            PatchMarginRight = poisonFg.PatchMarginRight,
            PatchMarginTop = poisonFg.PatchMarginTop,
            PatchMarginBottom = poisonFg.PatchMarginBottom,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        burnFg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        burnFg.OffsetLeft = 0f;
        burnFg.OffsetRight = 0f;
        burnFg.OffsetTop = poisonFg.OffsetTop;
        burnFg.OffsetBottom = poisonFg.OffsetBottom;

        parent.AddChild(burnFg);

        // Place directly after PoisonForeground (and before HpForeground) so HpForeground's right edge
        // overlaps cleanly over BurnForeground just like PoisonForeground.
        int poisonIdx = poisonFg.GetIndex();
        parent.MoveChild(burnFg, poisonIdx + 1);
        return burnFg;
    }

    private static float GetMaxFgWidth(NHealthBar bar)
    {
        float expected = ExpectedMaxFgWidthField is not null ? (float)ExpectedMaxFgWidthField.GetValue(bar)! : -1f;
        if (expected > 0f)
            return expected;
        return HpForegroundContainerField?.GetValue(bar) is Control container ? container.Size.X : 0f;
    }

    private static float GetFgWidth(Creature creature, int amount, float maxFgWidth)
    {
        if (creature.MaxHp <= 0)
            return 0f;

        float val = (float)amount / creature.MaxHp * maxFgWidth;
        return Math.Max(val, creature.CurrentHp > 0 ? 12f : 0f);
    }

    [HarmonyPatch(nameof(NHealthBar._Ready))]
    [HarmonyPostfix]
    private static void ReadyPostfix(NHealthBar __instance)
    {
        EnsureBurnForeground(__instance);
    }

    [HarmonyPatch("RefreshForeground")]
    [HarmonyPostfix]
    private static void RefreshForegroundPostfix(NHealthBar __instance)
    {
        var burnFg = EnsureBurnForeground(__instance);
        if (burnFg is null)
            return;

        var creature = CreatureField?.GetValue(__instance) as Creature;
        var hpFg = HpForegroundField?.GetValue(__instance) as Control;
        var poisonFg = PoisonForegroundField?.GetValue(__instance) as Control;
        var doomFg = DoomForegroundField?.GetValue(__instance) as Control;
        if (creature is null || hpFg is null)
        {
            burnFg.Visible = false;
            return;
        }

        if (creature.CurrentHp <= 0 || creature.HpDisplay.IsInfinite())
        {
            burnFg.Visible = false;
            return;
        }

        int igniteDmg = creature.GetPowerAmount<IgnitePower>();
        if (igniteDmg <= 0)
        {
            burnFg.Visible = false;
            burnFg.OffsetLeft = 0f;
            return;
        }

        int poisonDmg = creature.GetPower<PoisonPower>()?.CalculateTotalDamageNextTurn() ?? 0;
        if (poisonDmg >= creature.CurrentHp)
        {
            // Poison alone already covers the entire bar as lethal.
            burnFg.Visible = false;
            return;
        }

        float maxFgWidth = GetMaxFgWidth(__instance);
        float fullOffsetRight = GetFgWidth(creature, creature.CurrentHp, maxFgWidth) - maxFgWidth;
        int totalDot = poisonDmg + igniteDmg;

        burnFg.Visible = true;
        float burnRightOffset = poisonDmg > 0
            ? GetFgWidth(creature, creature.CurrentHp - poisonDmg, maxFgWidth) - maxFgWidth
            : fullOffsetRight;

        if (totalDot >= creature.CurrentHp)
        {
            burnFg.OffsetLeft = 0f;
            burnFg.OffsetRight = burnRightOffset;
            hpFg.Visible = false;
        }
        else
        {
            float remWidth = GetFgWidth(creature, creature.CurrentHp - totalDot, maxFgWidth);
            hpFg.OffsetRight = remWidth - maxFgWidth;
            hpFg.Visible = true;
            burnFg.OffsetLeft = Math.Max(0f, remWidth - burnFg.PatchMarginLeft);
            burnFg.OffsetRight = burnRightOffset;
        }

        // Update Doom lethal preview to account for Ignite alongside Poison.
        if (doomFg is not null && creature.HasPower<DoomPower>())
        {
            int doomAmount = creature.GetPowerAmount<DoomPower>();
            if (doomAmount > 0 && doomAmount >= creature.CurrentHp - totalDot)
            {
                if (totalDot >= creature.CurrentHp)
                {
                    hpFg.Visible = false;
                    doomFg.Visible = false;
                }
                else
                {
                    doomFg.Visible = true;
                    doomFg.OffsetRight = hpFg.OffsetRight;
                    hpFg.Visible = false;
                }
            }
        }
    }

    [HarmonyPatch("RefreshMiddleground")]
    [HarmonyPrefix]
    private static void RefreshMiddlegroundPrefix(NHealthBar __instance, out bool __state)
    {
        __state = false;
        var creature = CreatureField?.GetValue(__instance) as Creature;
        if (creature is null || creature.CurrentHp <= 0)
            return;

        int lastHp = CurrentHpOnLastRefreshField is not null ? (int)CurrentHpOnLastRefreshField.GetValue(__instance)! : -1;
        int lastMax = MaxHpOnLastRefreshField is not null ? (int)MaxHpOnLastRefreshField.GetValue(__instance)! : -1;
        __state = creature.CurrentHp != lastHp || creature.MaxHp != lastMax;
    }

    [HarmonyPatch("RefreshMiddleground")]
    [HarmonyPostfix]
    private static void RefreshMiddlegroundPostfix(NHealthBar __instance, bool __state)
    {
        if (!__state)
            return;

        var burnFg = GetBurnForeground(__instance);
        var poisonFg = PoisonForegroundField?.GetValue(__instance) as Control;
        var hpMiddleground = HpMiddlegroundField?.GetValue(__instance) as Control;
        if (burnFg is null || !burnFg.Visible || (poisonFg?.Visible ?? false) || hpMiddleground is null)
            return;

        // Vanilla targeted _hpForeground.OffsetRight (which was shrunk by Burn). Retarget to the true HP right edge.
        float targetRight = burnFg.OffsetRight;
        bool grew = targetRight >= hpMiddleground.OffsetRight;
        var oldTween = MiddlegroundTweenField?.GetValue(__instance) as Tween;
        oldTween?.Kill();
        var tween = __instance.CreateTween();
        tween.TweenProperty(hpMiddleground, "offset_right", targetRight - 2f, 1.0)
            .SetDelay(grew ? 0.0 : 1.0)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Expo);
        MiddlegroundTweenField?.SetValue(__instance, tween);
    }

    [HarmonyPatch("RefreshText")]
    [HarmonyPostfix]
    private static void RefreshTextPostfix(NHealthBar __instance)
    {
        var creature = CreatureField?.GetValue(__instance) as Creature;
        var hpLabel = HpLabelField?.GetValue(__instance) as MegaLabel;
        if (creature is null || hpLabel is null)
            return;

        if (creature.CurrentHp <= 0 || !creature.HpDisplay.ShowsNumbers() || creature.HpDisplay == HpDisplay.InfiniteWithNumbers)
            return;

        int igniteDmg = creature.GetPowerAmount<IgnitePower>();
        if (igniteDmg <= 0)
            return;

        int poisonDmg = creature.GetPower<PoisonPower>()?.CalculateTotalDamageNextTurn() ?? 0;
        if (poisonDmg >= creature.CurrentHp)
            return;

        int totalDot = poisonDmg + igniteDmg;
        if (totalDot >= creature.CurrentHp)
        {
            hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, BurnLethalFontColor);
            hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, BurnLethalOutlineColor);
            return;
        }

        int doomAmount = creature.GetPowerAmount<DoomPower>();
        if (doomAmount > 0 && creature.HasPower<DoomPower>() && doomAmount >= creature.CurrentHp - totalDot)
        {
            hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, DoomLethalFontColor);
            hpLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, DoomLethalOutlineColor);
        }
    }
}
