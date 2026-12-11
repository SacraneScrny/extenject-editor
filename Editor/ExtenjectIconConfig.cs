using System;
using UnityEditor;
using UnityEngine;

namespace Sackrany.ExtenjectEditor
{
    /// <summary>
    /// Row highlight colors. The default asset ships in the package
    /// (icons/DefaultExtenjectIconsConfig); a project-level asset created via
    /// Tools/Extenject Icons/Open Config overrides it.
    /// </summary>
    public class ExtenjectIconsConfig : ScriptableObject
    {
        [Tooltip("Row fade + line tint for contexts (Project/Scene/GameObject).")]
        public Color contextTint = new Color(9f / 255f, 87f / 255f, 214f / 255f, 109f / 255f);

        [Tooltip("Row fade + line tint for installers (Mono/Prefab).")]
        public Color installerTint = new Color(0f / 255f, 51f / 255f, 111f / 255f, 71f / 255f);

        [Tooltip("Row fade + line tint for orphan installers (no context in the scene).")]
        public Color orphanTint = new Color(255f / 255f, 76f / 255f, 76f / 255f, 125f / 255f);
    }

    internal static class ExtenjectIconConfigStore
    {
        private static readonly Color FallbackContextTint = new Color(9f / 255f, 87f / 255f, 214f / 255f, 109f / 255f);
        private static readonly Color FallbackInstallerTint = new Color(0f / 255f, 51f / 255f, 111f / 255f, 71f / 255f);
        private static readonly Color FallbackOrphanTint = new Color(255f / 255f, 76f / 255f, 76f / 255f, 125f / 255f);

        private static ExtenjectIconsConfig s_Cached;

        static ExtenjectIconConfigStore()
        {
            EditorApplication.projectChanged += delegate { s_Cached = null; };
        }

        public static Color ContextTint
        {
            get
            {
                ExtenjectIconsConfig config = Get();
                return config != null ? config.contextTint : FallbackContextTint;
            }
        }

        public static Color InstallerTint
        {
            get
            {
                ExtenjectIconsConfig config = Get();
                return config != null ? config.installerTint : FallbackInstallerTint;
            }
        }

        public static Color OrphanTint
        {
            get
            {
                ExtenjectIconsConfig config = Get();
                if (config == null)
                    return FallbackOrphanTint;
                Color tint = config.orphanTint;
                return tint.a <= 0f ? FallbackOrphanTint : tint; // configs predating the field
            }
        }

        public static ExtenjectIconsConfig Get()
        {
            if (s_Cached != null)
                return s_Cached;

            ExtenjectIconsConfig package = null;
            string[] guids;
            try
            {
                guids = AssetDatabase.FindAssets("t:ExtenjectIconsConfig");
            }
            catch (Exception)
            {
                guids = new string[0];
            }

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".asset", StringComparison.Ordinal))
                    continue;
                var config = AssetDatabase.LoadAssetAtPath<ExtenjectIconsConfig>(path);
                if (config == null)
                    continue;
                if (path.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    s_Cached = config;
                    return s_Cached;
                }
                if (package == null)
                    package = config;
            }

            s_Cached = package;
            return s_Cached;
        }

        [MenuItem("Tools/Extenject Icons/Open Config")]
        public static void OpenConfig()
        {
            ExtenjectIconsConfig project = FindProjectConfig();
            if (project == null)
            {
                ExtenjectIconsConfig defaults = Get();
                if (defaults == null)
                {
                    Debug.LogError("[ExtenjectIcons] package default config not found.");
                    return;
                }
                project = UnityEngine.Object.Instantiate(defaults);
                project.name = "ExtenjectIconsConfig";
                AssetDatabase.CreateAsset(project, "Assets/ExtenjectIconsConfig.asset");
                AssetDatabase.Refresh();
                s_Cached = null;
                project = FindProjectConfig();
                Debug.Log("[ExtenjectIcons] project config created: Assets/ExtenjectIconsConfig.asset");
            }
            Selection.activeObject = project;
            EditorGUIUtility.PingObject(project);
        }

        private static ExtenjectIconsConfig FindProjectConfig()
        {
            string[] guids;
            try
            {
                guids = AssetDatabase.FindAssets("t:ExtenjectIconsConfig");
            }
            catch (Exception)
            {
                return null;
            }
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                    continue;
                if (!path.EndsWith(".asset", StringComparison.Ordinal))
                    continue;
                var config = AssetDatabase.LoadAssetAtPath<ExtenjectIconsConfig>(path);
                if (config != null)
                    return config;
            }
            return null;
        }
    }
}
