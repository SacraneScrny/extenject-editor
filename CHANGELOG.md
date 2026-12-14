# Changelog

## [0.16.30]

- Removed the custom role font entirely (binary experiment for playmode render
  violations): no `Font`/`FontAsset` lookup, creation or assignment anywhere —
  row and info labels use the default editor font. A dead TextCore material was
  the prime suspect behind `MissingReferenceException: Material` plus the
  `generateVisualContent` add/remove/change trio (all surfaced without managed
  stacks, i.e. from native text rendering). TTF + OFL stay in `icons/` unused.

## [0.16.29]

- All deferred UI work moved from `row.schedule` to `EditorApplication.delayCall`
  (panel-scheduled actions can tick inside the render pass; delayCall always runs
  outside it); badge clamp measured the same way. No `schedule.Execute` remains.
- IMGUI callbacks hardened: `finishedDefaultHeaderGUI`, `projectWindowItemOnGUI`
  and legacy hierarchy drawers swallow exceptions so a dead playmode object can no
  longer unbalance the GUILayout stack (`Invalid GUILayout state` cascades).

## [0.16.28]

- Hardened playmode rendering violations: the bind now performs zero UI work
  (only schedules the deferred pass), so no tree or render-data write can run
  inside `generateVisualContent`/render; tint refreshes are coalesced into a
  delayed pass; row caches reset on playmode transitions.
- Fixed `MissingReferenceException: Material destroyed`: the cached TextCore
  `FontAsset` is validated (native material check with rebuild) and dropped on
  playmode transitions instead of outliving its material.

## [0.16.27]

- Fixed playmode `BindViewItem` exceptions (`added / removed / change render data`):
  the bind no longer mutates the row tree (`Insert`/`Add` moved to a deferred
  `schedule.Execute` pass that re-resolves recycled rows); repaints coalesced
  into a single delayed pass instead of a repaint per row, breaking the
  rebind loop on spawn/despawn.

## [0.16.26]

- Font license hygiene: added `icons/OFL.txt` (SIL OFL 1.1, text from the
  JetBrains Mono repository) + attribution in the README. The TTF itself is untouched.

## [0.16.25]

- Removed all diagnostics: `SelfTest` (file deleted), `Diagnostics/Verbose Logging`,
  `Diagnostics/Refresh Caches`. Alarms, icons and docs are untouched.

## [0.16.24]

- ORPHAN no longer goes red off-scene (prefab asset and stage: nothing to judge by,
  only the bracket icon stays, with no info group). Scene instances as before.
- Registration duplicates: an installer in two lists (or twice in one — runtime
  would install it twice) — red + `DUP xN`, priority below ORPHAN.
- Broken scripts on a role object (null slots with a known role) — red +
  `BROKEN`, lowest priority (`ORPHAN` > `MISSING`/`DUP` > `BROKEN`).

## [0.16.23]

- Missing alarm in contexts (orphan analog, same `orphanTint`): null holes
  in installer lists paint the context row red, the name is struck through,
  the counter is replaced by `MISSING xN`. All three lists count (SO/mono/prefabs).

## [0.16.22]

- "Inside prefab" pairs for contexts and View (even cells — same shapes in corner
  brackets): an object in a prefab/on the prefab stage gets the bracket variant,
  prefab assets in Project too. Installers as before (Mono/Prefab).
  Counting, tints and fonts treat prefab variants as their base roles.

## [0.16.21]

- Sliced the author's new sheet (same set in blue-gray), mapping unchanged.

## [0.16.20]

- Sliced the author's new sheet (prefab brackets pulled inside the cell), mapping unchanged.

## [0.16.19]

- Sliced the author's new sheet (same set in light gray), mapping unchanged.

## [0.16.18]

- Icon tinting removed entirely (didn't land): icons are drawn as-is again,
  config colors only affect fade/line/triangle.

## [0.16.17]

- Icons given the config alpha as-is (shared translucency with the row fade).

## [0.16.16]

- Icons tinted with config colors (RGB + opaque alpha): hierarchy
  (badge and native slot), legacy, Project (list/grid), Inspector.
  View stays white. Editing config colors repaints icons live.

## [0.16.15]

- Sliced the author's new sheet (folder / square / triangle / circle /
  triangle in brackets / eye), mapping unchanged.

## [0.16.14]

- Sliced the author's new sheet (white minimalism), mapping unchanged.

## [0.16.13]

- Author icons from the sheet: same set in white (for the dark theme).

## [0.16.12]

- Author icons from the sheet (5×5 slice with no insets): volumetric blue — folder /
  stack / cube / document / cube in brackets / eye.

## [0.16.11]

