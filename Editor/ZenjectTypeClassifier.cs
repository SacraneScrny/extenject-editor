using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
#if UNITY_6000_5_OR_NEWER
using Unity.Hierarchy;
#endif

namespace Sackrany.ExtenjectEditor
{
    /// <summary>
    /// Recognizes Extenject/Zenject roles by type-name walking (no assembly reference to Zenject needed,
    /// so the package stays silent when Zenject is absent).
    /// Priority: ProjectContext > SceneContext > GameObjectContext > Installer > *View.
    /// "Prefab installer" is decided by FACT (object is part of a prefab), never by class name.
    /// </summary>
    internal static class ZenjectTypeClassifier
    {
        private static readonly HashSet<string> s_ContextNames = new HashSet<string>
        {
            "ProjectContext",
            "SceneContext",
            "GameObjectContext",
        };

        private static readonly HashSet<string> s_InstallerNames = new HashSet<string>
        {
            "MonoInstaller",
            "MonoInstallerBase",
            "ScriptableObjectInstaller",
            "ScriptableObjectInstallerBase",
        };

        private static readonly Dictionary<Type, ExtenjectIconKind> s_TypeCache =
            new Dictionary<Type, ExtenjectIconKind>();

#if UNITY_6000_5_OR_NEWER
        private static readonly Dictionary<EntityId, ExtenjectIconKind> s_ObjectCache =
            new Dictionary<EntityId, ExtenjectIconKind>();
        private static readonly Dictionary<EntityId, string> s_InfoCache =
            new Dictionary<EntityId, string>();
#else
        private static readonly Dictionary<int, ExtenjectIconKind> s_ObjectCache =
            new Dictionary<int, ExtenjectIconKind>();
        private static readonly Dictionary<int, string> s_InfoCache =
            new Dictionary<int, string>();
#endif

        public static void ClearObjectCache()
        {
            s_ObjectCache.Clear();
            s_InfoCache.Clear();
            ClearRegistrations();
        }

        /// <summary>Base role of a type, installers reported as MonoInstaller (prefab check happens per-object).</summary>
        public static ExtenjectIconKind GetKind(Type type)
        {
            if (type == null)
                return ExtenjectIconKind.None;
            if (s_TypeCache.TryGetValue(type, out ExtenjectIconKind cached))
                return cached;

            ExtenjectIconKind kind = ClassifyUncached(type);
            s_TypeCache[type] = kind;
            return kind;
        }

        /// <summary>Role of the class inside a MonoScript asset (null-safe).</summary>
        public static ExtenjectIconKind GetScriptKind(MonoScript monoScript)
        {
            if (monoScript == null)
                return ExtenjectIconKind.None;

            Type type;
            try
            {
                type = monoScript.GetClass();
            }
            catch (Exception)
            {
                return ExtenjectIconKind.None;
            }
            if (type == null)
                return ExtenjectIconKind.None;

            return GetKind(type);
        }

        /// <summary>Best icon for a scene/prefab object.</summary>
        public static ExtenjectIconKind GetHierarchyKind(GameObject go)
        {
            if (go == null)
                return ExtenjectIconKind.None;

#if UNITY_6000_5_OR_NEWER
            EntityId id = go.GetEntityId();
#else
            int id = go.GetInstanceID();
#endif
            if (s_ObjectCache.TryGetValue(id, out ExtenjectIconKind cached))
                return cached;

            ExtenjectIconKind kind = ResolveUncached(go);
            s_ObjectCache[id] = kind;
            return kind;
        }

