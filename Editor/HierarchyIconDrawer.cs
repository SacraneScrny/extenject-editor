using UnityEditor;
using UnityEngine;
#if UNITY_6000_5_OR_NEWER
using Unity.Hierarchy;
#endif
#if UNITY_6000_6_OR_NEWER
using Unity.Hierarchy.Editor;
using UnityEngine.UIElements;
#endif

namespace Sackrany.ExtenjectEditor
{
    /// <summary>
    /// Draws role icons in the Hierarchy window, LEFT of the name (replaces the item icon).
    /// Standard Unity layout everywhere: UITK hierarchy (6000.6+) overrides item.Icon without
    /// touching margins; legacy IMGUI hierarchy draws over the default icon slot.
    /// Disjoint by construction from LeftCustomContainer drawers (e.g. HierarchyActiveToggle)
    /// and right-side drawers.
    /// </summary>
    [InitializeOnLoad]
    internal static class HierarchyIconDrawer
    {
        private const float IconSize = 16f;
        private const float BadgeSize = 22f; // target; clamped once to the live row height
        private static float s_ClampedBadge; // 0 = not measured yet (rows are uniform)

        private const string FadeUssClass = "extenject-row-fade";
        private const string LineUssClass = "extenject-row-line";
        private const string BadgeUssClass = "extenject-row-badge";
        private const string TriangleUssClass = "extenject-row-triangle";
        private const float LineWidth = 3f;
        private const float RowGap = 4f;
        private const float BadgeLeft = LineWidth + RowGap; // 7
        // Fade starts after the (possibly clamped) badge: BadgeLeft + EffectiveBadgeSize() + RowGap.
        private const float InfoFontSize = 11f;
        private const float InfoChevronAlpha = 0.85f;
        private const float InfoGapAfterOthers = 8f;
        private const float InfoChevronGap = 4f;
        private const float InfoRightReserve = TriangleWidth + RowGap; // room for the absolute triangle
        private const string InfoTextUssClass = "extenject-row-info";
        private const string InfoChevronUssClass = "extenject-row-chevron";
        private static readonly Color InfoTextColor = new Color(0.6f, 0.6f, 0.6f, 0.75f);
        private const float TriangleWidth = 12f;
        private const float TriangleHeight = 16f;
        private const int TriangleTexW = 24;
        private const int TriangleTexH = 32;

#if UNITY_6000_6_OR_NEWER
        private struct RowStyle
        {
            public readonly ExtenjectIconKind kind;
            public readonly bool orphan;

            public RowStyle(ExtenjectIconKind kind, bool orphan)
            {
                this.kind = kind;
                this.orphan = orphan;
            }
        }

        private static readonly System.Collections.Generic.Dictionary<VisualElement, RowStyle> s_TintedRows =
            new System.Collections.Generic.Dictionary<VisualElement, RowStyle>();
        private static readonly System.Collections.Generic.HashSet<HierarchyViewItem> s_TintedItems =
            new System.Collections.Generic.HashSet<HierarchyViewItem>();
        private static Color s_AppliedContextTint;
        private static Color s_AppliedInstallerTint;
        private static Color s_AppliedOrphanTint;
        private static bool s_HasAppliedTints;
#endif

        static HierarchyIconDrawer()
        {
#if UNITY_6000_6_OR_NEWER
            HierarchyWindow.BindViewItem += OnBindViewItem;
#endif
#if UNITY_6000_5_OR_NEWER
            EditorApplication.hierarchyWindowItemByEntityIdOnGUI += OnLegacyItemGUI;
#else
            EditorApplication.hierarchyWindowItemOnGUI += OnLegacyItemGUI;
#endif
            EditorApplication.hierarchyChanged += ZenjectTypeClassifier.ClearObjectCache;
#if UNITY_6000_6_OR_NEWER
            EditorApplication.projectChanged += delegate { RefreshRowTints(); };
            Undo.postprocessModifications += OnPostprocessModifications;
#endif
        }

#if UNITY_6000_6_OR_NEWER
        private static void OnBindViewItem(HierarchyWindow window, HierarchyView view, HierarchyViewItem item)
        {
            RefreshItem(item);
        }

