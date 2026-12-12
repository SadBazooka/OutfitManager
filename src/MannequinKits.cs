using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using EFT;
using EFT.Builds;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Builds;
using HarmonyLib;

namespace OutfitManager
{
    [HarmonyPatch(typeof(EquipmentBuildsScreen), nameof(EquipmentBuildsScreen.GetVisualEquipmentState))]
    internal static class MannequinPreview
    {
        static void Postfix(EquipmentBuild ____currentBuild, ref PlayerVisualRepresentation __result)
        {
            if (____currentBuild.BuildType != EEquipmentBuildType.Storage) return;
            try
            {
                var clothes = new BodyCustomization(__result.Customization);
                foreach (var suite in MannequinClothes.Selected(____currentBuild.Equipment.Id, __result.Info.Side))
                    suite.SetClothingsToProfile(clothes);
                __result = new PlayerVisualRepresentation(__result.Info, clothes, __result.Equipment);
            }
            catch (Exception e) { Plugin.Log.LogError(e); }
        }
    }

    [HarmonyPatch(typeof(EquipmentBuildsScreen), nameof(EquipmentBuildsScreen.ApplyBuild))]
    internal static class MannequinEquip
    {
        // Only wrap the successful transfer branch. Exchange calls the same network
        // method separately and must not inherit the mannequin clothing.
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var send = typeof(EquipmentBuildsScreen).GetMethod(nameof(EquipmentBuildsScreen.SendOperationsToBackend));
            var session = typeof(EquipmentBuildsScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic);
            var wrapper = typeof(MannequinEquip).GetMethod(nameof(Equip), BindingFlags.Static | BindingFlags.NonPublic);
            bool found = false;
            foreach (var instruction in instructions)
            {
                if (session != null && instruction.Calls(send))
                {
                    found = true;
                    yield return new CodeInstruction(OpCodes.Ldarg_1).MoveLabelsFrom(instruction);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, session);
                    yield return new CodeInstruction(OpCodes.Call, wrapper);
                }
                else yield return instruction;
            }
            if (!found) Plugin.Log.LogWarning("Kits transfer call missing. Mannequin clothing will not be applied.");
        }

        static async Task Equip(EquipmentBuildsScreen screen, IEnumerable<IOperationResult> operations,
            EquipmentBuild build, IEftSession session)
        {
            var profile = session.Profile;
            var id = build.BuildType == EEquipmentBuildType.Storage ? build.Equipment.Id : null;
            await screen.SendOperationsToBackend(operations);
            if (id == null || profile.Side == EPlayerSide.Savage) return;
            try
            {
                var suits = MannequinClothes.Selected(id, profile.Side);
                if (suits.Count == 0) return;
                var changes = suits.Select(s => new AvailableCustomization(s.Id, ECustomizationType.Suite)).ToArray();
                if ((await session.ApplyCustomization(changes)).Failed)
                {
                    Plugin.Log.LogWarning("SPT declined the mannequin clothing change.");
                    return;
                }
                foreach (var suit in suits) suit.SetClothingsToProfile(profile.Customization);
            }
            catch (Exception e) { Plugin.Log.LogError(e); }
        }
    }
}