        private static ExtenjectIconKind ResolveUncached(GameObject go)
        {
            bool hasInstaller = false;
            bool hasView = false;

            foreach (Component component in go.GetComponents<Component>())
            {
                if (component == null)
                    continue; // missing script
                ExtenjectIconKind kind = GetKind(component.GetType());
                switch (kind)
                {
                    case ExtenjectIconKind.ProjectContext:
                    case ExtenjectIconKind.SceneContext:
                    case ExtenjectIconKind.GameObjectContext:
                        // contexts outrank everything; prefab fact swaps the icon variant
                        return IsOnPrefab(go) ? PrefabVariantOf(kind) : kind;
                    case ExtenjectIconKind.MonoInstaller:
                        hasInstaller = true;
                        break;
                    case ExtenjectIconKind.View:
                        hasView = true;
                        break;
                }
            }

            if (hasInstaller)
                return IsOnPrefab(go) ? ExtenjectIconKind.PrefabInstaller : ExtenjectIconKind.MonoInstaller;
            if (hasView && ExtenjectIconSettings.ShowView)
                return IsOnPrefab(go) ? ExtenjectIconKind.ViewPrefab : ExtenjectIconKind.View;
            return ExtenjectIconKind.None;
        }

        /// <summary>Prefab-bracket twin of a base context kind; others pass through.</summary>
        private static ExtenjectIconKind PrefabVariantOf(ExtenjectIconKind kind)
        {
            switch (kind)
            {
                case ExtenjectIconKind.ProjectContext: return ExtenjectIconKind.ProjectContextPrefab;
                case ExtenjectIconKind.SceneContext: return ExtenjectIconKind.SceneContextPrefab;
                case ExtenjectIconKind.GameObjectContext: return ExtenjectIconKind.GameObjectContextPrefab;
                default: return kind;
            }
        }

        private static ExtenjectIconKind ClassifyUncached(Type type)
        {
            bool isComponent = typeof(Component).IsAssignableFrom(type);

            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                string name = t.IsGenericType ? t.GetGenericTypeDefinition().Name : t.Name;
                int tick = name.IndexOf('`');
                if (tick >= 0)
                    name = name.Substring(0, tick);

                if (s_ContextNames.Contains(name))
                    return BestContextKind(name);
                if (s_InstallerNames.Contains(name))
                    return ExtenjectIconKind.MonoInstaller;
            }

            if (isComponent && type.Name.EndsWith("View", StringComparison.Ordinal))
                return ExtenjectIconKind.View;

            return ExtenjectIconKind.None;
        }

        private static ExtenjectIconKind BestContextKind(string name)
        {
            switch (name)
            {
                case "ProjectContext": return ExtenjectIconKind.ProjectContext;
                case "SceneContext": return ExtenjectIconKind.SceneContext;
                default: return ExtenjectIconKind.GameObjectContext;
            }
        }

        /// <summary>
        /// Suffix info for the name block. Contexts: installer count in the subtree.
        /// Installers: context name + 1-based position among that context's installers.
        /// Empty string when there is nothing to show.
        /// </summary>
        public static string GetRowInfo(GameObject go)
        {
            if (go == null)
                return string.Empty;

#if UNITY_6000_5_OR_NEWER
            EntityId id = go.GetEntityId();
#else
            int id = go.GetInstanceID();
#endif
            if (s_InfoCache.TryGetValue(id, out string cached))
                return cached;

            string info = ResolveInfoUncached(go);
            s_InfoCache[id] = info;
            return info;
        }

        private static string ResolveInfoUncached(GameObject go)        {
            ExtenjectIconKind kind = GetHierarchyKind(go);
            EnsureRegistrations();

            if (IsContextKind(kind))
            {
                ContextRegistration reg = FindRegistrationForContext(go);
                if (reg != null && reg.missingCount > 0)
                    return "MISSING x" + reg.missingCount;
                if (HasMissingComponents(go))
                    return "BROKEN";
                if (reg == null)
                    return "0";
                return (reg.soCount + reg.monoRefs.Count + reg.prefabCount + reg.siblingAutos.Count).ToString();
            }

            if (kind == ExtenjectIconKind.MonoInstaller || kind == ExtenjectIconKind.PrefabInstaller)
            {
                // Off-scene prefab content: no scene to judge by, info group stays hidden.
                if (IsOffScene(go))
                    return string.Empty;
                if (TryFindInstallerPlace(go, out string contextName, out int place))
                {
                    if (DuplicateCount(go) > 1)
                        return "DUP x" + DuplicateCount(go);
                    if (HasMissingComponents(go))
                        return "BROKEN";
                    return contextName + " #" + place;
                }
                return "ORPHAN";
            }

            return string.Empty;
        }

