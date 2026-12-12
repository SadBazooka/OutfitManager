using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Comfort.Common;
using EFT;
using EFT.Customization;
using EFT.Hideout;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Loader = EFT.Hideout.InventoryEquipmentStashLoader;

namespace OutfitManager
{
    internal static class MannequinClothes
    {
        internal const float PoseWidth = 180, ClothingWidth = 300, ColumnGap = 12, ControlHeight = 31;

        internal static IEnumerable<CustomizationSuite> Available(EPlayerSide side) =>
            Singleton<CustomizationSolver>.Instance.GetAvailableSuites(side);

        // EquipmentPresetsPanel.OnPantsChanged saves the model ID, not the suite ID.
        static string Saved(string id, EBodyModelPart part) =>
            PlayerPrefs.GetString($"MannequinSuit {id} {part}");

        internal static List<CustomizationSuite> Selected(string id, EPlayerSide side)
            => Resolve(Available(side), Saved(id, EBodyModelPart.Body), Saved(id, EBodyModelPart.Feet));

        static List<CustomizationSuite> Resolve(IEnumerable<CustomizationSuite> available, string top, string bottom)
        {
            var result = new List<CustomizationSuite>(2);
            foreach (var suite in available)
            {
                var model = suite is UpperBodySuit ? top : suite is LowerBodySuit ? bottom : null;
                if (string.IsNullOrEmpty(model) || model == Loader.MANNEQUIN_BODY_SUIT_ID ||
                    model == Loader.MANNEQUIN_LOWER_SUIT_ID || !suite.MainBodyPartItem.EqualsToString(model))
                    continue;
                if (!result.Exists(s => s.MainBodyPart == suite.MainBodyPart))
                    result.Add(suite);
                if (result.Count == 2) break;
            }
            return result;
        }

        // The same list is passed to each switcher in the panel.
        static readonly ConditionalWeakTable<List<CustomizationSuite>, List<UpperBodySuit>> Tops = new();

        [HarmonyPatch(typeof(Loader), nameof(Loader.GetLowerSuits))]
        static class Pants
        {
            static void Postfix(EPlayerSide playerSide, List<CustomizationSuite> __result)
            {
                // Keep the mannequin default at index zero and include restricted mannequin meshes.
                var seen = new HashSet<MongoID>(__result.Select(s => s.Id));
                var tops = new List<UpperBodySuit>();
                foreach (var suite in Available(playerSide))
                    if (suite is UpperBodySuit top) tops.Add(top);
                    else if (suite is LowerBodySuit && seen.Add(suite.Id)) __result.Add(suite);
                Tops.Add(__result, tops);
            }
        }

        [HarmonyPatch(typeof(Loader), nameof(Loader.CreatePlayerVisualRepresentation))]
        static class LoadAppearance
        {
            static void Postfix(Loader __instance, InventoryEquipment equipment, PlayerVisualRepresentation __result)
            {
                var body = __result.Customization;
                body[EBodyModelPart.Feet] = new MongoID(Loader.MANNEQUIN_LOWER_SUIT_ID);
                foreach (var suit in Selected(equipment.Id, __instance._playerSide))
                    body[suit.MainBodyPart] = suit.MainBodyPartItem;
            }
        }

        [HarmonyPatch(typeof(MannequinVisualSwitcher), nameof(MannequinVisualSwitcher.Show))]
        static class TopPicker
        {
            static void Postfix(MannequinVisualSwitcher __instance, Item mannequin, List<CustomizationSuite> suites,
                Action<Item, CustomizationSuite> onPantsChanged)
            {
                try
                {
                    if (!Tops.TryGetValue(suites, out var available)) return;
                    var tops = available.ToList();
                    var basic = new MongoID(Loader.MANNEQUIN_BODY_SUIT_ID);
                    tops.Insert(0, new UpperBodySuit { Id = basic, Body = basic });
                    var saved = Saved(mannequin.Id, EBodyModelPart.Body);
                    var box = BuildRow(__instance);
                    box.Show(tops.Select((s, i) => i == 0 ? Strings.Get("Default mannequin top") : Clothing.DisplayName(s)));
                    box.UpdateValue(Math.Max(0, tops.FindIndex(s => !string.IsNullOrEmpty(saved) && s.Body.EqualsToString(saved))));
                    box.AddDisposable(box.OnValueChanged.Subscribe(i =>
                    {
                        if (i >= 0 && i < tops.Count) onPantsChanged(mannequin, tops[i]);
                    }));
                    __instance.AddDisposable(box.Close);
                    __instance.gameObject.AddComponent<OutfitPicker>().rack =
                        new RackTarget(box, __instance._pantsDropdown, tops, suites);
                }
                catch (Exception e) { Plugin.Log.LogError(e); }
            }

