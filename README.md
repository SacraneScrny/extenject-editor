# Extenject Editor Icons

```
https://github.com/SacraneScrny/extenject-editor.git
```
*Package Manager → + → Add package from git URL → paste.*

UPM package: Extenject/Zenject icons in the Hierarchy, Project window and Inspector.

Only stock editor draw hooks, no project file mutations: the package never writes
to `.meta` or assets, everything is drawn by dynamic editor callbacks.

Works **with no dependency on Zenject**: roles are resolved by walking base-type
names, so in a project without Zenject the package simply draws nothing (and never crashes).

## What is drawn

| Icon (5×5 cell) | Role |
|---|---|
| r0c0 — gray folder | `ProjectContext` |
| r0c1 — gray folder in brackets | `ProjectContext` **inside a prefab** |
| r0c2 — gray square | `SceneContext` |
| r0c3 — gray square in brackets | `SceneContext` **inside a prefab** |
| r0c4 — gray triangle | `GameObjectContext` |
| r1c0 — gray triangle in brackets | `GameObjectContext` **inside a prefab** |
| r1c1 — gray circle | installer (`MonoInstaller`, derivatives, `ScriptableObjectInstaller`) |
| r1c2 — gray circle in brackets | installer **on a prefab** (decided by fact, not by class name) |
| r1c3 — gray eye | any component with the `View` suffix |
| r1c4 — gray eye in brackets | `View` **inside a prefab** |

Odd cells (1, 3, 5, 7, 9) — original, even cells — the same icon inside a prefab (corner brackets).

Priority on one object: context > installer > View.

- **Hierarchy**: left to right — 3px vertical line at the row edge, badge up to 22px (fits the row height), fade to the right edge, 4px gaps; at the right edge a role-colored «<» triangle, before it an info group (count of *registered* installers for contexts, `Name #k` for installers — k is the place in the real install queue, `ORPHAN` for orphans). Context/installer row labels — JetBrains Mono. Orphans (installer with no context on itself/above, scene only — no ORPHAN is set off-scene): red fade, struck-through name. Holes in context lists (null): same red, counter replaced by `MISSING xN`. Duplicates (installer in two lists) — `DUP xN`, broken scripts on a role object — `BROKEN`. Toggles `Highlight Rows`, `Enabled`.
- **Project**: badges — `.cs` by class role, `.prefab` by components inside. List: 16px at the row end, 28px (two tabs) off the right edge. Grid: 28px in the preview corner.
- **Inspector**: 26px badge in the header — on components, selected `.cs` files and ScriptableObjects.

## Draw zones (to avoid conflicts with other drawers)

- UITK Hierarchy: own badge instead of the stock icon (left, up to 22px), line/fade/triangle as absolute elements behind the content, info group in `RightCustomContainer` (at the right edge, after all extra elements). The `LeftCustomContainer` (home of the `HierarchyActiveToggle` toggle) is left alone.
- Legacy IMGUI Hierarchy: `Rect(rect.x + LegacyLeftOffset, ...)` 16×16 over the stock icon (`LegacyLeftOffset` defaults to 0).
- Project: badges only (`projectWindowItemOnGUI`) — list: row end −28px, grid: preview corner.
- Inspector: append-only to the header (`finishedDefaultHeaderGUI`) — components, scripts, SO.
- Highlight colors: `icons/DefaultExtenjectIconsConfig` in the package (contexts, installers, orphans `orphanTint`); your own — `Tools/Extenject Icons/Open Config` (creates `Assets/ExtenjectIconsConfig.asset`).
- Label font: default editor font (the bundled JetBrains Mono in `icons/` is unused for now: a custom FontAsset outlived its native material and crashed playmode rendering, see 0.16.30).
- Settings: `Enabled`, `Show *View Icons`, `Highlight Rows`.

## Structure

```
package.json
Editor/   — asmdef + code (Editor platform only)
icons/    — icons.png (5×5 grid: original/prefab pairs) + .meta
```