        /// <summary>
        /// Missing alarm (context side of the orphan story): true when the context's
        /// serialized installer lists contain null (missing) entries. Shares the
        /// orphan color/splash in the drawer.
        /// </summary>
        public static bool HasMissingInstallers(GameObject go)
        {
            if (go == null)
                return false;
            if (!IsContextKind(GetHierarchyKind(go)))
                return false;
            EnsureRegistrations();
            ContextRegistration reg = FindRegistrationForContext(go);
            return reg != null && reg.missingCount > 0;
        }

        /// <summary>
        /// True when the same installer component is referenced more than once
        /// across context lists (twice in one list or in several contexts) —
        /// Zenject would install it multiple times.
        /// </summary>
        public static bool IsDuplicateInstaller(GameObject go)
        {
            return DuplicateCount(go) > 1;
        }

        /// <summary>Reference count of an installer across all context lists (0 when N/A).</summary>
        public static int DuplicateCount(GameObject go)
        {
            if (go == null)
                return 0;
            ExtenjectIconKind kind = GetHierarchyKind(go);
            if (kind != ExtenjectIconKind.MonoInstaller && kind != ExtenjectIconKind.PrefabInstaller)
                return 0;
            EnsureRegistrations();
            if (s_RefOccurrences == null)
                return 0;
            int count;
            if (!s_RefOccurrences.TryGetValue(KeyOf(go), out count))
                return 0;
            return count;
        }

