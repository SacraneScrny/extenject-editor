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

        // BindViewItem runs while Unity builds the row tree: Insert/Add there throws
        // (added/removed/change render data). Structural work is deferred via
        // row.schedule.Execute; the bind itself touches only sanctioned slots
        // (Icon/Name) and styles of already-existing elements.
        private static readonly System.Collections.Generic.HashSet<HierarchyViewItem> s_PendingOverlay =
            new System.Collections.Generic.HashSet<HierarchyViewItem>();
        private static bool s_DeferredRefreshScheduled;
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
            // Structural-mutation-free by construction: RefreshItem never calls
            // Insert/Add, creation is scheduled to run after the bind finishes.
            try
            {
                RefreshItem(item);
            }
            catch (System.Exception)
            {
            }
        }

        /// <summary>
        /// Bind-safe per-row sync (also reused by the coalesced refresh): resolves the
        /// role, writes the sanctioned slots (Icon/Name) plus styles of already-existing
        /// elements, and schedules deferred creation for anything still missing.
        /// Never mutates the tree structure itself.
        /// </summary>
        internal static void RefreshItem(HierarchyViewItem item)
        {
            if (item == null)
                return;
            var goHandler = item.Handler as HierarchyGameObjectHandler;
            if (goHandler == null)
                return;
            GameObject go = SafeGetGameObject(item, goHandler);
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

            ApplyIconSlot(item, go, kind);
            ApplyRowFont(item, kind);
            ApplyNameText(item, go, orphan);

            bool overlaysMissing = UpdateExistingOverlays(item, kind, orphan);
            bool infoMissing = UpdateExistingInfo(item, go, kind, orphan);

            if (overlaysMissing || infoMissing)
                ScheduleDeferredOverlays(item);
        }

        /// <summary>
        /// Coalesced re-sync of tracked (visible, role) rows: used after registration
        /// changes and toggles, where no rebind happens on its own. Style writes happen
        /// in a single delayed pass with one repaint at the end — never a repaint per
        /// row, and never synchronously from inside a bind (that self-sustains rebinds).
        /// </summary>
        internal static void RefreshAllItems()
        {
            RequestDeferredRefresh();
        }

        internal static void RequestDeferredRefresh()
        {
            if (s_DeferredRefreshScheduled)
                return;
            s_DeferredRefreshScheduled = true;
            EditorApplication.delayCall += DeferredRefreshPass;
        }

        private static void DeferredRefreshPass()
        {
            s_DeferredRefreshScheduled = false;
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
            // One repaint picks up rows that were never tracked (e.g. freshly enabled
            // roles get their rebind here); per-row repaints would re-enter binds.
            try
            {
                EditorApplication.RepaintHierarchyWindow();
            }
            catch (System.Exception)
            {
            }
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

        private static GameObject SafeGetGameObject(HierarchyViewItem item, HierarchyGameObjectHandler handler)
        {
            try
            {
                return handler.GetGameObject(item.Node);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static VisualElement SafeGetRow(HierarchyViewItem item)
        {
            try
            {
                return item.RowContainer;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Sanctioned slot: replaces the default icon, bind-safe (no structure).</summary>
        private static void ApplyIconSlot(HierarchyViewItem item, GameObject go, ExtenjectIconKind kind)
        {
            if (kind == ExtenjectIconKind.None)
            {
                try
                {
                    item.Icon.style.display = DisplayStyle.Flex;
                }
                catch (System.Exception)
                {
                }
                return;
            }

            Texture2D texture;
            if (!ExtenjectIconSet.TryGet(kind, out texture) || texture == null)
                return;

            try
            {
                item.Icon.style.backgroundImage = new StyleBackground(texture);
            }
            catch (System.Exception)
            {
            }
        }

        /// <summary>Sanctioned slot: name strike for alarms, bind-safe (text only).</summary>
        private static void ApplyNameText(HierarchyViewItem item, GameObject go, bool orphan)
        {
            try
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
            }
            catch (System.Exception)
            {
            }
        }

        private static bool HighlightWanted(ExtenjectIconKind kind)
        {
            if (!ExtenjectIconSettings.Enabled || !ExtenjectIconSettings.HighlightRows)
                return false;
            if (!IsRoleKind(kind))
                return false;
            Texture2D fade;
            Texture2D icon;
            if (!ExtenjectIconSet.TryGetRowFade(out fade) || fade == null)
                return false;
            if (!ExtenjectIconSet.TryGet(kind, out icon) || icon == null)
                return false;
            return true;
        }

        /// <summary>
        /// Bind-safe pass: touches only overlay elements that already exist
        /// (style/display only, no Insert/Add). Returns true when highlighted
        /// elements are still missing and the deferred ensure must run.
        /// </summary>
        private static bool UpdateExistingOverlays(HierarchyViewItem item, ExtenjectIconKind kind, bool orphan)
        {
            VisualElement row = SafeGetRow(item);
            if (row == null)
                return false;

            VisualElement fadeEl = TryGetRowElement(row, FadeUssClass);
            VisualElement lineEl = TryGetRowElement(row, LineUssClass);
            VisualElement badgeEl = TryGetRowElement(row, BadgeUssClass);
            VisualElement triangleEl = TryGetRowElement(row, TriangleUssClass);

            if (!HighlightWanted(kind))
            {
                HideRowElement(fadeEl);
                HideRowElement(lineEl);
                HideRowElement(badgeEl);
                HideRowElement(triangleEl);
                try
                {
                    item.Icon.style.display = DisplayStyle.Flex;
                }
                catch (System.Exception)
                {
                }
                s_TintedItems.Remove(item);
                return false;
            }

            if (fadeEl == null || lineEl == null || badgeEl == null || triangleEl == null)
                return true; // deferred pass will create the missing ones

            Texture2D fade;
            Texture2D icon;
            ExtenjectIconSet.TryGetRowFade(out fade);
            ExtenjectIconSet.TryGet(kind, out icon);
            StyleOverlaySet(fadeEl, lineEl, badgeEl, triangleEl, fade, icon, kind, orphan);
            try
            {
                item.Icon.style.display = DisplayStyle.None;
            }
            catch (System.Exception)
            {
            }
            s_TintedItems.Add(item);
            return false;
        }

        private static void StyleOverlaySet(
            VisualElement fadeEl, VisualElement lineEl, VisualElement badgeEl, VisualElement triangleEl,
            Texture2D fade, Texture2D icon, ExtenjectIconKind kind, bool orphan)
        {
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
            fadeEl.style.display = DisplayStyle.Flex;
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
        }

        /// <summary>
        /// Schedules structural work after the bind finishes. Deduplicated per item;
        /// the callback re-resolves the row (recycling-safe) and re-checks panels.
        /// </summary>
        private static void ScheduleDeferredOverlays(HierarchyViewItem item)
        {
            if (item == null || s_PendingOverlay.Contains(item))
                return;
            VisualElement row = SafeGetRow(item);
            if (row == null)
                return;
            try
            {
                s_PendingOverlay.Add(item);
                row.schedule.Execute(() =>
                {
                    s_PendingOverlay.Remove(item);
                    try
                    {
                        DeferredEnsureOverlays(item);
                    }
                    catch (System.Exception)
                    {
                    }
                });
            }
            catch (System.Exception)
            {
                s_PendingOverlay.Remove(item);
            }
        }

        /// <summary>
        /// Runs outside the bind: may create missing elements, then fully styles them.
        /// Re-resolves everything (the row may have been recycled since the bind).
        /// </summary>
        private static void DeferredEnsureOverlays(HierarchyViewItem item)
        {
            if (item == null || item.panel == null)
                return;
            var goHandler = item.Handler as HierarchyGameObjectHandler;
            if (goHandler == null)
                return;
            GameObject go = SafeGetGameObject(item, goHandler);
            if (go == null)
                return;
            VisualElement row = SafeGetRow(item);
            if (row == null || row.panel == null)
                return;
            if (!ExtenjectIconSettings.Enabled)
            {
                ResetItemVisuals(item);
                return;
            }

            ExtenjectIconKind kind = ZenjectTypeClassifier.GetHierarchyKind(go);
            bool orphan = ZenjectTypeClassifier.IsOrphanInstaller(go)
                || ZenjectTypeClassifier.HasMissingInstallers(go)
                || ZenjectTypeClassifier.IsDuplicateInstaller(go)
                || ZenjectTypeClassifier.HasMissingComponents(go);

            ApplyIconSlot(item, go, kind);
            ApplyRowFont(item, kind);
            ApplyNameText(item, go, orphan);

            if (!HighlightWanted(kind))
            {
                HideRowElement(TryGetRowElement(row, FadeUssClass));
                HideRowElement(TryGetRowElement(row, LineUssClass));
                HideRowElement(TryGetRowElement(row, BadgeUssClass));
                HideRowElement(TryGetRowElement(row, TriangleUssClass));
                try
                {
                    item.Icon.style.display = DisplayStyle.Flex;
                }
                catch (System.Exception)
                {
                }
                s_TintedItems.Remove(item);
            }
            else
            {
                Texture2D fade;
                Texture2D icon;
                ExtenjectIconSet.TryGetRowFade(out fade);
                ExtenjectIconSet.TryGet(kind, out icon);
                VisualElement fadeEl = EnsureRowElement(row, FadeUssClass, true);
                VisualElement lineEl = EnsureRowElement(row, LineUssClass, false);
                VisualElement badgeEl = EnsureRowElement(row, BadgeUssClass, false);
                VisualElement triangleEl = EnsureRowElement(row, TriangleUssClass, false);
                StyleOverlaySet(fadeEl, lineEl, badgeEl, triangleEl, fade, icon, kind, orphan);
                try
                {
                    item.Icon.style.display = DisplayStyle.None;
                }
                catch (System.Exception)
                {
                }
                s_TintedItems.Add(item);

                ScheduleBadgeClamp(row, badgeEl);
            }

            EnsureInfoLabels(item, go, kind, orphan);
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
                    RequestDeferredRefresh();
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

        /// <summary>Bind-safe lookup: never creates, so it never mutates the tree.</summary>
        private static VisualElement TryGetRowElement(VisualElement row, string ussClass)
        {
            try
            {
                return row.Q<VisualElement>(className: ussClass);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Deferred-only creation (never call from a bind): the one place where
        /// Insert/Add is allowed, because the row tree is no longer being built.
        /// </summary>
        private static VisualElement EnsureRowElement(VisualElement row, string ussClass, bool atBack)
        {
            VisualElement el = TryGetRowElement(row, ussClass);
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
                RequestDeferredRefresh();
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
        /// Bind-safe pass: styles info labels only when they already exist
        /// (no container.Add here). Returns true when the row has a role but its
        /// labels are still missing, so the deferred ensure must run.
        /// </summary>
        private static bool UpdateExistingInfo(HierarchyViewItem item, GameObject go, ExtenjectIconKind kind, bool orphan)
        {
            if (!IsRoleKind(kind))
                return false;
            VisualElement container = SafeGetInfoContainer(item);
            if (container == null)
                return false;

            Label textEl = TryGetInfoLabel(container, InfoTextUssClass);
            Label chevEl = TryGetInfoLabel(container, InfoChevronUssClass);
            if (textEl == null || chevEl == null)
                return true; // deferred pass will create the missing ones

            StyleInfoLabels(item, go, kind, orphan, container, textEl, chevEl);
            return false;
        }

        /// <summary>
        /// Deferred-only pass (never call from a bind): creates missing labels,
        /// then fully styles them. Info group at the row's right edge
        /// (RightCustomContainer, after all other custom elements): dim info text +
        /// tinted chevron. Orphans get a red label.
        /// </summary>
        private static void EnsureInfoLabels(HierarchyViewItem item, GameObject go, ExtenjectIconKind kind, bool orphan)
        {
            VisualElement container = SafeGetInfoContainer(item);
            if (container == null || container.panel == null)
                return;

            bool show = ExtenjectIconSettings.Enabled
                && ExtenjectIconSettings.HighlightRows
                && IsRoleKind(kind);
            string info = show ? ZenjectTypeClassifier.GetRowInfo(go) : string.Empty;
            if (string.IsNullOrEmpty(info))
            {
                HideRowElement(TryGetInfoLabel(container, InfoTextUssClass));
                HideRowElement(TryGetInfoLabel(container, InfoChevronUssClass));
                return;
            }

            Label textEl = EnsureInfoLabel(container, InfoTextUssClass, InfoGapAfterOthers);
            Label chevEl = EnsureInfoLabel(container, InfoChevronUssClass, InfoChevronGap);
            StyleInfoLabels(item, go, kind, orphan, container, textEl, chevEl);
        }

        private static VisualElement SafeGetInfoContainer(HierarchyViewItem item)
        {
            try
            {
                return item.RightCustomContainer;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static void StyleInfoLabels(
            HierarchyViewItem item, GameObject go, ExtenjectIconKind kind, bool orphan,
            VisualElement container, Label textEl, Label chevEl)
        {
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

        /// <summary>Bind-safe lookup: never creates, so it never mutates the tree.</summary>
        private static Label TryGetInfoLabel(VisualElement container, string ussClass)
        {
            try
            {
                return container.Q<Label>(className: ussClass);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Deferred-only creation (never call from a bind): the one place where
        /// container.Add is allowed, because the row tree is no longer being built.
        /// </summary>
        private static Label EnsureInfoLabel(VisualElement container, string ussClass, float marginLeft)
        {
            Label label = TryGetInfoLabel(container, ussClass);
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
