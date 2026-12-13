# Changelog

## [0.2.0] - 2026-12-13

### Added

- Editor Window Title Modifier: `{gitCommit}` (short commit hash), `{p4Stream}` (Perforce
  stream) and `{productName}` tokens.
- Editor Window Title Modifier: instructions, a clickable list of every token and a live
  preview in the tab.
- A token with no value is now left out of the title together with the separator before
  it, so one template works in Git projects, Perforce projects and projects with neither.
- `PerforceUtils` and `PerforceInfoEditor`: current stream and arbitrary `p4` commands,
  with a timeout.
- `GitInfoEditor.GitCommitHash`, `IsGitRepository`, `Refresh()` and the `Changed` event.
- `GitUtils.TryRunGitCommand`, which reports whether the command succeeded.
- `CommandLineRunner`, the process runner behind the Git and Perforce helpers.
- A Claude skill in `Skills~/` and `Tools ▸ The Ultimate Lazy Dev ▸ Agent Skills ▸ Install
  Claude Skill` to copy it into a project.

### Changed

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

- `GitUtils.GetTrueBaseBranch` always returned null because of a malformed Git command, so
  `Git ▸ Log Commits` could never find the base branch.
- Git error messages no longer leak into the editor log.

## [0.1.1]

- Grayscale 2D shaders and materials for the Built-in and Universal render pipelines.
- `GitUtils`: commit hash, short commit hash and remote URL.
