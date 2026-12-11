using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace Sackrany.ExtenjectEditor
{
    /// <summary>
    /// Role font for Hierarchy rows (icons/JetBrainsMono-Regular.ttf).
    /// UITK resolves -unity-font-definition first, so a FontAsset is built from the
    /// Font once (dynamic atlas) and assigned as font definition; the raw Font is
    /// also assigned for the standard text generator. Per item only — Unity's
    /// global fonts and skins are never touched.
    /// </summary>
    internal static class ExtenjectFontSet
    {
        private static Font s_RoleFont;
        private static FontAsset s_RoleFontAsset;

        static ExtenjectFontSet()
        {
            EditorApplication.projectChanged += delegate
            {
                s_RoleFont = null;
                s_RoleFontAsset = null;
            };
        }

        public static bool TryGetRoleFont(out Font font)
        {
            if (s_RoleFont != null)
            {
                font = s_RoleFont;
                return true;
            }
            foreach (string guid in AssetDatabase.FindAssets("JetBrainsMono-Regular t:Font"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("/icons/JetBrainsMono-Regular.ttf", System.StringComparison.Ordinal))
                {
                    s_RoleFont = AssetDatabase.LoadAssetAtPath<Font>(path);
                    break;
                }
            }
            font = s_RoleFont;
            return font != null;
        }

        public static bool TryGetRoleFontAsset(out FontAsset fontAsset)
        {
            if (s_RoleFontAsset != null)
            {
                fontAsset = s_RoleFontAsset;
                return true;
            }
            Font font;
            if (!TryGetRoleFont(out font) || font == null)
            {
                fontAsset = null;
                return false;
            }
            try
            {
                s_RoleFontAsset = FontAsset.CreateFontAsset(font);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ExtenjectIcons] cannot build FontAsset from role font: " + e.Message);
                s_RoleFontAsset = null;
            }
            if (s_RoleFontAsset != null)
                s_RoleFontAsset.hideFlags = HideFlags.HideAndDontSave;
            fontAsset = s_RoleFontAsset;
            return fontAsset != null;
        }
    }
}
