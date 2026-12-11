using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Sackrany.ExtenjectEditor
{
    /// <summary>
    /// Pre-sliced role icons (icons/icon-*.png, bilinear + mipmaps).
    /// Same textures are assigned natively to scripts via ScriptIconAssigner.
    /// </summary>
    internal static class ExtenjectIconSet
    {
        private static readonly Dictionary<ExtenjectIconKind, string> s_Files =
            new Dictionary<ExtenjectIconKind, string>
            {
                { ExtenjectIconKind.ProjectContext, "icon-project-context.png" },
                { ExtenjectIconKind.ProjectContextPrefab, "icon-project-context-prefab.png" },
                { ExtenjectIconKind.SceneContext, "icon-scene-context.png" },
                { ExtenjectIconKind.SceneContextPrefab, "icon-scene-context-prefab.png" },
                { ExtenjectIconKind.GameObjectContext, "icon-game-object-context.png" },
                { ExtenjectIconKind.GameObjectContextPrefab, "icon-game-object-context-prefab.png" },
                { ExtenjectIconKind.MonoInstaller, "icon-mono-installer.png" },
                { ExtenjectIconKind.PrefabInstaller, "icon-prefab-installer.png" },
                { ExtenjectIconKind.View, "icon-view.png" },
                { ExtenjectIconKind.ViewPrefab, "icon-view-prefab.png" },
            };

        private static readonly Dictionary<ExtenjectIconKind, Texture2D> s_Cache =
            new Dictionary<ExtenjectIconKind, Texture2D>();

        private static Texture2D s_Fade;
        private static string s_Folder;
        private static bool s_FolderSearched;

        static ExtenjectIconSet()
        {
            EditorApplication.projectChanged += delegate
            {
                s_Folder = null;
                s_FolderSearched = false;
                s_Fade = null;
                s_Cache.Clear();
            };
        }

        /// <summary>Row background texture (icons/fade_right.png), shared by all roles.</summary>
        public static bool TryGetRowFade(out Texture2D texture)
        {
            if (s_Fade != null)
            {
                texture = s_Fade;
                return true;
            }
            foreach (string guid in AssetDatabase.FindAssets("fade_right t:Texture2D"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("/icons/fade_right.png", System.StringComparison.Ordinal))
                {
                    s_Fade = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    break;
                }
            }
            texture = s_Fade;
            return texture != null;
        }

        public static bool TryGet(ExtenjectIconKind kind, out Texture2D texture)
        {
            texture = null;
            if (kind == ExtenjectIconKind.None)
                return false;
            if (s_Cache.TryGetValue(kind, out texture) && texture != null)
                return true;

            string path;
            if (!s_Files.TryGetValue(kind, out path))
                return false;

            string folder = FindIconsFolder();
            if (string.IsNullOrEmpty(folder))
                return false;

            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + path);
            if (texture == null)
                return false;
            s_Cache[kind] = texture;
            return true;
        }

        public static void ClearCache()
        {
            s_Cache.Clear();
        }

        private static string FindIconsFolder()
        {
            if (s_FolderSearched)
                return s_Folder;
            s_FolderSearched = true;
            foreach (string guid in AssetDatabase.FindAssets("icon-project-context t:Texture2D"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("/icons/icon-project-context.png", System.StringComparison.Ordinal))
                {
                    s_Folder = path.Substring(0, path.Length - "icon-project-context.png".Length);
                    break;
                }
            }
            return s_Folder;
        }
    }
}