- Author icons (silhouette pass), mapping and sizes unchanged.

## [0.16.10]

- Hierarchy badge aims at 22px but measures the live row height once and
  clamps to it (all rows are equal) — maximum with no bleed into neighbours
  on any theme/scale. The fade starts right after the actual badge.

## [0.16.9]

- Author icons (v2 folder): flat bold silhouettes with no badge plates — folder / layers /
  wireframe cube / wrench / cube in brackets / eye. Rendered from SVG at 256.

## [0.16.8]

- Bigger badges: Hierarchy 16→22, Project grid 20→28, list 14→16, Inspector
  20→26. Legacy IMGUI hierarchy stays 16 (fixed row height).

## [0.16.7]

- Icons v3: plate almost to the cell edge, glyphs bigger and bolder, deeper colors
  (stronger white-on-plate contrast). Groups and glyphs unchanged.

## [0.16.6]

- Icons v2 for 16px readability: saturated rounded plate filling the whole cell
  + one white glyph, no small stuff. Blue plate — contexts (folder / layers /
  wireframe cube), violet — installers (document / cube in prefab brackets),
  green — View (eye).

## [0.16.5]

- Role icons regenerated in code (flat vector, 256px, transparency):
  folder / layers / cube / `</>` document / dark cube in prefab frame / eye.
  Badge coding: blue gear — contexts, violet — installers, View with no badge.
  Cell mapping unchanged.

## [0.16.4]

- Updated role icons (sheet redraw), mapping unchanged.

## [0.16.3]

- Updated role icons (sheet redraw), mapping unchanged.

## [0.16.2]

- New role icons (redrawn sheet): folder, diamond, cube, script, prefab cube, eye — cell mapping unchanged.

## [0.16.1]

- Default colors: context #0957D6 a109, installer #00336F a71, orphan #FF4C4C a125.

## [0.16.0]

- Live registration updates: editing installer lists in the context inspector
  instantly recomputes orphans/counters/places (full resync of visible rows, no
  rebind needed). The registration cache resets only on context edits —
  plain scene transforms recompute nothing.
- Enabled/Highlight Rows toggles apply instantly to all visible rows.

## [0.15.0]

- Honest counting: the installer count is read from the context's serialized lists
  (SO + mono + prefabs + same-GO when flagged), not from the hierarchy. Queue place —
  the real install order (SO → mono list → sibling tail).
- Orphan = not registered in any context (nesting without a list entry doesn't
  save you — such an installer never runs).

## [0.14.0]

- Orphans: an installer with no context on itself or above (in the current scene) paints red
  (`orphanTint` in the config), the name is struck through (`<s>`), info shows `ORPHAN`.
  Binding — hierarchy structure only, serialized lists are not read.

## [0.13.0]

- Info group moved from the label to the right row edge (RightCustomContainer):
  text + «<», after all extra elements, no conflict with the toggle checkbox.
  Room for the absolute triangle reserved by a margin.

## [0.12.0]

- Info suffix right in the row label (rich text): contexts — installer count
  inside, installers — context name + queue place (`Name #k`), then
  a tinted `<`. Small semi-transparent monospace text, chevron in the role color.
  Text is written as an absolute value of the live name — no sticking.

## [0.11.0]

- «<» triangle at the right edge of role rows: texture generated in code
  (white triangle on transparent, tinted in the role color), separate element over the fade.

## [0.10.1]

- Font via FontAsset (`-unity-font-definition` takes precedence over `-unity-font`,
  and the editor theme sets exactly the definition — that's why the previous version silently failed).
  FontAsset is built from the TTF once with a dynamic atlas.

## [0.10.0]

- Row label font: JetBrains Mono from the package, contexts and installers only
  (View and plain rows untouched). Stock `item.Name` slot, reset on recycle.
  Global editor fonts are never touched.

## [0.9.3]

- Live color updates: repaint on `Undo.postprocessModifications`
  (undoRedoPerformed fires only on Ctrl+Z, not on edit — my mistake),
  skipping no-op calls when colors didn't change.

## [0.9.2]

- Config colors applied live: each row element remembers its role,
  repaint goes via undo (Inspector edits) and projectChanged, no rebind.

## [0.9.1]

- Fade starts after the icon (x=27), not from the left edge.

## [0.9.0]

- Row composition left to right: 3px vertical line at the edge, 16px icon,
  fade to the right edge, 4px gaps. All fixed, no layout measuring.
  The stock icon hides while our badge shows (restored on recycle).

## [0.8.0]

- Row highlight rework: mirror fade removed, the main one spans the whole row
  (left edge → right edge), and on the left — a 3px vertical line before the icon in the
  fade color (icon between the line and the fade).
- Colors in the config: the package ships `icons/DefaultExtenjectIconsConfig`, the project one is created
  via `Tools/Extenject Icons/Open Config` as `Assets/ExtenjectIconsConfig.asset`
  and overrides the default. The config holds context and installer colors.

## [0.7.4]

- Second line: mirror fade from the left edge to the main one's start (3px thick,
  vertically centered), half as opaque as the main one.

