# CLAUDE.md

Instructions for Claude when working on this repository. A new chat has no memory of earlier chats, so everything needed
to continue lives here and in the files it points to. Keep this file up to date at the end of every session.

Machine-specific details (folder paths, installed mod manager, log locations on the developer's PC) and the development
history are kept in **`CLAUDE.local.md`** and **`docs/SESSION-LOG.md`**. Both are private and never committed.

## Project

**Smart Shelf Fill** is a BepInEx 5 mod for TCG Card Shop Simulator (game 1.07), published on Nexus Mods.

- **Fill key (F6)** on a sales slot fills it with its labelled product from delivery boxes lying around; on a storage slot it stores matching full boxes.
- **Restock all (F7)** fills all sales slots, then all storage slots, one slot per frame.
- **Restock At End Of Day** (setting, off by default) runs Restock all when the player ends the day.
- Everything goes through the game's own methods; no Harmony patches. Settings appear in the F1 menu and the ShopOS tablet.

## Quick start for a new chat

1. Read this file, then `CLAUDE.local.md` (paths) and `docs/FEATURE-GUIDE.md` (where things go, checklist).
2. Search the larger documents instead of reading them in full: `docs/SPEC.md` (requirements and IDs),
   `docs/ARCHITECTURE.md` (design), `docs/GAME-API.md` (game members, verified behaviour),
   `docs/SESSION-LOG.md` (private history; the next steps are at the end).
3. Answer the user in **German**. Everything in the repository (code, comments, logs, docs) is **English**, without emojis.

### Working with the user's PC (cloud session linked through the Claude desktop app)

- Request access to the project folder and the game folder (paths in `CLAUDE.local.md`) once, together.
- Stage the files needed in **one** `device_stage_files` call (max. 50 files): the code of `SmartShelfFill.Core`,
  `SmartShelfFill`, `SmartShelfFill.Tests`, the docs, `tools/*.py`, and for game questions the local metadata dump in
  `reference/` and the game's `Assembly-CSharp.dll`. Skip `bin/`, `obj/`, `dist/`, `media/`, `logs/`.
- Work in `/mnt/user-data/outputs/<project>/`; only files from there can be written back.
- Before overwriting a file on the PC, stage it and compare it with the working copy (only intended changes?), then commit
  with `expectedMtimeMs`. Afterwards stage it again and verify that the new version arrived.
- The sandbox may have no .NET SDK. Then read every diff carefully (usings, braces, names, signatures against the metadata dump);
  the user runs `build.cmd` and reports failing tests.
- When translating or refactoring, compare the code before and after with comments and string literals stripped, to prove
  that only comments and texts changed.

## Repository layout

```
SmartShelfFill.Core/     pure logic, no Unity (netstandard2.1), fully tested
  Model/ Ports/ Rules/ Actions/ Settings/ Text/ Diagnostics/
SmartShelfFill/          the BepInEx plugin; compiles the core as source into one DLL
  Plugin.cs              start-up, settings, per-frame loop, day-end check
  F6Runner.cs            one fill action: guard, target, ShelfAction, log, hint
  RestockAllRunner.cs    Restock all (key and end of day), one step per frame
  Game/                  adapters: GameSlot, GameBox, GameEmptyBoxBin, GameWorld, GameHints,
                         GameFields (all private fields), GameApiRequirements (all public members)
  Logging/ModLog.cs      BepInEx log plus the mod's own file
SmartShelfFill.Tests/    xUnit tests with fakes (Fakes/Fakes.cs)
docs/                    SPEC, ARCHITECTURE, FEATURE-GUIDE, GAME-API (public); SESSION-LOG, NEXUS-PAGE (private)
tools/                   dnmeta.py (metadata dump), ildump.py (IL reader, --callers)
media/nexus/             screenshots for Nexus and the README
.githooks/pre-commit     hygiene check for the public repository (also run by CI)
.github/workflows/ci.yml build, tests and hygiene check on every push and pull request
build.cmd / test.cmd     build (tests first) / tests only
```

## Rules

1. **Call game methods, never write game fields.** Read fields only. This keeps saves, statistics and other mods consistent.
2. **No Harmony patches.** Detect events by polling cheap state in `Update`.
3. **No third-party code** (no copying from other mods or GPL repositories). Learn from them, do not copy.
4. **Decisions in the core with tests**; `SmartShelfFill/Game` only forwards. Private fields only through `GameFields`;
   every public game member listed in `GameApiRequirements` (start-up self-test).
5. **Safety rule L1:** check the effect of every game call; on failure stop immediately, never retry; hard limits.
6. **Memory:** no mutable static fields in the core; never keep game objects beyond one action; everything long-lived is bounded.
7. **Singletons:** never call `CSingleton<T>.Instance` blindly; it creates an object. Use `InstanceExist()` first, or
   `FindFirstObjectByType<T>()`. `InteractionPlayerController.m_Instance` is never set by the game.
8. **Errors:** every entry point (key, frame step, day end) is wrapped in try/catch and produces an `ErrorReport`.
9. **Check the IL before relying on an assumption** about the game (`tools/ildump.py`). Do not replace a working approach
   without an in-game check, and do not make a rule stricter than the game without a reason in the SPEC.
10. **Settings only through `SettingsCatalog`.** Never rename a section or key after a release. English description,
    at most 150 characters. No setting that does nothing yet.
11. **Texts:** player messages in `PlayerMessages` (English, one line of about 58 characters, says why).
12. **Keys:** do not reuse keys of the game (F1, F5, F9) or of common mods. Ours: F6 (fill), F7 (Restock all).
13. **Releases:** keep `PluginVersion` (Plugin.cs) and `<Version>` (csproj) equal; update `CHANGELOG.md`.
    The GUID `leonp.tcgshop.smartshelffill` and the DLL name never change (published).
14. **Always test with modded shelves and content-mod products** in game (SPEC T15, T16).
15. **After a game update:** regenerate the metadata dump with `tools/dnmeta.py`, compare with `docs/GAME-API.md`, update the
    tested hash in `Plugin.cs`.
16. **Public repository; check before EVERY commit:** no paths into a Windows user profile, no PC name, no e-mail, nothing from the
    user's private life (for example times of day), no game DLLs, logs, saves or dumps. Machine-specific notes only in
    `CLAUDE.local.md`, history only in `docs/SESSION-LOG.md`. The hook `.githooks/pre-commit` and CI enforce this; still review
    `git status` and `git diff --cached`. Author name in the repository: **Dementedshatter**.
17. **End of every session:** update `docs/SESSION-LOG.md` (private), the status below, the SPEC, and `docs/FEATURE-GUIDE.md`
    when new extension points or game members appear.

## Status

- 1.0.0: released on Nexus Mods (fill key, Restock all, settings pages, clear hints).
- 1.1.0: Restock At End Of Day; logs, comments and documentation in English; public repository with CI.
  Next steps and open items are listed at the end of `docs/SESSION-LOG.md`.
- Planned: milestone M5, boxes from storage shelves as a source for sales slots (SPEC S7, S15).
