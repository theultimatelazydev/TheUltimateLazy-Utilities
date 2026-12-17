# The Ultimate Lazy Utilities

> I compiled a bunch of utilities for Unity in this package so I don't have to keep rewriting them.

[![Unity](https://img.shields.io/badge/Unity-2021.2%2B-black?logo=unity)](https://unity.com/)
[![UPM](https://img.shields.io/badge/UPM-dev.theultimatelazy.utilities-blue)](https://docs.unity3d.com/Manual/upm-git.html)
[![Version](https://img.shields.io/badge/version-0.6.0-orange)](package.json)
[![License](https://img.shields.io/badge/license-MIT-green)](LICENSE.md)

A small, dependency-free Unity package with editor tooling and runtime bits I kept
copy-pasting between projects: a self-populating tools window, a `link.xml` generator,
a spreadsheet-like window for game data, Git and Perforce helpers for the editor, a
customizable Unity window title, a build stamp
that tells a build which commit it came from, helpers for build scripts, a safe area
component for UI, and a couple of 2D grayscale shaders for both the Built-in and Universal
render pipelines.

---

## Installation

### Package Manager (Git URL)

`Window ▸ Package Manager ▸ + ▸ Add package from git URL...`

```
https://github.com/theultimatelazydev/TheUltimateLazy-Utilities.git
```

### manifest.json

```jsonc
{
  "dependencies": {
    "dev.theultimatelazy.utilities": "https://github.com/theultimatelazydev/TheUltimateLazy-Utilities.git"
  }
}
```

Pin to a specific commit or tag by appending `#<tag-or-sha>`, for example `#v.0.3.0`.

**Requirements:** Unity **2021.2** or newer. No third-party dependencies.

---

## Quick start

1. Install the package.
2. Open `Tools ▸ The Ultimate Lazy Dev ▸ Ultimate Lazy Tools`. It opens on the **About** tab,
   which lists everything the package includes.
3. Pick a tool from the sidebar, or hit its button in the About tab.

Every tool in the package registers itself into that single window — no extra setup, no
menu-item sprawl.

---

## What's inside

| Tool | Where | What it does |
| --- | --- | --- |
| **Ultimate Lazy Tools window** | `Tools ▸ The Ultimate Lazy Dev ▸ Ultimate Lazy Tools` | Host window that auto-discovers tool tabs via reflection. Sidebar or toolbar layout, nested tabs, resizable divider. |
| **About** | `… ▸ About` | First tab of the tools window: installed version, links to the readme, changelog and license, and a list of everything included with a button to open each tool. |
| **Editor Window Title Modifier** | `… ▸ Editor Window Title Modifier` | Rewrites the Unity main window title from a token template: scene, project, platform, Git branch and commit, Perforce stream. Persisted in `EditorPrefs`. |
| **Link XML Editor** | `… ▸ Link XML Editor` | Generates and maintains `Assets/link.xml` from assembly-name prefixes, with an ignore list. |
| **Log Git Commits** | `… ▸ Log Git Commits` | Logs every commit on the current branch since it diverged from its base branch. |
| **Git info API** | `UltimateLazy.Tools.Editor.GitUtils`, `GitInfoEditor` | Branch name, commit hash, remote URL, arbitrary Git commands — from editor scripts. |
| **Perforce info API** | `UltimateLazy.Tools.Editor.PerforceUtils`, `PerforceInfoEditor` | Current stream and arbitrary `p4` commands, with a timeout so a slow server never freezes the editor. |
| **Game Data window** | `… ▸ Game Data` | Edits game data like a spreadsheet: a tab per table, a row per asset or list element, a cell per field, and a list of what is wrong with the data. |
| **Build stamp** | `UltimateLazy.Tools.BuildStamp` | Tells the running game which Git commit and branch it was built from, whether there were uncommitted changes, and when it was built. |
| **Build script helpers** | `UltimateLazy.Tools.Editor.BuildUtils` | Command line arguments, exit codes, zipping the build and writing its SHA-256 checksum. |
| **Safe Area** | `Add Component ▸ The Ultimate Lazy Dev ▸ Safe Area` | Keeps a UI rect clear of notches, rounded corners and the home indicator. |
| **Claude skill** | `… ▸ Install Claude Skill` | Copies a skill into the project's `.claude/skills` so coding agents use this package instead of rewriting it. |
| **Grayscale 2D shaders** | `UltimateLazyDev/2D/...` | Sprite grayscale with an adjustable blend, in Built-in and URP variants, plus ready-made materials. |
| **Grayscale UI shader** | `UltimateLazyDev/UI/Grayscale` | The same grayscale for uGUI `Image`/`RawImage`, with mask and `RectMask2D` support, in any pipeline. |

---

## Samples

`Window ▸ Package Manager ▸ The Ultimate Lazy Utilities ▸ Samples ▸ Dynamic Window Editor`
imports three small example tabs and three windows that host them (sidebar layout, toolbar
layout, and a hand-rolled window) under `Assets/Samples`. They show up in
`Tools ▸ The Ultimate Lazy Dev ▸ Examples`.

`… ▸ Samples ▸ Game Data` imports three example tables, a form and their assets for the
[Game Data window](#game-data-window). A few of the values are wrong on purpose, so the
window has problems to show.

---

## The dynamic tools window

The window doesn't know about its tools ahead of time. On enable it scans loaded
assemblies for implementations of `IUltimateLazyToolWindowTab` and builds the tab tree
from them. Drop a new class anywhere in your project and it shows up.

### Adding your own tab

```csharp
using UltimateLazy.Tools.Editor;
using UnityEditor;
using UnityEngine;

public class BuildNumberTab : IUltimateLazyToolWindowTab
{
    // Must match the target window's WindowName.
    public string WindowName => "The Ultimate Lazy Tools";

    public string TabName => "Build Number";

    // Optional: nest this tab under a parent node in the sidebar.
    public string ParentTabName => "Build";

    public void OnGUI()
    {
        EditorGUILayout.LabelField("Build", EditorStyles.boldLabel);

        if (GUILayout.Button("Bump"))
        {
            PlayerSettings.bundleVersion = /* ... */ PlayerSettings.bundleVersion;
        }
    }
}
```

Implementations are instantiated with `Activator.CreateInstance`, so the class needs a
**public parameterless constructor**. Put the file in an editor-only assembly (or an
`Editor/` folder) since `OnGUI` uses `UnityEditor` APIs.

### Your own window

Subclass `UltimateLazyToolsWindowBase` to get a second, separately-populated window:

```csharp
public class MyToolsWindow : UltimateLazyToolsWindowBase
{
    protected override string WindowName => "My Tools";       // tabs match on this
    protected override WindowLayout Layout => WindowLayout.Sidebar; // or .Tabs
    protected override float MinWidth => 600f;
    protected override float MinHeight => 400f;
    protected override string DefaultTabName => "Build Number"; // shown when nothing is selected

    [MenuItem("Tools/My Tools")]
    public static void ShowWindow() => GetWindow<MyToolsWindow>("My Tools");
}
```

| Member | Default | Notes |
| --- | --- | --- |
| `WindowName` | *(abstract)* | Tabs whose `WindowName` matches are collected here. |
| `Layout` | `WindowLayout.Tabs` | `Tabs` = horizontal toolbar, `Sidebar` = tree view. |
| `MinWidth` / `MinHeight` | `400` / `300` | Applied to `minSize` on enable. |
| `DefaultTabName` | `null` | Tab shown when the window opens with nothing selected. |

Call `RefreshTabs()` to rescan after a domain reload, or `ChangeTab("Tab Name")` to jump
to a tab programmatically.

---

## Editor Window Title Modifier

Replaces Unity's main window title with your own template. Default:

```
{activeScene} - {applicationTitle} - {platform} - {unityVersion} - {gitBranch} ({gitCommit})
```

```
Main - MyGame - Windows, Mac, Linux - 6000.3.10f1 - feature/inventory (387acfc)
```

Open the tab, type the title you want, and put a token in `{ }` wherever a live value
should go. The tab lists every token; clicking one adds it to the end of the template, and
a preview shows the result before you hit **Update Window Title**.

| Token | Value |
| --- | --- |
| `{activeScene}` | Name of the currently open scene |
| `{applicationTitle}` | Project folder name |
| `{productName}` | Product Name from Player Settings |
| `{platform}` | Active build target |
| `{unityVersion}` | Editor version |
| `{gitBranch}` | Current Git branch, via `GitInfoEditor` |
| `{gitCommit}` | Short hash of the current Git commit, via `GitInfoEditor` |
| `{p4Stream}` | Perforce stream of the workspace (for example `//depot/main`), via `PerforceInfoEditor` |

A token with no value is left out together with the separator before it and the brackets
right around it (`( )`, `[ ]` or `< >`), so a template like this one works in Git projects,
Perforce projects and projects with neither:

```
{activeScene} - {applicationTitle} - {gitBranch} ({gitCommit}) - {p4Stream}
```

```
Main - MyGame - feature/inventory (387acfc)      (Git)
Main - MyGame - //depot/main                     (Perforce)
Main - MyGame                                    (no version control)
```

Anything in `{ }` that is not a token is kept as typed.

The Git and Perforce values are read again whenever the editor regains focus, so the title
follows a branch switch or a new commit made in a terminal. `{p4Stream}` only starts `p4`
if the template actually uses it.

Useful when you keep three copies of the same project open and can't tell which is which
in the taskbar.

### One title for every project, or one per project

By default the template is stored per-machine in `EditorPrefs` under `tuld_WindowTitle`,
so it applies to every project on that computer.

Check **Use a different title for this project only** to give the open project its own
template. That one is stored with `EditorUserSettings` in the project's `UserSettings`
folder, which Unity's standard ignore files keep out of version control, so it stays
personal and does not show up as a change for your team. Uncheck the box and update the
title to go back to the computer-wide template.

> Based on [mob-sakai/MainWindowTitleModifierForUnity](https://github.com/mob-sakai/MainWindowTitleModifierForUnity).

---

## Link XML Editor

IL2CPP managed code stripping happily removes types you only ever touch by reflection.
This tool keeps `Assets/link.xml` in sync so it doesn't.

1. Open the **Link XML Editor** tab.
2. Add one or more **prefixes** (e.g. `MyGame`, `Company.`).
3. Add any **ignored assemblies** you don't want preserved.
4. Hit **Update link.xml**.

Every loaded assembly whose name starts with a prefix — excluding `*.Editor` assemblies
and anything on the ignore list — gets written as
`<assembly fullname="..." preserve="all" />`. Existing entries are left alone, and
assemblies added to the ignore list are removed from the file on the next run.

Settings live in a `LinkXmlConfig` ScriptableObject at `Assets/LinkXmlConfig.asset`,
created automatically on first use. You can also create one manually via
`Create ▸ ScriptableObjects ▸ LinkXmlConfig`.

---

## Git utilities

`GitInfoEditor` caches the Git state on editor load and refreshes it every time the editor
regains focus:

```csharp
Debug.Log(GitInfoEditor.IsGitRepository); // false outside a Git work tree
Debug.Log(GitInfoEditor.GitBranch);       // "feature/inventory" ("" outside a repository)
Debug.Log(GitInfoEditor.GitCommitHash);   // "387acfc"
Debug.Log(GitInfoEditor.GitBaseBranch);   // best-guess parent branch, worked out on first use

GitInfoEditor.Changed += () => Debug.Log("Branch or commit changed");
GitInfoEditor.Refresh();                  // read it again right now
```

`GitUtils` wraps the `git` CLI for anything else:

```csharp
GitUtils.IsGitRepository();              // bool
GitUtils.GetCurrentGitBranch();          // rev-parse --abbrev-ref HEAD
GitUtils.GetGitCommitHash();             // rev-parse HEAD
GitUtils.GetGitCommitHashSimplified();   // rev-parse --short HEAD
GitUtils.GetGitRemoteUrl();              // config --get remote.origin.url
GitUtils.RunGitCommand("status --short");// anything else, returns what Git printed

// True only when Git ran and exited with code 0; logs nothing.
if (GitUtils.TryRunGitCommand("describe --tags", out var tag))
    Debug.Log(tag);
```

Handy for stamping build numbers, embedding a commit hash in a debug overlay, or gating
editor tooling on branch name. Requires `git` on the `PATH`; commands run relative to the
editor's working directory (the project root).

---

## Perforce utilities

`PerforceInfoEditor` caches the stream of the current workspace. Nothing runs until
`Stream` is read for the first time; from then on it is looked up in the background and
again when the editor regains focus, so it never blocks:

```csharp
Debug.Log(PerforceInfoEditor.Stream);     // "//depot/main", or "" until the first lookup ends
PerforceInfoEditor.Changed += () => Debug.Log(PerforceInfoEditor.Stream);
```

`PerforceUtils` wraps the `p4` CLI:

```csharp
PerforceUtils.GetCurrentStream();        // blocking version of the above
PerforceUtils.RunP4Command("info");      // anything else; null when it fails
PerforceUtils.TryRunP4Command("changes -m1", out var output, timeoutMs: 3000);
```

Every call has a timeout (5 seconds by default) because `p4` talks to a server. When the
project uses Unity's own Perforce integration (`Project Settings ▸ Version Control`), the
server, user and workspace from those settings are passed to `p4`; otherwise `p4` uses its
usual configuration (`P4CONFIG` files, environment variables or `p4 set`). On macOS and
Linux, `/usr/local/bin/p4` and `/opt/homebrew/bin/p4` are tried too, since an editor
started from the Hub doesn't get your shell's `PATH`.

`CommandLineRunner.Run(fileName, arguments, timeoutMs)` is the runner both wrappers use,
for any other command line tool.

---

## Game Data window

`Tools ▸ The Ultimate Lazy Dev ▸ Game Data` shows the data of a data-driven game the way a
spreadsheet would: a tab per table, a row per entry, a cell per field. You say what is a
table in your code, and the window builds itself from that. There is no editor code to
write, and a new field shows up as a new column.

```csharp
using UltimateLazy.Tools.GameData;
using UnityEngine;

[CreateAssetMenu]
[GameDataTable("Enemies", GroupBy = nameof(kind))]
public class EnemyData : ScriptableObject
{
    public EnemyKind kind;
    [Min(1)] public int health = 10;
    [Min(0)] public float speed = 1f;
    [GameDataRequired] public ItemData drop;
}
```

Every `EnemyData` asset in the project is now a row of the **Enemies** tab.

### What can be a tab

| Put this | On | And you get |
| --- | --- | --- |
| `[GameDataTable("Enemies")]` | A ScriptableObject class | One row per asset of that class. |
| `[GameDataTable("Levels")]` | A list or array field of a ScriptableObject | One row per element of the list. |
| `[GameDataForm("Globals")]` | A ScriptableObject class | The asset shown as a form, for settings that exist once. |

`GameDataTable` options:

| Option | What it does |
| --- | --- |
| `Order` | Tabs are sorted by it, lowest first. |
| `GroupBy` | Name of a field. Rows with the same value are shown together under a heading. |
| `NameField` | For a list table: the text field that names the row. A field called `name`, `id` or `title` is used when you don't say. |

### Columns

Every field Unity saves becomes a column when its value fits in a cell: numbers, text,
toggles, enums, references to other assets, vectors, colors, curves and gradients. Lists
don't fit, so they are edited in a panel below the table when a single row is selected.

A `[Serializable]` struct or class of your own inside a row is split into its fields. They
become columns that share a heading above their own:

```csharp
[Serializable]
public struct Resistances
{
    [Range(0f, 1f)] public float fire;
    [Range(0f, 1f)] public float ice;
}

public class EnemyData : ScriptableObject
{
    public int health;
    public Resistances resistances;   // columns "Fire" and "Ice" under "Resistances"
}
```

| Attribute on a field | What it does |
| --- | --- |
| `[GameDataColumn(Title = "On", Width = 40, Order = 1)]` | Changes the heading, the width or the position of the column. On a nested struct, `Title` is the shared heading. |
| `[GameDataHide]` | Leaves the field out of the window. `[HideInInspector]` does the same. |
| Unity's `[Tooltip("...")]` | Says what the field is for. Shown when the pointer is on the heading, and below the table when one of its cells is clicked. |

### Finding what is wrong

The window checks the data as you edit. A row with a problem gets a warning or error
icon, the cell is tinted, the tab shows the icon too, and everything is listed at the
bottom. Click a line to jump to its row.

| Check | How to ask for it |
| --- | --- |
| A number is too low | Unity's `[Min(1)]` |
| A number is out of range | Unity's `[Range(1, 10)]` |
| A reference or a text is empty | `[GameDataRequired]` |
| Anything else | Implement `IGameDataValidated` |

```csharp
public class EnemyData : ScriptableObject, IGameDataValidated
{
    public float speed;

    public void Validate(GameDataIssues issues)
    {
        if (speed <= 0f)
        {
            issues.Warning("Speed is 0, so it never moves", nameof(speed));
        }
    }
}
```

`IGameDataValidated` works on an asset, on a list element, and on the asset that holds a
list table (for problems about the table as a whole, such as two rows with the same name).
For a field of a nested struct, name it by its path: `issues.Error("...", "resistances.fire")`.

The same checks can run from code, for example to stop a build while the data has errors:

```csharp
using UltimateLazy.Tools.Editor;

foreach (var problem in GameDataValidation.ValidateAll())
{
    Debug.LogWarning(problem, problem.Asset);
}

if (GameDataValidation.HasErrors()) { /* fail the build */ }
```

### Editing

- Type in any cell. Changes go through Unity's undo.
- **Add Row** creates a new asset next to the selected one, or a new element at the end
  of the list.
- Right-click a row to duplicate, rename, delete or find it in the Project window.
  Deleting an asset row moves the file to the system trash.
- Double-click a row to select its asset.

### Reading the table

- **Sort:** click a column's heading to sort the rows by it, and again for the other
  direction. Groups stay together; the rows move inside them. Right-click the header and
  pick **Clear Sorting** to go back to the table's own order.
- **Group:** the **Group** menu puts rows with the same value in a column together under
  a heading. It starts on the `GroupBy` from the code, and **None** shows a flat list.
- **Color Scale:** tints each number by where it sits among its column's values, lightest
  for the lowest and strongest for the highest, so the outliers stand out.
- **Search:** text found in a row's name keeps those rows. Otherwise, text found in a
  column's heading or tooltip keeps those columns, for every row.

### Working on one value

Click a cell and the panel below the table shows that value with more room: the field's
tooltip, its limits from `[Min]` and `[Range]`, a slider when it has a range, and `-` and
`+` buttons that move a number by the chosen **Step** without leaving the limits.

To try it with ready-made data, import the **Game Data** sample from the Package Manager.

---

## Build stamp

`BuildStamp` tells the running game where it came from, so a bug report, a debug overlay
or a log line can say exactly which version was being played.

```csharp
using UltimateLazy.Tools;

versionLabel.text = $"{Application.version} ({BuildStamp.Label})"; // 1.2.0 (1a2b3c4d)
```

| Member | Value |
| --- | --- |
| `BuildStamp.Commit` | Short hash of the Git commit, 8 characters. Empty when unknown. |
| `BuildStamp.Branch` | Branch the commit was on. |
| `BuildStamp.HasUncommittedChanges` | True when tracked files had changes that were not committed. |
| `BuildStamp.Label` | The commit ready to show: `1a2b3c4d`, or `1a2b3c4d+changes`. |
| `BuildStamp.BuildTimeUtc` | When the build was made. Null in the Editor. |
| `BuildStamp.IsKnown` | False outside a Git repository. |

There is nothing to set up. Right before every build the package writes the stamp to
`Assets/Resources/UltimateLazyBuildStamp.txt`, and right after the build it removes the
file again (and the `Resources` folder, when it had to create it), so the project is left
as it was. In the Editor the values are read from Git the first time you ask for one, and
again after a branch switch or a new commit.

To leave the build stamp out of a project, see [Turning a module off](#turning-a-module-off).

---

## Build script helpers

`BuildUtils` has the parts every build script ends up writing again. A build that a script
or a CI job starts from the command line looks like this:

```csharp
using UltimateLazy.Tools.Editor;
using UnityEditor;

public static class MyBuild
{
    // Unity -batchmode -projectPath . -executeMethod MyBuild.FromCommandLine -output Builds/Game.exe
    public static void FromCommandLine()
    {
        BuildUtils.RunAndExit(() =>
        {
            var output = BuildUtils.GetCommandLineArgument("output", "Builds/Game.exe");
            var report = BuildPipeline.BuildPlayer(
                BuildUtils.GetEnabledScenes(),
                output,
                EditorUserBuildSettings.activeBuildTarget,
                BuildOptions.None
            );

            if (!BuildUtils.Succeeded(report))
            {
                return false;
            }

            BuildUtils.ZipFolder("Builds", "Game.zip");
            BuildUtils.WriteChecksum("Game.zip"); // writes Game.zip.sha256
            return true;
        });
    }
}
```

| Method | What it does |
| --- | --- |
| `GetCommandLineArgument(name, default)` | Value of `-name value` or `-name=value`. |
| `HasCommandLineArgument(name)` | True when `-name` is on the command line. |
| `GetEnabledScenes()` | The scenes enabled in the build settings. |
| `Succeeded(report)` | True when a `BuildReport` finished without errors. |
| `RunAndExit(build)` | Runs the build and closes the Editor with exit code 0 on success, 1 on failure or exception. |
| `ZipFolder(folder, zipPath, shouldInclude)` | Zips a folder's contents; the optional filter leaves entries out. |
| `GetSha256(file)` / `WriteChecksum(file)` | The file's SHA-256, and a `.sha256` file next to it that `shasum -c` can check. |

---

## Safe Area

`SafeArea` keeps a UI rect inside the part of the screen that notches, rounded corners and
the home indicator leave free.

1. Add an empty child to a full-screen canvas and add **The Ultimate Lazy Dev ▸ Safe Area**
   to it.
2. Parent your controls to that child.
3. Leave full-screen backgrounds outside of it, so they still reach the edges of the
   screen.

Each edge can be turned off in the Inspector, for example to let a bottom bar run down to
the edge of the screen. The component also runs in the Editor, so the Device Simulator
shows the result. The anchors it sets are not saved with the scene.

---

## Claude skill

The package ships a [Claude Code](https://claude.com/claude-code) skill in
`Skills~/ultimate-lazy-utilities`. It tells a coding agent working in your project what is
already here: how to add a tab to the tools window, which Git and Perforce helpers exist,
and how the window title template works.

`Tools ▸ The Ultimate Lazy Dev ▸ Install Claude Skill` copies it to
`.claude/skills/ultimate-lazy-utilities` at the top of the Git repository (or next to
`Assets/` when the project is not in Git). Run it again after updating the package.

---

## 2D grayscale shaders

Sprite shaders that desaturate with an adjustable blend — good for disabled UI, locked
items, or a "paused" look without a full post-processing stack.

| Render pipeline | Shader | Material |
| --- | --- | --- |
| Built-in | `UltimateLazyDev/2D/BuiltIn/Grayscale2D` | `2D/Runtime/Materials/BuiltIn/Grayscale.mat` |
| URP | `UltimateLazyDev/2D/URP/Grayscale2D` | `2D/Runtime/Materials/URP/Grayscale.mat` |

| Property | Range | Description |
| --- | --- | --- |
| `_MainTex` | Texture | Sprite texture |
| `_Color` | Color | Tint, multiplied after desaturation |
| `_Intensity` | `0 – 1` | `0` = original colors, `1` = fully grayscale |

Animate `_Intensity` for a fade-to-gray:

```csharp
_renderer.material.SetFloat("_Intensity", Mathf.PingPong(Time.time, 1f));
```

Both variants respect sprite vertex colors and alpha blending. The runtime assembly is
`UltimateLazy.Tools.2D`.

### UI (uGUI)

The 2D shaders don't support UI masking, so a grayed `Image` inside a `ScrollRect` or `Mask` would draw outside it.
Use the UI variant for Canvas graphics instead. It's built like Unity's `UI/Default`: stencil masking, `RectMask2D`
clipping and alpha clip, and it works in both Built-in and URP.

| Shader | Material |
| --- | --- |
| `UltimateLazyDev/UI/Grayscale` | `2D/Runtime/Materials/UI/GrayscaleUI.mat` |

Assign the material to a graphic to gray it out (for example a locked button), and set it back to `null` to restore
the original colors:

```csharp
image.material = isLocked ? grayscaleMaterial : null;
```

---

## Package layout

```
.
├── 2D/
│   └── Runtime/
│       ├── Materials/{BuiltIn,URP}/Grayscale.mat
│       ├── Materials/UI/GrayscaleUI.mat
│       ├── Shaders/{BuiltIn,URP}/Grayscale2D.shader
│       ├── Shaders/UI/GrayscaleUI.shader
│       └── UltimateLazy.Tools.2D.asmdef
├── BuildStamp/
│   ├── Runtime/                 # BuildStamp
│   └── Editor/                  # Fills the stamp in the Editor and on every build
├── GameData/
│   ├── Runtime/                 # GameDataTable and the other attributes, IGameDataValidated
│   └── Editor/                  # Game Data window, validation
├── Editor/
│   ├── DynamicWindowEditor/     # IUltimateLazyToolWindowTab, window base, tree view
│   ├── About/                   # About tab
│   ├── AgentSkills/             # Claude skill installer
│   ├── Build/                   # BuildUtils
│   ├── EditorWindow/            # Editor Window Title Modifier, title template parser
│   ├── Git/                     # GitUtils, GitInfoEditor, GitLogFetcherEditor
│   ├── Linker/                  # LinkXmlConfig, LinkXmlEditor
│   ├── Perforce/                # PerforceUtils, PerforceInfoEditor
│   ├── Utils/                   # CommandLineRunner, EditorFocusWatcher
│   ├── MainWindow.cs
│   └── UltimateLazy.Tools.Editor.asmdef
├── UI/
│   └── Runtime/                 # SafeArea
├── Samples~/
│   ├── DynamicWindowEditor/     # Example tabs and windows
│   └── GameData/                # Example tables, a form and their assets
├── Skills~/
│   └── ultimate-lazy-utilities/ # Claude skill (SKILL.md)
├── CHANGELOG.md
├── LICENSE.md
└── package.json
```

| Assembly | Platforms | Namespace |
| --- | --- | --- |
| `UltimateLazy.Tools.Editor` | Editor only | `UltimateLazy.Tools.Editor` |
| `UltimateLazy.Tools.2D` | All | `UltimateLazy.Tools.2D` |
| `UltimateLazy.Tools.BuildStamp` | All | `UltimateLazy.Tools` |
| `UltimateLazy.Tools.BuildStamp.Editor` | Editor only | `UltimateLazy.Tools.Editor` |
| `UltimateLazy.Tools.UI` | All | `UltimateLazy.Tools.UI` |
| `UltimateLazy.Tools.GameData` | All | `UltimateLazy.Tools.GameData` |
| `UltimateLazy.Tools.GameData.Editor` | Editor only | `UltimateLazy.Tools.Editor` |

### Turning a module off

Each runtime feature lives in its own assembly, so a project only carries what it wants.
To leave one out, add its symbol to **Project Settings ▸ Player ▸ Scripting Define
Symbols**. The assembly is then not compiled at all, in the Editor or in builds.

| Symbol | Leaves out |
| --- | --- |
| `ULTIMATE_LAZY_NO_BUILD_STAMP` | `BuildStamp` and the build step that fills it. |
| `ULTIMATE_LAZY_NO_UI` | `SafeArea`. |
| `ULTIMATE_LAZY_NO_GAME_DATA` | The Game Data window and its attributes. |

---

## Menu reference

```
Tools/
└── The Ultimate Lazy Dev/
    ├── Ultimate Lazy Tools            opens the window
    ├── Game Data                      opens the Game Data window
    ├── ─────────
    ├── Editor Window Title Modifier   opens the window on that tab
    ├── Link XML Editor                opens the window on that tab
    ├── ─────────
    ├── Log Git Commits                runs right away
    ├── Install Claude Skill           runs right away
    ├── ─────────
    ├── About                          opens the window on the About tab
    └── Examples/                      only after importing the sample
```

Everything sits one level deep. To add your own entry in the same style, use
`MainWindow.MenuRoot` for the path, one of `MainWindow.TabMenuPriority` or
`MainWindow.ActionMenuPriority` for the group, and `MainWindow.Open("Tab Name")` to open
the window on a tab.

---

## Roadmap

- [x] Ship the `Samples~/DynamicWindowEditor` sample declared in `package.json`
- [ ] Grayscale variant for Sprite Renderer material property blocks (no material instancing)
- [ ] More runtime utilities (extension methods, singletons, object pooling)
- [x] A spreadsheet-style window for editing game data assets
- [ ] Game Data: CSV export and import, editing several rows at once
- [ ] Game Data: previews (charts for the selected row or column) and a sidebar for
      projects with many tables
- [x] Tagged releases so consumers can pin versions

## Contributing

Issues and pull requests are welcome. Please keep editor-only code inside `Editor/`,
match the existing formatting (CSharpier defaults), and prefix new shaders with
`UltimateLazyDev/`.

## License

[MIT](LICENSE.md).

## Credits

Built by [The Ultimate Lazy Dev](https://github.com/theultimatelazydev).
Window title tooling adapted from
[mob-sakai/MainWindowTitleModifierForUnity](https://github.com/mob-sakai/MainWindowTitleModifierForUnity).