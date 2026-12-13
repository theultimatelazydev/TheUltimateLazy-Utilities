---
name: ultimate-lazy-utilities
description: Use in a Unity project that has the dev.theultimatelazy.utilities package when writing editor tooling. Covers adding a tab or a window to the Ultimate Lazy Tools window, reading Git or Perforce info from editor scripts (branch, commit hash, stream), running git or p4 commands, changing the Editor window title template, and keeping link.xml in sync. Check here before writing a new EditorWindow, a Process wrapper around git, or a build step that stamps a commit.
---

# The Ultimate Lazy Utilities

Editor-only helpers from the `dev.theultimatelazy.utilities` package. Everything is in the
`UltimateLazy.Tools.Editor` namespace and assembly, so the calling code must live in an
`Editor` folder or an editor-only assembly definition that references
`UltimateLazy.Tools.Editor`.

Confirm the package is installed before relying on it: look for
`dev.theultimatelazy.utilities` in `Packages/manifest.json` (or a folder with that name
under `Packages/`).

## Editor tools go in a tab, not a new window

The package has a host window, `Tools > The Ultimate Lazy Dev > Ultimate Lazy Tools`, that
finds its tabs by reflection. To add a tool, implement `IUltimateLazyToolWindowTab`:

```csharp
using UltimateLazy.Tools.Editor;
using UnityEditor;

public class BuildNumberTab : IUltimateLazyToolWindowTab
{
    public string WindowName => "The Ultimate Lazy Tools"; // the window to appear in
    public string TabName => "Build Number";
    public string ParentTabName => "Build"; // optional: nests the tab in the sidebar

    public void OnGUI()
    {
        EditorGUILayout.LabelField("Build", EditorStyles.boldLabel);
    }
}
```

- The class needs a public parameterless constructor and is created again each time the
  window is enabled, so keep state that must survive in `EditorPrefs`, `SessionState` or
  an asset, not in instance fields.
- `OnGUI` is IMGUI. The window already wraps the tab in a scroll view.
- For a project-specific window with its own set of tabs, subclass
  `UltimateLazyToolsWindowBase`, override `WindowName` (tabs match on it) and `Layout`
  (`WindowLayout.Sidebar` or `WindowLayout.Tabs`), and add a `[MenuItem]` that calls
  `GetWindow<YourWindow>()`. Override `DefaultTabName` to pick the tab it opens on, and
  call `ChangeTab("Tab Name")` on the window to jump to a tab from code.
- To give a tab of the main window its own menu entry, add
  `[MenuItem(MainWindow.MenuRoot + "My Tab", priority = MainWindow.TabMenuPriority + 5)]`
  on a static method that calls `MainWindow.Open("My Tab")`. Keep the menu one level deep.
- When you add a tool to the package itself, also add it to the `Features` array in
  `Editor/About/AboutTab.cs` so the About tab lists it.

## Version control info

Do not start `git` or `p4` with `System.Diagnostics.Process` yourself.

| Need | Use |
| --- | --- |
| Current branch, cached | `GitInfoEditor.GitBranch` (empty outside a repository) |
| Current short commit hash, cached | `GitInfoEditor.GitCommitHash` |
| React to a branch switch or new commit | `GitInfoEditor.Changed` |
| Full hash, remote URL | `GitUtils.GetGitCommitHash()`, `GitUtils.GetGitRemoteUrl()` |
| Any other Git command | `GitUtils.TryRunGitCommand(args, out output)` (true only on exit code 0) or `GitUtils.RunGitCommand(args)` |
| Perforce stream, cached, never blocks | `PerforceInfoEditor.Stream` and `PerforceInfoEditor.Changed` |
| Any p4 command | `PerforceUtils.RunP4Command(args)` (null on failure, 5 second timeout) |
| Any other command line tool | `CommandLineRunner.Run(fileName, args, timeoutMs)` |

The cached values refresh when the Editor regains focus. In a build step read fresh
values with `GitUtils` instead of the cache, for example a short hash plus a dirty mark:

```csharp
GitUtils.TryRunGitCommand("rev-parse --short=8 HEAD", out var commit);
GitUtils.TryRunGitCommand("status --porcelain --untracked-files=no", out var changes);
string version = string.IsNullOrEmpty(changes) ? commit : commit + "-dirty";
```

Commands run from the Unity project folder. `PerforceInfoEditor` and the `PerforceUtils`
methods marked "main thread only" read Unity settings; `TryRunP4Command`,
`TryRunGitCommand` and `CommandLineRunner.Run` are safe on a background thread.

## Editor window title

The title template is edited in the **Editor Window Title Modifier** tab. There is one for
the whole computer (`EditorPrefs`, key `tuld_WindowTitle`) and, optionally, one for the
open project that wins over it (`EditorUserSettings` config value `tuld_WindowTitle`, in
the project's `UserSettings` folder). Tokens:
`{activeScene}`, `{applicationTitle}`, `{productName}`, `{platform}`, `{unityVersion}`,
`{gitBranch}`, `{gitCommit}`, `{p4Stream}`. A token with no value is dropped together with
the separator before it.

To add a token, add a line to the `Tokens` array in `EditorWindowTitleModifier.cs` inside
the package (only possible when the package is embedded under `Packages/`).

## link.xml

`Tools > The Ultimate Lazy Dev > Link XML Editor` writes `Assets/link.xml` from
the assembly-name prefixes stored in `Assets/LinkXmlConfig.asset`. When IL2CPP stripping
removes a type that is only reached by reflection, add the assembly prefix there and
update the file from that tab instead of editing `link.xml` by hand.
