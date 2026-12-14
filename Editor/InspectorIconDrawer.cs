using System;
using UnityEditor;
using UnityEngine;

namespace Sackrany.ExtenjectEditor
{
    /// <summary>
    /// Appends the role icon to Inspector headers of components, MonoScript assets
    /// and ScriptableObject installers (pure decoration via finishedDefaultHeaderGUI,
    /// no asset mutation).
    /// </summary>
    [InitializeOnLoad]
    internal static class InspectorIconDrawer
    {
        private const float IconSize = 26f;

        static InspectorIconDrawer()
        {
            Editor.finishedDefaultHeaderGUI += OnHeaderGUI;
        }

        private static void OnHeaderGUI(Editor editor)
        {
            // Any throw here unbalances the Inspector's GUILayout stack and spams
            // "Invalid GUILayout state" for every later drawer: never propagate.
            try
            {
                DrawHeaderBadge(editor);
            }
            catch (System.Exception)
            {
            }
        }

        private static void DrawHeaderBadge(Editor editor)
        {
            if (!ExtenjectIconSettings.Enabled || editor == null || editor.target == null)
                return;

            ExtenjectIconKind kind = ExtenjectIconKind.None;
            UnityEngine.Object target = editor.target;

            var component = target as Component;
            if (component != null && component.gameObject != null)
                kind = ZenjectTypeClassifier.GetHierarchyKind(component.gameObject);
            else if (target is MonoScript monoScript)
                kind = ZenjectTypeClassifier.GetScriptKind(monoScript);
            else if (target is ScriptableObject scriptableObject)
                kind = ZenjectTypeClassifier.GetKind(scriptableObject.GetType());

            if (kind == ExtenjectIconKind.None)
                return;
            if (kind == ExtenjectIconKind.View && !ExtenjectIconSettings.ShowView)
                return;

            Texture2D texture;
            if (!ExtenjectIconSet.TryGet(kind, out texture) || texture == null)
                return;

            GUILayout.Label(
                new GUIContent(texture, kind.ToString()),
                GUILayout.Width(IconSize),
                GUILayout.Height(IconSize));
        }
    }
}