        /// <summary>
        /// True when a role object carries null (missing-script) component slots.
        /// </summary>
        public static bool HasMissingComponents(GameObject go)
        {
            if (go == null)
                return false;
            if (GetHierarchyKind(go) == ExtenjectIconKind.None)
                return false;
            foreach (Component component in go.GetComponents<Component>())
            {
                if (component == null)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// True when the object lives off-scene: a prefab asset on disk or contents
        /// of an open prefab stage. Such objects get no scene-judged alarms.
        /// </summary>
        public static bool IsOffScene(GameObject go)
        {
            if (go == null)
                return false;
            try
            {
                if (PrefabUtility.IsPartOfPrefabAsset(go))
                    return true;
                return PrefabStageUtility.GetPrefabStage(go) != null;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Orphan = installer not registered in any context (lists or same-GO auto).
        /// Non-installers are never orphans. Off-scene prefab content is never
        /// orphan either (no scene to judge by — the bracket icon says it all).
        /// </summary>
        public static bool IsOrphanInstaller(GameObject go)
        {
            if (go == null)
                return false;
            ExtenjectIconKind kind = GetHierarchyKind(go);
            if (kind != ExtenjectIconKind.MonoInstaller && kind != ExtenjectIconKind.PrefabInstaller)
                return false;
            if (IsOffScene(go))
                return false;
            EnsureRegistrations();
            return !IsRegistered(go);
        }

        private static bool TryFindInstallerPlace(GameObject go, out string contextName, out int place)
        {
            contextName = null;
            place = 0;
            EnsureRegistrations();
            var id = KeyOf(go);
            foreach (var ctxId in s_ContextOrder)
            {
                ContextRegistration reg = s_Registrations[ctxId];
                int monoIndex = reg.monoRefs.IndexOf(id);
                if (monoIndex >= 0)
                {
                    contextName = reg.goName;
                    place = reg.soCount + monoIndex + 1;
                    return true;
                }
                int siblingIndex = reg.siblingAutos.IndexOf(id);
                if (siblingIndex >= 0)
                {
                    contextName = reg.goName;
                    place = reg.soCount + reg.monoRefs.Count + siblingIndex + 1;
                    return true;
                }
            }
            return false;
        }

        private static bool IsRegistered(GameObject go)
        {
#if UNITY_6000_5_OR_NEWER
            EntityId id = go.GetEntityId();
#else
            int id = go.GetInstanceID();
#endif
            foreach (var ctxId in s_ContextOrder)
            {
                ContextRegistration reg = s_Registrations[ctxId];
                if (reg.monoRefs.Contains(id) || reg.siblingAutos.Contains(id))
                    return true;
            }
            return false;
        }

        private static ContextRegistration FindRegistrationForContext(GameObject go)
        {
            EnsureRegistrations();
            var id = KeyOf(go);
            if (s_Registrations.TryGetValue(id, out ContextRegistration reg))
                return reg;
            return null;
        }

#if UNITY_6000_5_OR_NEWER
        private static Dictionary<EntityId, ContextRegistration> s_Registrations;
        private static List<EntityId> s_ContextOrder;
        private static Dictionary<EntityId, int> s_RefOccurrences;
#else
        private static Dictionary<int, ContextRegistration> s_Registrations;
        private static List<int> s_ContextOrder;
        private static Dictionary<int, int> s_RefOccurrences;
#endif

        private sealed class ContextRegistration
        {
            public string goName = string.Empty;
            public int soCount;
            public int missingCount;
#if UNITY_6000_5_OR_NEWER
            public readonly System.Collections.Generic.List<EntityId> monoRefs =
                new System.Collections.Generic.List<EntityId>();
            public readonly System.Collections.Generic.List<EntityId> siblingAutos =
                new System.Collections.Generic.List<EntityId>();
#else
            public readonly System.Collections.Generic.List<int> monoRefs =
                new System.Collections.Generic.List<int>();
            public readonly System.Collections.Generic.List<int> siblingAutos =
                new System.Collections.Generic.List<int>();
#endif
            public int prefabCount;
        }

        internal static void ClearRegistrations()
        {
            s_Registrations = null;
            s_ContextOrder = null;
            s_RefOccurrences = null;
        }

#if UNITY_6000_5_OR_NEWER
        private static EntityId KeyOf(GameObject go)
        {
            return go.GetEntityId();
        }
#else
        private static int KeyOf(GameObject go)
        {
            return go.GetInstanceID();
        }
#endif

        /// <summary>
        /// Reads every context's serialized installer lists (scriptable + mono + prefabs)
        /// plus same-GO auto-installers when the sibling flag is set — mirroring
        /// Context.InstallInstallers order (SO first, then scene mono list, runtime
        /// siblings appended). Unknown/missing fields are skipped gracefully.
        /// </summary>
        private static void EnsureRegistrations()
        {
            if (s_Registrations != null)
                return;

#if UNITY_6000_5_OR_NEWER
            s_Registrations = new System.Collections.Generic.Dictionary<EntityId, ContextRegistration>();
            s_ContextOrder = new System.Collections.Generic.List<EntityId>();
            s_RefOccurrences = new System.Collections.Generic.Dictionary<EntityId, int>();
#else
            s_Registrations = new System.Collections.Generic.Dictionary<int, ContextRegistration>();
            s_ContextOrder = new System.Collections.Generic.List<int>();
            s_RefOccurrences = new System.Collections.Generic.Dictionary<int, int>();
#endif

            MonoBehaviour[] all;
            try
            {
                all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            }
            catch (System.Exception)
            {
                return;
            }

            foreach (MonoBehaviour behaviour in all)
            {
                if (behaviour == null)
                    continue;
                if (!IsContextKind(GetKind(behaviour.GetType())))
                    continue;

                GameObject go = behaviour.gameObject;
                var reg = new ContextRegistration { goName = go.name };
                var key = KeyOf(go);
                s_Registrations[key] = reg;
                s_ContextOrder.Add(key);

                SerializedObject serialized;
                try
                {
                    serialized = new SerializedObject(behaviour);
                }
                catch (System.Exception)
                {
                    continue;
                }

                var monoRefs = new System.Collections.Generic.List<UnityEngine.Object>();
                var soRefs = new System.Collections.Generic.List<UnityEngine.Object>();
                var prefabRefs = new System.Collections.Generic.List<UnityEngine.Object>();
                CollectAssetRefs(serialized, "_scriptableObjectInstallers", soRefs);
                CollectAssetRefs(serialized, "_monoInstallers", monoRefs);
                CollectAssetRefs(serialized, "_installerPrefabs", prefabRefs);
                reg.missingCount =
                    ArrayMissing(serialized, "_scriptableObjectInstallers", soRefs.Count)
                    + ArrayMissing(serialized, "_monoInstallers", monoRefs.Count)
                    + ArrayMissing(serialized, "_installerPrefabs", prefabRefs.Count);

                foreach (UnityEngine.Object obj in soRefs)
                {
                    if (obj != null && GetKind(obj.GetType()) != ExtenjectIconKind.None)
                        reg.soCount++;
                }
                foreach (UnityEngine.Object obj in prefabRefs)
                {
                    if (obj != null)
                        reg.prefabCount++;
                }
#if UNITY_6000_5_OR_NEWER
                var seenMono = new System.Collections.Generic.HashSet<EntityId>();
#else
                var seenMono = new System.Collections.Generic.HashSet<int>();
#endif
                foreach (UnityEngine.Object obj in monoRefs)
                {
                    var component = obj as Component;
                    if (component == null)
                        continue;
                    if (GetKind(component.GetType()) != ExtenjectIconKind.MonoInstaller)
                        continue;
                    var refKey = KeyOf(component.gameObject);
                    BumpOccurrences(refKey);
                    if (seenMono.Add(refKey))
                        reg.monoRefs.Add(refKey);
                }

                bool findSiblings = false;
                SerializedProperty flag = null;
                try
                {
                    flag = serialized.FindProperty("_findSiblingMonoInstallers");
                }
                catch (System.Exception)
                {
                    flag = null;
                }
                if (flag != null && flag.propertyType == SerializedPropertyType.Boolean)
                    findSiblings = flag.boolValue;

                if (findSiblings)
                {
                    foreach (Component component in go.GetComponents<Component>())
                    {
                        if (component == null)
                            continue;
                        if (GetKind(component.GetType()) != ExtenjectIconKind.MonoInstaller)
                            continue;
                        var refKey = KeyOf(go);
                        BumpOccurrences(refKey);
                        if (!seenMono.Contains(refKey))
                            reg.siblingAutos.Add(refKey);
                    }
                }
            }
        }

        private static void BumpOccurrences(
#if UNITY_6000_5_OR_NEWER
            EntityId key)
#else
            int key)
#endif
        {
            if (s_RefOccurrences == null)
                return;
            int count;
            s_RefOccurrences.TryGetValue(key, out count);
            s_RefOccurrences[key] = count + 1;
        }

        /// <summary>Null holes in a serialized array: size minus collected non-null refs.</summary>
        private static int ArrayMissing(SerializedObject serialized, string propertyPath, int collected)
        {
            SerializedProperty property = null;
            try
            {
                property = serialized.FindProperty(propertyPath);
            }
            catch (System.Exception)
            {
                return 0;
            }
            if (property == null || !property.isArray)
                return 0;
            int missing = property.arraySize - collected;
            return missing > 0 ? missing : 0;
        }

        private static void CollectAssetRefs(SerializedObject serialized, string propertyPath, System.Collections.Generic.List<UnityEngine.Object> refs)
        {
            SerializedProperty property;
            try
            {
                property = serialized.FindProperty(propertyPath);
            }
            catch (System.Exception)
            {
                return;
            }
            if (property == null || !property.isArray)
                return;
            for (int i = 0; i < property.arraySize; i++)
            {
                UnityEngine.Object reference = null;
                try
                {
                    reference = property.GetArrayElementAtIndex(i).objectReferenceValue;
                }
                catch (System.Exception)
                {
                    continue;
                }
                if (reference != null)
                    refs.Add(reference);
            }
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

        /// <summary>True when the object lives inside a prefab asset, a prefab instance, or an open prefab stage.</summary>
        public static bool IsOnPrefab(GameObject go)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(go))
                return true;
            if (PrefabUtility.IsPartOfPrefabInstance(go))
                return true;
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            return stage != null && stage.IsPartOfPrefabContents(go);
        }
    }
}
