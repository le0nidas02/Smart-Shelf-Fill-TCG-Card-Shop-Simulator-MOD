# Contributing

Thank you for your interest in Smart Shelf Fill. This guide explains how to set up the project, the rules the code follows,
and how to submit changes.

## Setup

1. Install the [.NET SDK 10](https://dotnet.microsoft.com/download) and Git.
2. Install TCG Card Shop Simulator with BepInEx 5 (needed to build the plugin, not for the tests).
3. Clone the repository and enable the repository hooks once:

   ```powershell
   git config core.hooksPath .githooks
   ```

4. Run `test.cmd` (tests only) or `build.cmd` (tests, then the plugin and its ZIP in `dist/`).
   If the game is not in the default Steam folder, build with `-p:GamePath="<game folder>"`.

## Code rules

- **Decisions belong in `SmartShelfFill.Core`** and come with tests in `SmartShelfFill.Tests`. The adapters in
  `SmartShelfFill/Game` only forward calls.
- **Use the game's methods** to change the world; only read fields. No Harmony patches.
- **Every game member** the plugin uses is listed in `GameApiRequirements` (public members) or `GameFields` (private fields),
  so the start-up self-test can detect game updates.
- **Safety rule L1:** check the effect of every game call; on failure stop immediately and never retry.
- **No game objects kept** beyond one action; everything long-lived has an upper bound; no mutable static fields in the core.
- **Settings** only through `SettingsCatalog`. Never rename a section or key after a release.
- **Texts:** player messages in `PlayerMessages` (English, one line); log messages and comments in English.
- **Style:** XML documentation on public types and non-obvious members, explaining *why*; no emojis in code or documentation.
- Reference requirement IDs from [docs/SPEC.md](docs/SPEC.md) in comments and test names where it helps.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and [docs/FEATURE-GUIDE.md](docs/FEATURE-GUIDE.md) for details.

## Repository hygiene

This is a public repository. Before every commit the hook `.githooks/pre-commit` checks the staged files and blocks the commit if it finds:

- private or generated files (local notes, logs, builds, metadata dumps, DLLs, ZIPs),
- paths into a Windows user profile or its application data folder, e-mail addresses, access tokens or private keys,
- any string listed in the untracked file `private-patterns.txt` (one per line, for example your PC name),
- emojis in code or documentation.

CI runs the same check over all tracked files. Please still review `git status` and `git diff --cached` before committing.
Never commit game files (DLLs, assets, save games) or code from other mods.

## Pull requests

1. Create a branch from `main`.
2. Keep changes focused; update tests, `CHANGELOG.md` (section "Unreleased") and the documentation.
3. Make sure `test.cmd` passes and, for gameplay changes, describe how you tested in game
   (vanilla shelves, modded shelves, content-mod products where relevant).
4. Open the pull request with a short description of what and why.

## Reporting bugs

Open an issue with the game version, the mod version, the list of installed mods, the steps to reproduce, and the mod's log
`BepInEx\SmartShelfFill\SmartShelfFill.log` (turn on **Debug Logging** first).
