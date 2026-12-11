using UnityEditor;

namespace Sackrany.ExtenjectEditor
{
    [InitializeOnLoad]
    internal static class ExtenjectIconSettings
    {
        private const string PrefsEnabled = "ExtenjectIcons.Enabled";
        private const string PrefsShowView = "ExtenjectIcons.ShowView";
        private const string PrefsHighlightRows = "ExtenjectIcons.HighlightRows";
        private const string PrefsLegacyOffset = "ExtenjectIcons.LegacyLeftOffset";

        private const string MenuRoot = "Tools/Extenject Icons/";

        static ExtenjectIconSettings()
        {
            SyncMenuChecks();
        }

        public static bool Enabled
        {
            get { return EditorPrefs.GetBool(PrefsEnabled, true); }
            set { EditorPrefs.SetBool(PrefsEnabled, value); SyncMenuChecks(); }
        }

        public static bool ShowView
        {
            get { return EditorPrefs.GetBool(PrefsShowView, true); }
            set { EditorPrefs.SetBool(PrefsShowView, value); SyncMenuChecks(); }
        }

        public static bool HighlightRows
        {
            get { return EditorPrefs.GetBool(PrefsHighlightRows, true); }
            set { EditorPrefs.SetBool(PrefsHighlightRows, value); SyncMenuChecks(); }
        }

        /// <summary>
        /// Extra X shift for the legacy IMGUI hierarchy drawer (zone dodging with other drawers).
        /// The new UITK hierarchy (6000.6+) does not need it: the icon replaces the item Icon slot.
        /// </summary>
        public static float LegacyLeftOffset
        {
            get { return EditorPrefs.GetFloat(PrefsLegacyOffset, 0f); }
            set { EditorPrefs.SetFloat(PrefsLegacyOffset, value); }
        }

        [MenuItem(MenuRoot + "Enabled")]
        private static void ToggleEnabled()
        {
            Enabled = !Enabled;
            ZenjectTypeClassifier.ClearObjectCache();
#if UNITY_6000_6_OR_NEWER
            HierarchyIconDrawer.RefreshAllItems();
#endif
        }

        [MenuItem(MenuRoot + "Show *View Icons")]
        private static void ToggleShowView()
        {
            ShowView = !ShowView;
            ZenjectTypeClassifier.ClearObjectCache();
        }

        [MenuItem(MenuRoot + "Highlight Rows")]
        private static void ToggleHighlightRows()
        {
            HighlightRows = !HighlightRows;
            ZenjectTypeClassifier.ClearObjectCache();
#if UNITY_6000_6_OR_NEWER
            HierarchyIconDrawer.RefreshAllItems();
#else
            EditorApplication.RepaintHierarchyWindow();
#endif
        }

        private static void SyncMenuChecks()
        {
            Menu.SetChecked(MenuRoot + "Enabled", Enabled);
            Menu.SetChecked(MenuRoot + "Show *View Icons", ShowView);
            Menu.SetChecked(MenuRoot + "Highlight Rows", HighlightRows);
        }
    }
}