            static DropDownBox BuildRow(MannequinVisualSwitcher view)
            {
                var pose = view._poseDropdown;
                var pants = view._pantsDropdown;
                var poseGroup = pose.transform.parent;
                var pantsGroup = pants.transform.parent;
                var row = poseGroup.parent.GetComponent<HorizontalLayoutGroup>();
                var stack = view.GetComponent<VerticalLayoutGroup>();
                var container = view.transform.parent.GetComponent<VerticalLayoutGroup>();
                var top = UnityEngine.Object.Instantiate(pants, pantsGroup, false);
                top.name = "Top";

                // Keep the native content fitter. Reclaim space between mannequins for field labels.
                container.spacing = 10;
                stack.spacing = 4;
                row.spacing = ColumnGap;
                Column(row, pose, view._title, Strings.Get("Pose"), PoseWidth);
                Column(row, top, view._title, Strings.Game("Upper body", "Top"), ClothingWidth);
                Column(row, pants, view._title, Strings.Game("Lower body", "Bottom"), ClothingWidth);
                poseGroup.gameObject.SetActive(false);
                pantsGroup.gameObject.SetActive(false);
                return top;
            }

            static void Column(HorizontalLayoutGroup row, DropDownBox box, TMP_Text title, string text, float width)
            {
                var cell = new GameObject(text, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
                cell.SetParent(row.transform, false);
                var layout = cell.GetComponent<LayoutElement>();
                layout.preferredWidth = width;
                layout.preferredHeight = 49;

                var caption = UnityEngine.Object.Instantiate(title, cell, false);
                caption.text = text.ToUpperInvariant();
                caption.raycastTarget = false;
                caption.alignment = TextAlignmentOptions.Center;
                caption.color = new Color32(190, 193, 192, 255);
                Fit(caption, 11, 14);
                Stretch(caption.rectTransform, ControlHeight, 49);

                var rect = (RectTransform)box.transform;
                rect.SetParent(cell, false);
                Stretch(rect, 0, ControlHeight);
                Fit(box._currentValueText, 13, 18);
                var option = box._elementTemplate.GetComponentInChildren<TMP_Text>(true);
                if (option && option.transform.IsChildOf(rect)) Fit(option, 12, 17);
            }

            static void Stretch(RectTransform rect, float bottom, float top)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.right;
                rect.offsetMin = new Vector2(0, bottom);
                rect.offsetMax = new Vector2(0, top);
            }

            static void Fit(TMP_Text label, float min, float max)
            {
                label.fontSizeMin = min;
                label.fontSizeMax = max;
                label.enableAutoSizing = true;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Ellipsis;
            }
        }

        // Vanilla reloads the entire pants list for every unrecognised top.
        // Retain only the selected mesh and ignore stale completions after switching or closing.
        sealed class Skin
        {
            internal int Revision;
            internal Action Release;
        }

        static readonly ConditionalWeakTable<Loader, Dictionary<(Item, EBodyModelPart), Skin>> Skins = new();

        [HarmonyPatch(typeof(Loader), nameof(Loader.UpdateMannequinSuit))]
        static class Change
        {
            static bool Prefix(Loader __instance, Item equipment, CustomizationSuite suite, ref Task __result)
            {
                __result = ChangeSkin(__instance, equipment, suite);
                return false;
            }
        }

        static async Task ChangeSkin(Loader loader, Item item, CustomizationSuite suite)
        {
            if (!loader.LoadedPlayerModels.TryGetValue(item, out var model)) return;
            var slots = Skins.GetOrCreateValue(loader);
            var key = (item, suite.MainBodyPart);
            if (!slots.TryGetValue(key, out var skin)) slots[key] = skin = new Skin();
            var revision = ++skin.Revision;
            var retained = false;
            var token = await loader.LoadBundles(new List<CustomizationSuite> { suite });
            try
            {
                if (revision != skin.Revision || !loader.LoadedPlayerModels.TryGetValue(item, out var current) ||
                    current != model || !model.PlayerBody) return;
                var bundle = Singleton<CustomizationSolver>.Instance.GetBundle(suite.MainBodyPartItem);
                model.PlayerBody.SetSkin(new KeyValuePair<EBodyModelPart, ResourceKey>(suite.MainBodyPart, bundle),
                    model.PlayerBody.SkeletonRootJoint);
                skin.Release?.Invoke();
                skin.Release = () => token.Release();
                retained = true;
            }
            finally { if (!retained) token.Release(); }
        }

        [HarmonyPatch(typeof(Loader), nameof(Loader.Dispose))]
        static class Cleanup
        {
            static void Postfix(Loader __instance)
            {
                if (!Skins.TryGetValue(__instance, out var slots)) return;
                Skins.Remove(__instance);
                foreach (var skin in slots.Values)
                {
                    skin.Revision++;
                    skin.Release?.Invoke();
                }
            }
        }
    }
}