        /// <summary>
        /// Full per-row visual sync (bind + live refresh share it): highlight, font,
        /// info, name strike and default icon. Always assigns state (rows are recycled).
        /// </summary>
        internal static void RefreshItem(HierarchyViewItem item)
        {
            var goHandler = item.Handler as HierarchyGameObjectHandler;
            if (goHandler == null)
                return;
            GameObject go = goHandler.GetGameObject(item.Node);
            if (go == null)
                return;

            if (!ExtenjectIconSettings.Enabled)
            {
                ResetItemVisuals(item);
                return;
            }

            ExtenjectIconKind kind = ZenjectTypeClassifier.GetHierarchyKind(go);
            // Alarm flag: orphan installers, contexts with missing list entries,
            // duplicate registrations and broken scripts. Shares the orphan color,
            // strike and splash in every drawer below.
            bool orphan = ZenjectTypeClassifier.IsOrphanInstaller(go)
                || ZenjectTypeClassifier.HasMissingInstallers(go)
                || ZenjectTypeClassifier.IsDuplicateInstaller(go)
                || ZenjectTypeClassifier.HasMissingComponents(go);

            ApplyRowHighlight(item, kind, orphan);
            ApplyRowFont(item, kind);
            ApplyRowInfo(item, go, kind, orphan);

            if (kind == ExtenjectIconKind.None)
                return;

            Texture2D texture;
            if (!ExtenjectIconSet.TryGet(kind, out texture) || texture == null)
                return;

            item.Icon.style.backgroundImage = new StyleBackground(texture);
        }

        /// <summary>
        /// Re-syncs all tracked (visible, role) rows: used after registration changes
        /// and toggles, where no rebind happens on its own.
        /// </summary>
        internal static void RefreshAllItems()
        {
            var items = new System.Collections.Generic.List<HierarchyViewItem>(s_TintedItems);
            foreach (HierarchyViewItem item in items)
            {
                if (item == null || item.panel == null)
                    continue;
                try
                {
                    RefreshItem(item);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[ExtenjectIcons] refresh failed: " + e.Message);
                }
            }
            EditorApplication.RepaintHierarchyWindow();
        }

        /// <summary>Strips every custom visual off one row and restores the defaults.</summary>
        private static void ResetItemVisuals(HierarchyViewItem item)
        {
            if (item == null)
                return;
            VisualElement row = null;
            try
            {
                row = item.RowContainer;
            }
            catch (System.Exception)
            {
                row = null;
            }
            if (row != null)
            {
                var dead = new System.Collections.Generic.List<VisualElement>();
                foreach (System.Collections.Generic.KeyValuePair<VisualElement, RowStyle> pair in s_TintedRows)
                {
                    if (pair.Key != null && pair.Key.parent == row)
                    {
                        pair.Key.style.display = DisplayStyle.None;
                        dead.Add(pair.Key);
                    }
                }
                foreach (VisualElement el in dead)
                    s_TintedRows.Remove(el);
            }
            try
            {
                var goHandler = item.Handler as HierarchyGameObjectHandler;
                GameObject go = goHandler != null ? goHandler.GetGameObject(item.Node) : null;
                if (go == null)
                    return;
                item.Icon.style.display = DisplayStyle.Flex;
                item.Name.text = go.name;
                item.Name.enableRichText = false;
                item.Name.style.unityFont = StyleKeyword.Null;
                item.Name.style.unityFontDefinition = StyleKeyword.Null;
            }
            catch (System.Exception)
            {
            }
            s_TintedItems.Remove(item);
        }

