namespace Sackrany.ExtenjectEditor
{
    /// <summary>
    /// Icon slot. Maps 1:1 to cells of icons/icons.png (odd = base role,
    /// even = same role inside a prefab, marked with corner brackets):
    /// ProjectContext(+Prefab), SceneContext(+Prefab), GameObjectContext(+Prefab),
    /// MonoInstaller, PrefabInstaller, View(+Prefab).
    /// </summary>
    internal enum ExtenjectIconKind
    {
        None = 0,
        ProjectContext,
        ProjectContextPrefab,
        SceneContext,
        SceneContextPrefab,
        GameObjectContext,
        GameObjectContextPrefab,
        MonoInstaller,
        PrefabInstaller,
        View,
        ViewPrefab,
    }
}
