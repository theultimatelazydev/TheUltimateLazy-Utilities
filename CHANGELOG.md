# Changelog

All notable changes to this package are documented in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses [Semantic Versioning](https://semver.org/).

## [0.6.1] - 2026-12-17

### Changed

- Editor Window Title Modifier: the default title now ends with the short commit hash,
  `{gitBranch} ({gitCommit})`. A title you saved yourself is not touched; **Reset to
  Default** gives the new one.

### Fixed

- Editor Window Title Modifier: brackets right around a token with no value are left out
  with it, so `{gitBranch} ({gitCommit})` no longer shows an empty `()` in a repository
  with no commits yet or in a project without Git.

## [0.6.0] - 2026-12-13

### Added

- Game Data: a `[Serializable]` struct or class inside a row is split into columns that
  share a heading, instead of being edited below the table. Its limits and
  `[GameDataRequired]` are checked like any other field.
- Game Data: click a column's heading to sort the rows by it. **Clear Sorting** in the
  header's right-click menu goes back to the table's order.
- Game Data: a **Group** menu to group the rows by any column, or by none.
- Game Data: **Color Scale** tints each number by where it sits among its column's values.
- Game Data: clicking a cell shows that value below the table, with the field's
  `[Tooltip]`, its limits, a slider when it has a `[Range]`, and `-` / `+` buttons with a
  step size. `[Tooltip]` is also shown on the column's heading.
- Game Data: the search also finds columns by heading or tooltip, and then shows only
  those columns.

### Changed

- Game Data: the search box, **Add Row** and the new view options are on a second toolbar
  row, so the tabs keep the first one.
- Game Data: clicking a cell selects its row, and clicking a problem also marks the cell
  it is about.
- Game Data: messages about a field of a nested struct name it with its heading
  ("Resistances › Fire is 2, outside 0 to 1").

## [0.5.0] - 2026-12-13

### Added

- **Game Data window** (`Tools ▸ The Ultimate Lazy Dev ▸ Game Data`): edits game data
  like a spreadsheet, with a tab per table, a row per entry and a cell per field. Tables
  are declared in code with `[GameDataTable]` on a ScriptableObject class (a row per
  asset) or on a list field (a row per element); `[GameDataForm]` shows an asset as a
  form. Columns are generated from the fields.
- Game Data validation: `[Min]`, `[Range]`, `[GameDataRequired]` and your own checks
  through `IGameDataValidated`, shown on the row, the cell and the tab, and listed at
  the bottom of the window. `GameDataValidation.ValidateAll()` runs the same checks from
  code.
- Game Data editing: undo, add, duplicate, rename and delete rows, grouping, search, and
  a panel for fields that don't fit in a cell.
- A **Game Data** sample with three tables, a form and their assets.
- The `ULTIMATE_LAZY_NO_GAME_DATA` scripting define symbol leaves the module out.

## [0.4.0] - 2026-12-13

### Added

- `BuildStamp`: tells the running game which Git commit and branch it was built from,
  whether there were uncommitted changes, and when it was built. The stamp is written
  into every build automatically and nothing is left behind in the project. In the
  Editor the values come straight from Git.
- `BuildUtils`: helpers for build scripts. Command line arguments, the enabled scenes,
  closing the Editor with the right exit code, zipping a folder and writing a SHA-256
  checksum file.
- `SafeArea`: a component that keeps a UI rect clear of notches, rounded corners and the
  home indicator, with a toggle per edge. Works with the Device Simulator.
- `GitUtils.HasUncommittedChanges()`.
- Runtime features now come in their own assemblies (`UltimateLazy.Tools.BuildStamp`,
  `UltimateLazy.Tools.UI`), and each can be left out of a project with a scripting define
  symbol: `ULTIMATE_LAZY_NO_BUILD_STAMP`, `ULTIMATE_LAZY_NO_UI`.

## [0.3.0] - 2026-12-13

### Added

- An **About** tab in the tools window: installed version, links to the readme, changelog,
  license and repository, and a list of everything the package includes with a button to
  open each tool, plus credits. Also at `Tools ▸ The Ultimate Lazy Dev ▸ About`.
- `MainWindow.Open(tabName)`: opens the tools window on a tab. Every menu item uses it.
- `UltimateLazyToolsWindowBase.DefaultTabName`: the tab a window shows when nothing is
  selected. The main tools window opens on About.
- Editor Window Title Modifier: `{gitCommit}` (short commit hash), `{p4Stream}` (Perforce
  stream) and `{productName}` tokens.
- Editor Window Title Modifier: instructions, a clickable list of every token and a live
  preview in the tab.
- Editor Window Title Modifier: a project can have its own title template, saved in the
  project's `UserSettings` folder, instead of the one shared by every project on the
  computer.
- A token with no value is now left out of the title together with the separator before
  it, so one template works in Git projects, Perforce projects and projects with neither.
- `PerforceUtils` and `PerforceInfoEditor`: current stream and arbitrary `p4` commands,
  with a timeout.
- `GitInfoEditor.GitCommitHash`, `IsGitRepository`, `Refresh()` and the `Changed` event.
- `GitUtils.TryRunGitCommand`, which reports whether the command succeeded.
- `CommandLineRunner`, the process runner behind the Git and Perforce helpers.
- A Claude skill in `Skills~/` and `Tools ▸ The Ultimate Lazy Dev ▸ Install Claude Skill`
  to copy it into a project.
- MIT license.

### Changed

- The `Tools ▸ The Ultimate Lazy Dev` menu is one level deep now, grouped by separators:
  the window, the tabs, the one-shot actions, About. The `Unity Editor`, `Linker`, `Git`
  and `Agent Skills` submenus are gone, and `Git ▸ Log Commits` is now `Log Git Commits`.
  The sample's entries moved from `Examples ▸ Dynamic Window Editor` to `Examples`.
- The tools window remembers the open tab across script reloads.
- `package.json` now has the repository, documentation, changelog and license links, which
  the Package Manager shows.
- Git info is read again whenever the editor regains focus, so the window title follows a
  branch switch or a new commit without a script reload.
- The window title is applied when Unity rebuilds it instead of on every editor update.
- `GitInfoEditor.GitBranch` is an empty string outside a Git repository (it used to be
  `"No Git repository"`).
- `GitInfoEditor` no longer logs the branch on every script reload, and
  `GitInfoEditor.GitBaseBranch` is worked out the first time it is read.
- The minimum Unity version is declared as 2021.2, which is what the code already needed
  (default interface members).

### Fixed

- `ChangeTab` did nothing in the sidebar layout, so the menu items that open a specific tab
  (Editor Window Title Modifier, Link XML Editor) opened the window without switching to it.
  Those two also opened it with the wrong window title.
- The Dynamic Window Editor sample declared in `package.json` was never shipped. It is now
  in `Samples~/` with its own editor-only assembly, so it imports from the Package Manager
  and does not break player builds.
- No more deprecation warnings for the tools window's tree view on Unity 6.2 and newer.
- `GitUtils.GetTrueBaseBranch` always returned null because of a malformed Git command, so
  `Log Git Commits` could never find the base branch.
- Git error messages no longer leak into the editor log.

## [0.2.0]

### Added
- `UltimateLazyDev/UI/Grayscale` shader and `GrayscaleUI` material: grayscale for uGUI graphics, with stencil masking,
  `RectMask2D` clipping and alpha clip, in Built-in and URP.

## [0.1.1]

### Added
- Grayscale 2D shaders and materials for Built-in and URP.