        /// <summary>
        /// Fixed left-anchored composition: vertical line at the row edge, our icon,
        /// fade to the row end. Gaps of RowGap between them. Unity's default icon is
        /// hidden while ours is shown (restored on recycle). No layout measuring needed.
        /// </summary>
        private static void ApplyRowHighlight(HierarchyViewItem item, ExtenjectIconKind kind, bool orphan)
        {
            VisualElement row = item.RowContainer;
            if (row == null)
                return;

            VisualElement fadeEl = GetRowElement(row, FadeUssClass, true);
            VisualElement lineEl = GetRowElement(row, LineUssClass, false);
            VisualElement badgeEl = GetRowElement(row, BadgeUssClass, false);
            VisualElement triangleEl = GetRowElement(row, TriangleUssClass, false);

            bool highlight = ExtenjectIconSettings.HighlightRows && IsRoleKind(kind);

            Texture2D fade = null;
            Texture2D icon = null;
            if (highlight)
            {
                if (!ExtenjectIconSet.TryGetRowFade(out fade) || fade == null
                    || !ExtenjectIconSet.TryGet(kind, out icon) || icon == null)
                    highlight = false;
            }

            if (!highlight)
            {
                HideRowElement(fadeEl);
                HideRowElement(lineEl);
                HideRowElement(badgeEl);
                HideRowElement(triangleEl);
                item.Icon.style.display = DisplayStyle.Flex;
                s_TintedItems.Remove(item);
                return;
            }

            Color tint = orphan
                ? ExtenjectIconConfigStore.OrphanTint
                : IsContextKind(kind)
                    ? ExtenjectIconConfigStore.ContextTint
                    : ExtenjectIconConfigStore.InstallerTint;

            SetupFadeElement(fadeEl, fade, tint);
            float badge = EffectiveBadgeSize();
            fadeEl.style.left = BadgeLeft + badge + RowGap;
            fadeEl.style.right = 0f;
            fadeEl.style.top = 0f;
            fadeEl.style.bottom = 0f;
            s_TintedRows[fadeEl] = new RowStyle(kind, orphan);

            lineEl.style.backgroundColor = new StyleColor(tint);
            lineEl.style.left = 0f;
            lineEl.style.width = LineWidth;
            lineEl.style.top = 0f;
            lineEl.style.bottom = 0f;
            lineEl.style.display = DisplayStyle.Flex;
            s_TintedRows[lineEl] = new RowStyle(kind, orphan);

            badgeEl.style.backgroundImage = new StyleBackground(icon);
            badgeEl.style.backgroundSize = new BackgroundSize(
                new Length(100f, LengthUnit.Percent), new Length(100f, LengthUnit.Percent));
            badgeEl.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            badgeEl.style.left = BadgeLeft;
            badgeEl.style.width = badge;
            badgeEl.style.height = badge;
            badgeEl.style.top = 0f;
            badgeEl.style.bottom = 0f;
            badgeEl.style.marginTop = StyleKeyword.Auto;
            badgeEl.style.marginBottom = StyleKeyword.Auto;
            badgeEl.style.display = DisplayStyle.Flex;
            s_TintedRows[badgeEl] = new RowStyle(kind, orphan);

            // Left-pointing triangle at the row end, same tint.
            triangleEl.style.backgroundImage = new StyleBackground(GetTriangleTexture());
            triangleEl.style.backgroundSize = new BackgroundSize(
                new Length(100f, LengthUnit.Percent), new Length(100f, LengthUnit.Percent));
            triangleEl.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            triangleEl.style.unityBackgroundImageTintColor = new StyleColor(tint);
            triangleEl.style.right = 0f;
            triangleEl.style.width = TriangleWidth;
            triangleEl.style.height = TriangleHeight;
            triangleEl.style.top = 0f;
            triangleEl.style.bottom = 0f;
            triangleEl.style.marginTop = StyleKeyword.Auto;
            triangleEl.style.marginBottom = StyleKeyword.Auto;
            triangleEl.style.display = DisplayStyle.Flex;
            s_TintedRows[triangleEl] = new RowStyle(kind, orphan);

            // Our badge replaces the default icon at the row edge.
            item.Icon.style.display = DisplayStyle.None;
            s_TintedItems.Add(item);

            ScheduleBadgeClamp(row, badgeEl);
        }

        /// <summary>Target badge, or the measured row-fit once known.</summary>
        private static float EffectiveBadgeSize()
        {
            return s_ClampedBadge > 0f ? s_ClampedBadge : BadgeSize;
        }

        /// <summary>
        /// Badge target is 22px, but the row height is Unity's: measure the live row
        /// once (all rows share the height) and shrink every badge to fit — no bleed
        /// into neighbour rows on any theme or scale.
        /// </summary>
        private static void ScheduleBadgeClamp(VisualElement row, VisualElement badgeEl)
        {
            if (s_ClampedBadge > 0f || row == null || badgeEl == null)
                return;
            badgeEl.schedule.Execute(() =>
            {
                if (s_ClampedBadge > 0f || row.panel == null)
                    return;
                float h = 0f;
                try
                {
                    h = row.resolvedStyle.height;
                }
                catch (System.Exception)
                {
                    h = 0f;
                }
                if (h <= 0f)
                    return;
                float clamped = Mathf.Min(BadgeSize, h);
                if (clamped < 8f)
                    clamped = 8f;
                s_ClampedBadge = clamped;
                if (!Mathf.Approximately(clamped, BadgeSize))
                    RefreshAllItems();
            });
        }

