using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Packmaster.Core;

/// <summary>
/// Fixes a vanilla StS 2 VigorPower bug where gaining additional Vigor mid-attack
/// (for example, MakeshiftSwordPower triggering when Entomancer's PersonalHivePower creates
/// a Dazed on hit) causes VigorPower to survive AfterAttack with its internal
/// <c>commandToModify</c> still pointing to the completed AttackCommand — permanently disabling
/// Vigor damage and consumption on all subsequent attacks that combat.
/// </summary>
[HarmonyPatch(typeof(VigorPower), nameof(VigorPower.AfterAttack))]
internal static class VigorPowerAfterAttackFixPatch
{
    private static readonly FieldInfo? InternalDataField =
        AccessTools.Field(typeof(PowerModel), "_internalData");
    private static readonly Type? VigorDataType =
        typeof(VigorPower).GetNestedType("Data", BindingFlags.NonPublic);
    private static readonly FieldInfo? CommandToModifyField =
        VigorDataType?.GetField("commandToModify", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly FieldInfo? AmountWhenAttackStartedField =
        VigorDataType?.GetField("amountWhenAttackStarted", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    [HarmonyPostfix]
    private static void Postfix(VigorPower __instance, AttackCommand command, ref Task __result)
    {
        if (InternalDataField is null || CommandToModifyField is null || AmountWhenAttackStartedField is null)
            return;

        __result = ClearStaleCommandAfterAttackAsync(__instance, command, __result);
    }

    private static async Task ClearStaleCommandAfterAttackAsync(
        VigorPower vigor,
        AttackCommand command,
        Task originalTask)
    {
        await originalTask;

        var data = InternalDataField!.GetValue(vigor);
        if (data is not null && ReferenceEquals(CommandToModifyField!.GetValue(data), command))
        {
            CommandToModifyField.SetValue(data, null);
            AmountWhenAttackStartedField!.SetValue(data, 0);
        }
    }
}
