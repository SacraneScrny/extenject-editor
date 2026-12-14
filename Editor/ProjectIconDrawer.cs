using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Sackrany.ExtenjectEditor
{
    /// <summary>
    /// Additive role badges in the Project window (pure decoration, no replacement):
    /// .cs files by their class role, .prefab assets by the components inside.
    /// List view — badge at the end of the row, two tree-indent tabs (28px) off the right edge.
    /// Grid view — badge in the bottom-right corner of the thumbnail.
    /// </summary>
    [InitializeOnLoad]
    internal static class ProjectIconDrawer
    {
        private const float ListBadgeSize = 16f;
        private const float GridBadgeSize = 28f;
        private const float ListRightMargin = 28f; // two tree-indent tabs
        private const float GridCornerMargin = 2f;
        private const float GridLabelHeight = 15f;

        private static readonly Dictionary<string, ExtenjectIconKind> s_Cache =
            new Dictionary<string, ExtenjectIconKind>(StringComparer.Ordinal);

        static ProjectIconDrawer()
        {
            EditorApplication.projectWindowItemOnGUI += OnProjectItemGUI;
            EditorApplication.projectChanged += delegate { s_Cache.Clear(); };
        }

        private static void OnProjectItemGUI(string guid, Rect selectionRect)
        {
            // Throws inside projectWindowItemOnGUI corrupt the Project window's
            // IMGUI state the same way: never propagate.
            try
            {
                DrawProjectBadge(guid, selectionRect);
            }
            catch (Exception)
            {
            }
        }

        private static void DrawProjectBadge(string guid, Rect selectionRect)
        {
            if (!ExtenjectIconSettings.Enabled || string.IsNullOrEmpty(guid))
                return;

            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path))
                return;

            ExtenjectIconKind kind;
            if (!s_Cache.TryGetValue(path, out kind))
            {
                kind = Resolve(path);
                s_Cache[path] = kind;
            }
            if (kind == ExtenjectIconKind.None)
                return;

            Texture2D texture;
            if (!ExtenjectIconSet.TryGet(kind, out texture) || texture == null)
                return;

            if (selectionRect.height > selectionRect.width + 8f)
                DrawGridBadge(selectionRect, texture);
            else
                DrawListBadge(selectionRect, texture);
        }

        private static void DrawListBadge(Rect selectionRect, Texture2D texture)
        {
            var rect = new Rect(
                selectionRect.xMax - ListBadgeSize - ListRightMargin,
                selectionRect.y + (selectionRect.height - ListBadgeSize) * 0.5f,
                ListBadgeSize,
                ListBadgeSize);
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
        }

        private static void DrawGridBadge(Rect selectionRect, Texture2D texture)
        {
            var rect = new Rect(
                selectionRect.xMax - GridBadgeSize - GridCornerMargin,
                selectionRect.yMax - GridLabelHeight - GridBadgeSize - GridCornerMargin,
                GridBadgeSize,
                GridBadgeSize);
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
        }

        private static ExtenjectIconKind Resolve(string path)
        {
            if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                return ResolveScript(path);
            if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                return ResolvePrefab(path);
            return ExtenjectIconKind.None;
        }

        private static ExtenjectIconKind ResolveScript(string path)
        {
            var monoScript = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            ExtenjectIconKind kind = ZenjectTypeClassifier.GetScriptKind(monoScript);
            if (kind == ExtenjectIconKind.View && !ExtenjectIconSettings.ShowView)
                return ExtenjectIconKind.None;
            return kind;
        }

        private static ExtenjectIconKind ResolvePrefab(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                return ExtenjectIconKind.None;

            bool hasInstaller = false;
            bool hasView = false;

            foreach (Component component in prefab.GetComponentsInChildren<Component>(true))
            {
                if (component == null)
                    continue;
                ExtenjectIconKind kind = ZenjectTypeClassifier.GetKind(component.GetType());
                switch (kind)
                {
                    case ExtenjectIconKind.ProjectContext:
                        return ExtenjectIconKind.ProjectContextPrefab;
                    case ExtenjectIconKind.SceneContext:
                        return ExtenjectIconKind.SceneContextPrefab;
                    case ExtenjectIconKind.GameObjectContext:
                        return ExtenjectIconKind.GameObjectContextPrefab;
                    case ExtenjectIconKind.MonoInstaller:
                        hasInstaller = true;
                        break;
                    case ExtenjectIconKind.View:
                        hasView = true;
                        break;
                }
            }

            // A prefab asset IS a prefab by fact — installer inside => prefab installer.
            if (hasInstaller)
                return ExtenjectIconKind.PrefabInstaller;
            if (hasView && ExtenjectIconSettings.ShowView)
                return ExtenjectIconKind.ViewPrefab;
            return ExtenjectIconKind.None;
        }
    }
}