        private static void SetupFadeElement(VisualElement el, Texture2D texture, Color tint)
        {
            el.style.backgroundImage = new StyleBackground(texture);
            el.style.backgroundSize = new BackgroundSize(
                new Length(100f, LengthUnit.Percent), new Length(100f, LengthUnit.Percent));
            el.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            el.style.unityBackgroundImageTintColor = new StyleColor(tint);
            el.style.display = DisplayStyle.Flex;
        }

        private static Texture2D s_TriangleTexture;

        /// <summary>White left-pointing triangle on transparent, tinted per role on use.</summary>
        internal static Texture2D GetTriangleTexture()
        {
            if (s_TriangleTexture != null)
                return s_TriangleTexture;

            int w = TriangleTexW;
            int h = TriangleTexH;
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float edge = Mathf.Abs(2f * y / (h - 1) - 1f); // 0 center → 1 top/bottom
                int left = Mathf.RoundToInt(edge * w);
                for (int x = left; x < w; x++)
                    pixels[y * w + x] = Color.white;
            }

            s_TriangleTexture = new Texture2D(w, h, TextureFormat.RGBA32, true);
            s_TriangleTexture.SetPixels(pixels);
            s_TriangleTexture.Apply(true);
            s_TriangleTexture.hideFlags = HideFlags.HideAndDontSave;
            return s_TriangleTexture;
        }

        private static VisualElement GetRowElement(VisualElement row, string ussClass, bool atBack)
        {
            VisualElement el = row.Q<VisualElement>(className: ussClass);
            if (el != null)
                return el;

            el = new VisualElement();
            el.AddToClassList(ussClass);
            el.pickingMode = PickingMode.Ignore;
            el.style.position = Position.Absolute;
            el.style.display = DisplayStyle.None;
            if (atBack)
                row.Insert(0, el);
            else
                row.Add(el);
            return el;
        }

        private static void HideRowElement(VisualElement el)
        {
            if (el == null)
                return;
            el.style.display = DisplayStyle.None;
            s_TintedRows.Remove(el);
        }

        internal static void ClearRowHighlights()
        {
            foreach (VisualElement el in s_TintedRows.Keys)
            {
                if (el == null)
                    continue;
                el.style.display = DisplayStyle.None;
            }
            s_TintedRows.Clear();
            foreach (HierarchyViewItem item in s_TintedItems)
            {
                if (item == null || item.panel == null)
                    continue;
                try
                {
                    item.Icon.style.display = DisplayStyle.Flex;
                    var goHandler = item.Handler as HierarchyGameObjectHandler;
                    GameObject go = goHandler != null ? goHandler.GetGameObject(item.Node) : null;
                    if (go != null)
                    {
                        item.Name.text = go.name;
                        item.Name.enableRichText = false;
                        item.Name.style.unityFont = StyleKeyword.Null;
                        item.Name.style.unityFontDefinition = StyleKeyword.Null;
                    }
                }
                catch (System.Exception)
                {
                }
            }
            s_TintedItems.Clear();
        }

        /// <summary>
        /// Fires when the undo system records a change (e.g. a color tweak in the
        /// config Inspector) — the moment to re-tint live rows.
        /// </summary>
        private static UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
        {
            bool contextsTouched = false;
            if (modifications != null)
            {
                foreach (UndoPropertyModification modification in modifications)
                {
                    try
                    {
                        var component = modification.currentValue.target as Component;
                        if (component != null
                            && IsContextKind(ZenjectTypeClassifier.GetKind(component.GetType())))
                        {
                            contextsTouched = true;
                            break;
                        }
                    }
                    catch (System.Exception)
                    {
                    }
                }
            }
            if (contextsTouched)
            {
                ZenjectTypeClassifier.ClearObjectCache();
                RefreshAllItems();
            }
            RefreshRowTints();
            return modifications;
        }

