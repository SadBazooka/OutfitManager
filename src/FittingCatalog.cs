using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Comfort.Common;
using Diz.Resources;
using EFT;
using EFT.Customization;
using EFT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OutfitManager
{
    internal sealed class CatalogThumbnail : MonoBehaviour
    {
        internal RawImage Picture;
        internal TextMeshProUGUI Caption;
        OutfitPreview preview;
        string top, bottom;
        bool upper;

        internal void Bind(OutfitPreview source, string nextTop, string nextBottom, bool isUpper)
        {
            if (preview == source && top == nextTop && bottom == nextBottom && upper == isUpper) return;
            preview = source;
            top = nextTop;
            bottom = nextBottom;
            upper = isUpper;
            Picture.texture = null;
            Picture.enabled = false;
            enabled = preview && top != null && bottom != null;
            Caption.enabled = !enabled;
            if (enabled)
            {
                Picture.uvRect = upper ? new Rect(.1f,.37f,.8f,.56f) : new Rect(.12f,.03f,.76f,.53f);
                Caption.text = "…";
                Caption.enabled = true;
            }
        }

        void Update()
        {
            var texture = preview.Get(top,bottom,false);
            if (texture)
            {
                Picture.texture = texture;
                Picture.enabled = true;
                Caption.enabled = false;
                enabled = false;
            }
            else if (preview.Failed(top,bottom,false))
            {
                Caption.text = Strings.Get("No image");
                enabled = false;
            }
        }
    }

    internal sealed partial class OutfitPicker
    {
        sealed class CatalogEntry
        {
            internal CustomizationSuite Suite;
            internal string Name, Description;
            internal bool Upper, Requested, Finished;
            internal int Index;
            internal Sprite Sprite;
        }

        sealed class CatalogRow
        {
            internal RectTransform Root, Selected;
            internal TextMeshProUGUI Name, Category, Fallback;
            internal Image Icon;
            internal CatalogEntry Entry;
            internal ClothingItem Trader;
            internal CatalogThumbnail Thumbnail;
        }

        RectTransform catalogRoot;
        Action refreshCatalog;
        CancellationTokenSource catalogCancellation;
        readonly List<Sprite> catalogOwnedSprites = new List<Sprite>();

        void ClearCatalog()
        {
            refreshCatalog = null;
            catalogCancellation?.Cancel();
            catalogCancellation?.Dispose();
            catalogCancellation = null;
            Discard(catalogRoot);
            catalogRoot = null;
            foreach (var sprite in catalogOwnedSprites) DestroyCatalogSprite(sprite);
            catalogOwnedSprites.Clear();
        }

        static void DestroyCatalogSprite(Sprite sprite)
        {
            if (!sprite) return;
            Destroy(sprite.texture);
            Destroy(sprite);
        }

        void DrawClothingCatalog(RectTransform parent, float width, float height,
            List<CustomizationSuite> tops, List<CustomizationSuite> bottoms, Action<bool, int> select)
        {
            ClearCatalog();
            catalogCancellation = new CancellationTokenSource();
            var token = catalogCancellation.Token;
            catalogRoot = Box(parent, "Clothing catalog", 0, 0, width, height);
            float searchWidth = Mathf.Round((width-20)*.46f);
            var search = NativeTextInput(catalogRoot, Strings.Get("Search clothing"), 8, 4, searchWidth, 32, search: true);

            var entries = new List<CatalogEntry>(tops.Count + bottoms.Count);
            void Add(List<CustomizationSuite> suites, bool upper)
            {
                for (int i = 0; i < suites.Count; i++)
                {
                    string key = suites[i].DescriptionLocalizationKey;
                    string description = key.Localized();
                    entries.Add(new CatalogEntry { Suite = suites[i], Upper = upper, Index = i,
                        Name = Clothing.DisplayName(suites[i]), Description = string.IsNullOrWhiteSpace(description) ||
                            description == key ? (upper ? Strings.Game("Upper body", "Upper body") : Strings.Game("Lower body", "Lower body")) : description });
                }
            }
            Add(tops, true);
            Add(bottoms, false);

            var nativeView = Array.Find(Resources.FindObjectsOfTypeAll<TacticalClothingView>(), v => v._clothingItemTemplate);
            var template = nativeView ? nativeView._clothingItemTemplate : null;
            var nativeIcon = template ? template._clothingIcon : null;
            var iconSize = nativeIcon ? nativeIcon.rectTransform.rect.size : Vector2.zero;
            var renderSize = iconSize.x >= 1 && iconSize.y >= 1
                ? new IntVec2(Mathf.RoundToInt(iconSize.x), Mathf.RoundToInt(iconSize.y)) : new IntVec2(128,128);
            var traderScroll = nativeView && nativeView._upperBodyList
                ? nativeView._upperBodyList.GetComponentInParent<ScrollRect>(true) : null;
            var barTemplate = traderScroll ? traderScroll.verticalScrollbar : null;
            float barWidth = barTemplate ? Mathf.Max(8, ((RectTransform)barTemplate.transform).rect.width) : 0;
            float lineWidth = width-16 - (barTemplate ? barWidth+4 : 0);
            const float pitch = 104;
            int columns = width >= 590 ? 2 : 1;
            var clip = Box(catalogRoot, "Garments", 8, 73, lineWidth, Mathf.Max(1, height-79));
            Paint(clip, Color.clear);
            clip.gameObject.AddComponent<RectMask2D>();
            var scroll = clip.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = clip;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = pitch;
            var content = Box(clip, "Garment rows", 0, 0, lineWidth, 1);
            scroll.content = content;
            Scrollbar scrollbar = null;
            if (barTemplate)
            {
                scrollbar = Instantiate(barTemplate,catalogRoot,false);
                scrollbar.onValueChanged = new Scrollbar.ScrollEvent();
                Place((RectTransform)scrollbar.transform,width-8-barWidth,73,barWidth,clip.rect.height);
                scroll.verticalScrollbar = scrollbar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            var empty = Label(clip, Strings.Get("No matching clothing"), 5, 0, width-26, 55, 15, Accent, TextAnchor.MiddleCenter);

            var filtered = new List<CatalogEntry>();
            var upperEntries = new List<CatalogEntry>();
            var lowerEntries = new List<CatalogEntry>();
            var rows = new List<CatalogRow>();
            var tabs = new Tab[3];
            string[] categories = { Strings.Game("All", "All"), Strings.Get("Tops"), Strings.Get("Bottoms") };
            float cardWidth = (lineWidth - 4*(columns-1))/columns;
            var headerTemplate = nativeView ? Array.Find(nativeView.GetComponentsInChildren<TextMeshProUGUI>(true),
                label => label.name == "Header" && label.transform.parent.name == "UpperBody") : null;
            TextMeshProUGUI Heading(float x)
            {
                if (!headerTemplate) return Label(catalogRoot,"",x,42,cardWidth-4,27,18,Ink);
                var label = Instantiate(headerTemplate,catalogRoot,false);
                var localizer = label.GetComponent<LocalizedText>();
                if (localizer) localizer.enabled = false;
                Place(label.rectTransform,x,42,cardWidth-4,27);
                label.raycastTarget = false;
                label.gameObject.SetActive(true);
                return label;
            }
            var heading = Heading(10);
            var lowerHeading = Heading(14+cardWidth);
            lowerHeading.text = Strings.Game("Lower body", "Lower body");
            bool loading = false;
            int category = 0;
            var builds = Array.Find(Resources.FindObjectsOfTypeAll<EquipmentBuildsScreen>(), screen => screen._standardBuildsTab);
            var tabTemplate = builds ? builds._standardBuildsTab : Array.Find(Resources.FindObjectsOfTypeAll<Tab>(),
                tab => tab.GetType() == typeof(Tab) && tab.transform.Find("Normal/Text") && tab.transform.Find("Selected/Text"));
            if (!tabTemplate) throw new InvalidOperationException(Strings.Get("The game's category tabs are unavailable."));
            for (int i = 0; i < categories.Length; i++)
            {
                int index = i;
                float w = (width-searchWidth-30)/3;
                var tab = tabs[i] = Instantiate(tabTemplate, catalogRoot, false);
                tab.name = categories[i];
                tab.Init(null);
                if (tab.LocalizedText) tab.LocalizedText.enabled = false;
                foreach (var label in tab.GetComponentsInChildren<TMP_Text>(true))
                {
                    label.text = categories[i];
                    FitCaption(label);
                }
                Place((RectTransform)tab.transform, 14+searchWidth+i*(w+4), 4, w, 32);
                tab.SetInteractable(true);
                tab.OnSelectionChanged += (_, selected) => {
                    if (!selected || category == index) return;
                    category = index;
                    Filter();
                };
                tab.gameObject.SetActive(true);
            }

            int pool = Mathf.Min(Mathf.Max(tops.Count,bottoms.Count)*columns, (Mathf.CeilToInt(clip.rect.height / pitch) + 1)*columns);
            for (int i = 0; i < pool; i++)
            {
                var row = new CatalogRow();
                void Choose()
                {
                    if (row.Entry == null) return;
                    select(row.Entry.Upper, row.Entry.Index);
                    if (!token.IsCancellationRequested) Refresh();
                }
                if (template && template._clothingIcon && template._clothingName && template._clothingDescription)
                {
                    var card = Instantiate(template, content, false);
                    card.enabled = false;
                    row.Trader = card;
                    row.Root = (RectTransform)card.transform;
                    Place(row.Root, 0, 0, cardWidth, pitch-4);
                    row.Icon = card._clothingIcon;
                    row.Name = card._clothingName;
                    row.Category = card._clothingDescription;
                    var obtained = card.transform.Find("DefaultState/RightTexts/ObtainedText");
                    if (obtained)
                    {
                        var label = obtained.GetComponent<TMP_Text>();
                        var localized = obtained.GetComponent<LocalizedText>();
                        if (localized) localized.enabled = false;
                        var caption = "ClothingItem/Obtained".Localized();
                        if (label) label.text = string.IsNullOrWhiteSpace(caption) || caption == "ClothingItem/Obtained" ? "Obtained" : caption;
                    }
                    var equipped = card.transform.Find("DefaultState/RightTexts/EquippedText");
                    if (equipped)
                    {
                        var localized = equipped.GetComponent<LocalizedText>();
                        if (localized) localized.enabled = false;
                        var text = equipped.GetComponent<TMP_Text>();
                        if (text) text.text = Strings.Get("TRYING ON");
                    }
                    if (card._internalObtainIcon) card._internalObtainIcon.SetActive(false);
                    if (card._externalObtainIcon) card._externalObtainIcon.SetActive(false);
                    foreach (var graphic in card.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                    var hit = Box(row.Root,"Try garment",0,0,0,0);
                    Stretch(hit);
                    var button = hit.gameObject.AddComponent<Button>();
                    button.targetGraphic = Paint(hit,Color.clear);
                    button.transition = Selectable.Transition.None;
                    button.onClick.AddListener(Choose);
                    var hover = hit.gameObject.AddComponent<OutfitHover>();
                    hover.Enter = () => { card.SetHovered(true); card._hoveredIcon.SetActive(false); };
                    hover.Exit = () => card.SetHovered(false);
                    card.SetHovered(false);
                    card.gameObject.SetActive(true);
                }
                else
                {
                    row.Root = MakeButton(content, "", 0, 0, cardWidth, pitch-4, Choose);
                    var well = Box(row.Root, "Garment image", 4, 4, 96, pitch-12);
                    Paint(well, new Color32(33,35,32,255)).raycastTarget = false;
                    row.Icon = Paint(Box(well, "Icon", 3, 3, 90, pitch-18), Color.white);
                    row.Name = Label(row.Root, "", 112, 14, cardWidth-124, 48, 19, Ink);
                    row.Category = Label(row.Root, "", 112, 65, cardWidth-124, 22, 12, Accent);
                    row.Selected = Box(row.Root, "Selected", 0, 0, 3, pitch-4);
                    Paint(row.Selected, Accent).raycastTarget = false;
                }
                row.Root.name = "Garment";
                row.Name.enableWordWrapping = true;
                row.Name.richText = false;
                row.Icon.raycastTarget = false;
                row.Icon.preserveAspect = true;
                var portrait = Box(row.Icon.rectTransform,"Garment crop",0,0,0,0);
                Stretch(portrait);
                row.Thumbnail = portrait.gameObject.AddComponent<CatalogThumbnail>();
                row.Thumbnail.Picture = portrait.gameObject.AddComponent<RawImage>();
                row.Thumbnail.Picture.raycastTarget = false;
                row.Thumbnail.Picture.enabled = false;
                row.Fallback = Label(portrait,"…",0,0,0,0,12,Accent,TextAnchor.MiddleCenter);
                Stretch(row.Fallback.rectTransform);
                row.Thumbnail.Caption = row.Fallback;
                row.Thumbnail.enabled = false;
                rows.Add(row);
            }


            void PaintRow(CatalogRow row)
            {
                var entry = row.Entry;
                row.Icon.sprite = entry.Sprite;
                row.Icon.enabled = entry.Sprite;
                bool fallback = entry.Finished && !entry.Sprite && preview;
                var id = entry.Suite.Id.ToString();
                row.Thumbnail.Bind(fallback ? preview : null, fallback ? (entry.Upper ? id : fittingTop) : null,
                    fallback ? (entry.Upper ? fittingBottom : id) : null, entry.Upper);
                if (!fallback)
                {
                    row.Fallback.enabled = !entry.Sprite;
                    row.Fallback.text = entry.Finished ? Strings.Get("No image") : "…";
                }
                bool selected = id == (entry.Upper ? fittingTop : fittingBottom);
                if (row.Trader)
                {
                    row.Trader.SetItemState(selected ? ClothingItem.EClothingItemState.Selected : ClothingItem.EClothingItemState.Purchased);
                    row.Trader.SetPreviewState(false);
                    row.Trader._hoveredIcon.SetActive(false);
                    row.Trader._clothingIconBorder.color = selected ? Accent : new Color32(114,116,105,170);
                }
                else row.Selected.gameObject.SetActive(selected);
                row.Category.text = entry.Description;
            }

            async Task LoadVisible()
            {
                if (loading) return;
                loading = true;
                ClothingIconCreator renderer = null;
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        var row = rows.Find(r => r.Entry != null && !r.Entry.Requested);
                        if (row == null) break;
                        var entry = row.Entry;
                        entry.Requested = true;
                        try
                        {
                            var solver = Singleton<CustomizationSolver>.Instance;
                            var garment = solver?.GetItem(entry.Suite.MainBodyPartItem);
                            if (garment != null)
                            {
                                var shared = Singleton<ClothingIconCreator>.Instance;
                                bool useCache = shared != null && garment.Name != null && garment.Prefab?.path != null;
                                int hash = useCache ? IconsHash.GetClothingHash(garment) : 0;
                                if (useCache && shared.TryGetCachedIcon(hash, out var cached))
                                    entry.Sprite = cached.Sprite;
                                else if (useCache && shared.TryGetIconPath(hash, out var file))
                                {
                                    var icon = new ClothingIcon(hash);
                                    await shared.LoadFromUserCacheAsync(icon, file, renderSize);
                                    entry.Sprite = icon.Sprite;
                                }
                                if (!entry.Sprite && !token.IsCancellationRequested)
                                {
                                    var assets = Singleton<IEasyAssets>.Instance;
                                    if (assets != null && !string.IsNullOrEmpty(garment.Prefab?.path))
                                    {
                                        var bundle = assets.Retain(new[] { garment.Prefab.path }, null, token);
                                        try
                                        {
                                            await EasyAssetsExtensions.LoadBundles(bundle);
                                            token.ThrowIfCancellationRequested();
                                            // Own the staging object so closing the catalog cannot end Ragman's renderer.
                                            if (renderer == null) { renderer = new ClothingIconCreator(assets); renderer.Begin(); }
                                            var sprite = await renderer.GetItemSpriteAsync(garment, renderSize);
                                            if (token.IsCancellationRequested) DestroyCatalogSprite(sprite);
                                            else if (sprite) { entry.Sprite = sprite; catalogOwnedSprites.Add(sprite); }
                                        }
                                        finally { bundle.Release(); }
                                    }
                                }
                            }
                        }
                        catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
                        catch (Exception ex) { Plugin.Log.LogWarning("Clothing icon " + entry.Suite.Id + ": " + ex); }
                        entry.Finished = true;
                        if (!token.IsCancellationRequested)
                            foreach (var visible in rows) if (visible.Entry == entry) PaintRow(visible);
                    }
                }
                finally
                {
                    renderer?.End();
                    renderer?.Dispose();
                    loading = false;
                }
            }

            void Refresh()
            {
                int first = Mathf.Clamp(Mathf.FloorToInt(content.anchoredPosition.y / pitch), 0,
                    Mathf.Max(0, (filtered.Count-1)/columns))*columns;
                for (int i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    int index = first+i;
                    row.Entry = index < filtered.Count ? filtered[index] : null;
                    row.Root.gameObject.SetActive(row.Entry != null);
                    if (row.Entry == null) continue;
                    row.Root.anchoredPosition = new Vector2(index%columns*(cardWidth+4), -(index/columns)*pitch);
                    row.Name.text = row.Entry.Name;
                    PaintRow(row);
                }
                _ = LoadVisible();
            }

            void Filter()
            {
                string query = search.text.Trim();
                filtered.Clear();
                bool split = columns == 2 && category == 0;
                heading.text = split || category == 1 ? Strings.Game("Upper body", "Upper body") : category == 2 ? Strings.Game("Lower body", "Lower body") : Strings.Get("Clothing");
                lowerHeading.enabled = split;
                upperEntries.Clear();
                lowerEntries.Clear();
                foreach (var entry in entries)
                {
                    if ((category != 0 && entry.Upper != (category == 1)) ||
                        entry.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (split) (entry.Upper ? upperEntries : lowerEntries).Add(entry);
                    else filtered.Add(entry);
                }
                if (split)
                    for (int i = 0; i < Mathf.Max(upperEntries.Count,lowerEntries.Count); i++)
                    {
                        filtered.Add(i < upperEntries.Count ? upperEntries[i] : null);
                        filtered.Add(i < lowerEntries.Count ? lowerEntries[i] : null);
                    }
                for (int i = 0; i < tabs.Length; i++) tabs[i].UpdateVisual(category == i, false);
                scroll.StopMovement();
                content.sizeDelta = new Vector2(lineWidth, Mathf.Max(clip.rect.height, ((filtered.Count+columns-1)/columns)*pitch));
                content.anchoredPosition = Vector2.zero;
                if (scrollbar) scrollbar.gameObject.SetActive(content.rect.height > clip.rect.height);
                empty.enabled = filtered.Count == 0;
                Refresh();
            }

            search.onValueChanged.AddListener(_ => Filter());
            scroll.onValueChanged.AddListener(_ => Refresh());
            refreshCatalog = Refresh;
            Filter();
        }
    }
}