## [0.7.3]

- Fade shift from the icon 4px → 2px, transparency doubled (alpha 0.14).

## [0.7.2]

- Fade shift from the icon 6px → 4px.

## [0.7.1]

- Row fade starts left of the icon (nesting-aware, 6px shift),
  not from the left edge: a separate absolute element behind the content, position
  measured from the icon after layout, clicks pass through (`Ignore`).

## [0.7.0]

- Hierarchy row highlight with a fade (`icons/fade_right.png`): contexts — blue,
  installers — violet, View not painted. Background under the text, rows are pooled —
  background resets on role-less rows. `Highlight Rows` toggle.
- Legacy IMGUI hierarchy: icons only, no row background fill (it would sit over the text there).

## [0.6.0]

- Native subsystem removed: no project file is mutated anymore.
  Only stock draw hooks — Hierarchy, Project, Inspector.
  Migration from 0.4.x–0.5.0: once run `Diagnostics/Clear Script Icons` on
  the old version, so `.meta` files return to default icons.
- Project: badges instead of replacement. List — 14px at the row end, two-tab
  (28px) margin off the right edge; grid — 20px in the preview corner. No background fills.
- Inspector: 20px append badge in the headers of components, MonoScript and SO (no
  "nativity" detection — it's gone).

## [0.5.0]

- Native icons for `.asset` installers too (ScriptableObjectInstaller and derivatives):
  import, auto-pass, Reapply/Clear — covers both `.cs` and `.asset`.
- Header drawing is back in the Inspector, but components only: covers the case
  of scripts from immutable Packages (Zenject's own contexts). Duplicates excluded —
  if a script already has a native icon, no badge is added.

## [0.4.2]

- Hierarchy diagnostics: `Verbose Logging` writes the GO name, the recognized role and the full
  component list — shows what the classifier returned on contexts.
- `Diagnostics/Refresh Caches`: cache reset + Hierarchy/Project repaint.

## [0.4.1]

- Native icons applied to pre-existing scripts too: auto-pass on editor load
  (TypeCache, only matched types touch the AssetDatabase). Reinstalling
  the package now picks up the whole project by itself; `Reapply` stays for manual runs.
  Enabling the `Native Script Icons` / `Show *View Icons` toggles backfills too.

## [0.4.0]

- Native script icons: `ScriptIconAssigner` sets the role via `SetIconForObject`
  right in the script's `.meta` — the icon replaces the default C# one everywhere (Project list+grid,
  component and script header in the Inspector). `Assets/` only, only over the default
  (custom ones untouched), each asset once; rollback — `Diagnostics/Clear Script Icons`.
- Prefabs untouched natively (would kill the 3D preview) — the corner badge stays for them.
- Header drawing removed from the Inspector (unneeded: native icons are already in the header).
- Mipmaps: the 301→16 downscale no longer "pixels" — mipmaps on for all icons,
  bilinear filter, runtime slicing replaced with ready-made assets.
- Dynamic `.cs` drawing in Project removed (replaced by native).

## [0.3.0]

- Project: icons drawn INSTEAD of defaults (list — 16px left over the stock slot,
  grid — instead of the preview; file label not overlapped). Background under the icon in the theme color,
  selection highlights like native icons.
- Inspector: header hook diagnostics — `Tools/Extenject Icons/Diagnostics/Verbose Logging`
  writes target and recognized role to the console on every header open.

## [0.2.0]

- Role icon in the Inspector header: components (prefab rule as in Hierarchy),
  MonoScript assets and ScriptableObject installers.
- Stock margins: in the UITK hierarchy the icon takes the native slot with no shifts,
  the Project badge — in the corner with no extra margins.

## [0.1.0] — 2026-12-11

- Zenject role icons in the Hierarchy (left of the name, 6px gap) and Project (`.cs` + `.prefab`).
- 5×5 mapping: ProjectContext, SceneContext, GameObjectContext, MonoInstaller, PrefabInstaller, View.
- Prefab installer decided by fact (part of a prefab), not by class name.
- View suffix with the `Tools/Extenject Icons/Show *View Icons` toggle.
- New UITK hierarchy in Unity 6000.6+ and legacy IMGUI hierarchy support.
- Headless self-test: `Sackrany.ExtenjectEditor.SelfTest.Run`.