        /// <summary>
        /// Re-applies config tints to already-bound rows (config edits don't rebind rows).
        /// Called on every recorded edit + project changes; skips work when colors
        /// didn't change. Prunes dead elements.
        /// </summary>
        internal static void RefreshRowTints()
        {
            if (s_TintedRows.Count == 0)
                return;

            Color contextTint = ExtenjectIconConfigStore.ContextTint;
            Color installerTint = ExtenjectIconConfigStore.InstallerTint;
            Color orphanTint = ExtenjectIconConfigStore.OrphanTint;
            if (s_HasAppliedTints
                && s_AppliedContextTint == contextTint
                && s_AppliedInstallerTint == installerTint
                && s_AppliedOrphanTint == orphanTint)
                return;
            s_AppliedContextTint = contextTint;
            s_AppliedInstallerTint = installerTint;
            s_AppliedOrphanTint = orphanTint;
            s_HasAppliedTints = true;

            System.Collections.Generic.List<VisualElement> dead = null;

            foreach (System.Collections.Generic.KeyValuePair<VisualElement, RowStyle> pair in s_TintedRows)
            {
                VisualElement el = pair.Key;
                if (el == null || el.panel == null)
                {
                    if (dead == null)
                        dead = new System.Collections.Generic.List<VisualElement>();
                    dead.Add(el);
                    continue;
                }
                Color tint = pair.Value.orphan
                    ? orphanTint
                    : IsContextKind(pair.Value.kind) ? contextTint : installerTint;
                if (el.ClassListContains(FadeUssClass) || el.ClassListContains(TriangleUssClass))
                    el.style.unityBackgroundImageTintColor = new StyleColor(tint);
                else if (el.ClassListContains(LineUssClass))
                    el.style.backgroundColor = new StyleColor(tint);
                else if (el.ClassListContains(InfoChevronUssClass))
                    el.style.color = new StyleColor(new Color(tint.r, tint.g, tint.b, InfoChevronAlpha));
            }

            if (dead != null)
            {
                foreach (VisualElement el in dead)
                    s_TintedRows.Remove(el);
            }
        }

        /// <summary>
        /// Role font for the row name (contexts/installers only, View excluded).
        /// Public item.Name inline style, reset on recycle — Unity's global fonts untouched.
        /// </summary>
        private static void ApplyRowFont(HierarchyViewItem item, ExtenjectIconKind kind)
        {
            if (!ExtenjectIconSettings.Enabled || !IsRoleKind(kind))
            {
                item.Name.style.unityFont = StyleKeyword.Null;
                item.Name.style.unityFontDefinition = StyleKeyword.Null;
                return;
            }

            Font font;
            UnityEngine.TextCore.Text.FontAsset fontAsset;
            bool hasFont = ExtenjectFontSet.TryGetRoleFont(out font) && font != null;
            bool hasAsset = ExtenjectFontSet.TryGetRoleFontAsset(out fontAsset) && fontAsset != null;
            if (!hasFont && !hasAsset)
            {
                item.Name.style.unityFont = StyleKeyword.Null;
                item.Name.style.unityFontDefinition = StyleKeyword.Null;
                return;
            }

            // Font definition wins over plain font in UITK; set both to cover both generators.
            if (hasFont)
                item.Name.style.unityFont = new StyleFont(font);
            if (hasAsset)
                item.Name.style.unityFontDefinition = new StyleFontDefinition(fontAsset);
        }

        /// <summary>
        /// Info group at the row's right edge (RightCustomContainer, after all other
        /// custom elements): dim info text + tinted chevron. Orphans get a red label
        /// and a struck-through name.
        /// </summary>
        private static void ApplyRowInfo(HierarchyViewItem item, GameObject go, ExtenjectIconKind kind, bool orphan)
        {
            if (orphan)
            {
                item.Name.enableRichText = true;
                item.Name.text = "<s>" + go.name + "</s>";
            }
            else
            {
                item.Name.enableRichText = false;
                item.Name.text = go.name;
            }

            VisualElement container = item.RightCustomContainer;
            if (container == null)
                return;

            Label textEl = GetInfoLabel(container, InfoTextUssClass, InfoGapAfterOthers);
            Label chevEl = GetInfoLabel(container, InfoChevronUssClass, InfoChevronGap);

            bool show = ExtenjectIconSettings.Enabled
                && ExtenjectIconSettings.HighlightRows
                && IsRoleKind(kind);
            string info = show ? ZenjectTypeClassifier.GetRowInfo(go) : string.Empty;
            if (string.IsNullOrEmpty(info))
            {
                HideRowElement(textEl);
                HideRowElement(chevEl);
                return;
            }

            Font font;
            UnityEngine.TextCore.Text.FontAsset fontAsset;
            bool hasFont = ExtenjectFontSet.TryGetRoleFont(out font) && font != null;
            bool hasAsset = ExtenjectFontSet.TryGetRoleFontAsset(out fontAsset) && fontAsset != null;

            Color textColor = InfoTextColor;
            if (orphan)
            {
                Color orphanTint = ExtenjectIconConfigStore.OrphanTint;
                textColor = new Color(orphanTint.r, orphanTint.g, orphanTint.b, 0.95f);
            }
            SetupInfoLabel(textEl, info, textColor, hasFont ? font : null, hasAsset ? fontAsset : null);

            Color tint = orphan
                ? ExtenjectIconConfigStore.OrphanTint
                : IsContextKind(kind)
                    ? ExtenjectIconConfigStore.ContextTint
                    : ExtenjectIconConfigStore.InstallerTint;
            Color chevronTint = new Color(tint.r, tint.g, tint.b, InfoChevronAlpha);
            SetupInfoLabel(chevEl, "<", chevronTint, hasFont ? font : null, hasAsset ? fontAsset : null);
            chevEl.style.marginRight = InfoRightReserve; // keep clear of the absolute triangle

            s_TintedRows[textEl] = new RowStyle(kind, orphan);
            s_TintedRows[chevEl] = new RowStyle(kind, orphan);
        }

