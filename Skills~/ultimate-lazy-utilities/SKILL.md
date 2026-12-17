---
name: ultimate-lazy-utilities
description: Use in a Unity project that has the dev.theultimatelazy.utilities package when writing editor tooling. Covers adding a tab or a window to the Ultimate Lazy Tools window, reading Git or Perforce info from editor scripts (branch, commit hash, stream), running git or p4 commands, changing the Editor window title template, keeping link.xml in sync, making game data (ScriptableObjects and lists) editable as tables in the Game Data window, showing which commit a build came from, writing command line build scripts, and fitting UI to the safe area. Check here before writing a new EditorWindow, a Process wrapper around git, or a build step that stamps a commit.
---

# The Ultimate Lazy Utilities

Helpers from the `dev.theultimatelazy.utilities` package. The editor tools are in the
`UltimateLazy.Tools.Editor` namespace and assembly, so code that calls them must live in an
`Editor` folder or an editor-only assembly definition that references
`UltimateLazy.Tools.Editor`. The runtime parts (`BuildStamp`, `SafeArea`, the Game Data
attributes) have their own assemblies and are covered at the end.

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
| Tracked files changed since the last commit | `GitUtils.HasUncommittedChanges()` |

The cached values refresh when the Editor regains focus. In a build step read fresh
values with `GitUtils` instead of the cache.

Do not write a build step that stores the commit for the game to read: `BuildStamp`
already does that (see below).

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
the separator before it and the brackets right around it, so `{gitBranch} ({gitCommit})`
never leaves an empty `()`.

To add a token, add a line to the `Tokens` array in `EditorWindowTitleModifier.cs` inside
the package (only possible when the package is embedded under `Packages/`).

## link.xml

`Tools > The Ultimate Lazy Dev > Link XML Editor` writes `Assets/link.xml` from
the assembly-name prefixes stored in `Assets/LinkXmlConfig.asset`. When IL2CPP stripping
removes a type that is only reached by reflection, add the assembly prefix there and
update the file from that tab instead of editing `link.xml` by hand.

## Which commit a build came from

`UltimateLazy.Tools.BuildStamp` (runtime, assembly `UltimateLazy.Tools.BuildStamp`) works
in builds and in the Editor with no setup. Use it for version labels, bug reports and
logs instead of generating a version file yourself.

| Need | Use |
| --- | --- |
| Commit to show to a person | `BuildStamp.Label` (`1a2b3c4d`, or `1a2b3c4d+changes`) |
| The parts | `BuildStamp.Commit`, `BuildStamp.Branch`, `BuildStamp.HasUncommittedChanges` |
| When the build was made | `BuildStamp.BuildTimeUtc` (null in the Editor) |
| Whether any of it is known | `BuildStamp.IsKnown` (false outside a Git repository) |

Code in an assembly definition must reference `UltimateLazy.Tools.BuildStamp`. The stamp
file is written before each build and deleted after it; never commit or edit
`Assets/Resources/UltimateLazyBuildStamp.txt`.

## Build scripts

For a build started with `-executeMethod`, use `UltimateLazy.Tools.Editor.BuildUtils`
instead of parsing `Environment.GetCommandLineArgs()` or calling `EditorApplication.Exit`
by hand.

```csharp
public static void FromCommandLine()
{
    BuildUtils.RunAndExit(() =>
    {
        var output = BuildUtils.GetCommandLineArgument("output", "Builds/Game.exe");
        var report = BuildPipeline.BuildPlayer(
            BuildUtils.GetEnabledScenes(), output,
            EditorUserBuildSettings.activeBuildTarget, BuildOptions.None);
        if (!BuildUtils.Succeeded(report)) return false;
        BuildUtils.ZipFolder("Builds", "Game.zip");
        BuildUtils.WriteChecksum("Game.zip");
        return true;
    });
}
```

`RunAndExit` exits with 0 when the function returns true and 1 when it returns false or
throws. `ZipFolder` takes an optional filter that receives each entry path with forward
slashes. `HasCommandLineArgument(name)` is for flags without a value.

## Safe area for UI

For notches and the home indicator, add `UltimateLazy.Tools.UI.SafeArea` (Add Component,
The Ultimate Lazy Dev, Safe Area) to a child that fills a full-screen canvas, and parent
the controls to it. Keep full-screen backgrounds outside. Do not write another safe area
script. Each edge has a toggle (`_left`, `_right`, `_top`, `_bottom`). The component
drives the anchors, so do not set them from other code.

## Game data tables

Do not write a custom editor window to edit lists of ScriptableObjects or balance values.
Mark the data and it shows up in `Tools > The Ultimate Lazy Dev > Game Data`. The
attributes are in `UltimateLazy.Tools.GameData` (runtime assembly
`UltimateLazy.Tools.GameData`, reference it from assembly definitions).

| Need | Use |
| --- | --- |
| One row per asset of a class | `[GameDataTable("Enemies")]` on the ScriptableObject class |
| One row per element of a list | `[GameDataTable("Levels")]` on a `List<T>` or array field of a ScriptableObject; `T` is a `[Serializable]` class |
| Settings that exist once, as a form | `[GameDataForm("Globals")]` on the ScriptableObject class |
| Tab order, grouping, row name | `Order = 1`, `GroupBy = nameof(kind)`, `NameField = nameof(Entry.title)` on `GameDataTable` |
| Column heading, width, position | `[GameDataColumn(Title = "On", Width = 40, Order = 1)]` on the field |
| Keep a field out of the window | `[GameDataHide]` |
| Several values under one heading | Put them in a `[Serializable]` struct and use it as a field; its fields become columns under the struct field's name |
| Say what a value is for | Unity's `[Tooltip]`, shown on the column heading and when a cell is clicked |
| Error while a reference or text is empty | `[GameDataRequired]` |
| Number limits | Unity's `[Min]` and `[Range]`, which the window reports as errors |
| Any other rule | Implement `IGameDataValidated.Validate(GameDataIssues issues)` and call `issues.Error(message, nameof(field))` or `issues.Warning(...)` |

Columns come from the serialized fields; lists are edited in a panel below the table. A
field of a nested struct is named by its path in validation: `issues.Error(message,
"resistances.fire")`. Sorting, grouping, the color scale and the search are done by the
user in the window and need no code. `IGameDataValidated` works on the asset, on a list element, and on the
asset that holds a list table (for rules about the whole table). From editor code,
`GameDataValidation.ValidateAll()` returns every problem and `GameDataValidation.HasErrors()`
tells whether to stop a build; `GameDataWindow.Open("Enemies")` opens the window on a tab.

## Modules can be turned off

A project can leave a runtime module out with a scripting define symbol:
`ULTIMATE_LAZY_NO_BUILD_STAMP`, `ULTIMATE_LAZY_NO_UI` or `ULTIMATE_LAZY_NO_GAME_DATA`. If
`BuildStamp`, `SafeArea` or the `GameData` attributes do not resolve, check the Player settings for these symbols before assuming the package
is missing.