        private static Label GetInfoLabel(VisualElement container, string ussClass, float marginLeft)
        {
            Label label = container.Q<Label>(className: ussClass);
            if (label == null)
            {
                label = new Label();
                label.AddToClassList(ussClass);
                label.pickingMode = PickingMode.Ignore;
                label.style.fontSize = InfoFontSize;
                container.Add(label); // append: after all other custom elements
            }
            label.style.marginLeft = marginLeft;
            return label;
        }

        private static void SetupInfoLabel(Label label, string text, Color color, Font font, UnityEngine.TextCore.Text.FontAsset fontAsset)
        {
            label.text = text;
            label.style.color = new StyleColor(color);
            if (font != null)
                label.style.unityFont = new StyleFont(font);
            else
                label.style.unityFont = StyleKeyword.Null;
            if (fontAsset != null)
                label.style.unityFontDefinition = new StyleFontDefinition(fontAsset);
            else
                label.style.unityFontDefinition = StyleKeyword.Null;
            label.style.display = DisplayStyle.Flex;
        }

        private static bool IsRoleKind(ExtenjectIconKind kind)
        {
            return IsContextKind(kind) || IsInstallerKind(kind);
        }

        private static bool IsContextKind(ExtenjectIconKind kind)
        {
            switch (kind)
            {
                case ExtenjectIconKind.ProjectContext:
                case ExtenjectIconKind.ProjectContextPrefab:
                case ExtenjectIconKind.SceneContext:
                case ExtenjectIconKind.SceneContextPrefab:
                case ExtenjectIconKind.GameObjectContext:
                case ExtenjectIconKind.GameObjectContextPrefab:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsInstallerKind(ExtenjectIconKind kind)
        {
            return kind == ExtenjectIconKind.MonoInstaller
                || kind == ExtenjectIconKind.PrefabInstaller;
        }
#endif

#if UNITY_6000_5_OR_NEWER
        private static void OnLegacyItemGUI(EntityId entityId, Rect selectionRect)
        {
            GameObject go = EditorUtility.EntityIdToObject(entityId) as GameObject;
            DrawLegacy(go, selectionRect);
        }
#else
        private static void OnLegacyItemGUI(int instanceID, Rect selectionRect)
        {
            GameObject go = EditorUtility.InstanceIDToObject(instanceID) as GameObject;
            DrawLegacy(go, selectionRect);
        }
#endif

        private static void DrawLegacy(GameObject go, Rect selectionRect)
        {
            if (!ExtenjectIconSettings.Enabled || go == null)
                return;

            ExtenjectIconKind kind = ZenjectTypeClassifier.GetHierarchyKind(go);
            if (kind == ExtenjectIconKind.None)
                return;

            Texture2D texture;
            if (!ExtenjectIconSet.TryGet(kind, out texture) || texture == null)
                return;

            float x = selectionRect.x + ExtenjectIconSettings.LegacyLeftOffset;
            var rect = new Rect(
                x,
                selectionRect.y + (selectionRect.height - IconSize) * 0.5f,
                IconSize,
                IconSize);
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
        }
    }
}
