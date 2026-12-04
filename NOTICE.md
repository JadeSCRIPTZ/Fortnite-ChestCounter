# Credits

This project is a hardened fork of **Fortnite Chest Counter** by LED-N
(https://github.com/LED-N/Fortnite-ChestCounter, MIT), first reviewed at commit `daba16d` (v1.3.0); version 1.4.0 (`1f38798`) merged in this fork's v1.6.0 after a second review.
Replay parsing comes from **FortniteReplayDecompressor** by Shiqan (https://github.com/Shiqan/FortniteReplayDecompressor, MIT),
see `lib/PATCHES.md` and `lib/LICENSE-FortniteReplayDecompressor`.

Not affiliated with, endorsed by or sponsored by Epic Games. Fortnite is a trademark of Epic Games, Inc.

## Changes compared with the original

1. `AppInfo.cs`: the repository is `JadeSCRIPTZ/Fortnite-ChestCounter`, so the exe never talks to the original author's repository.
2. `Models.cs`: update checking is **off by default** (no network access at all until you turn it on with `C`).
3. `Updater.cs`: fixed endpoint (the `CHESTCOUNTER_UPDATE_API` override is removed); the exe is accepted only from this
   repository's own `releases/download/` URL; an update with no SHA-256 digest is refused.
4. `.github/workflows/build.yml`: no third-party action (the GitHub CLI attaches the exe), read-only default permissions,
   SHA-256 of the exe printed in the run summary.
5. Original screenshots and translated READMEs removed (they pointed to the original release downloads).

## Additions (v1.4.0)

6. **Match detail**: the report shows, per match, the chests of you, your teammates and the other players seen in the replay
   (`PlayerChestStats`, `ReplayAnalyzer.BuildRoster`), plus your own chests with their contents. The original already recorded every
   player's chest searches but discarded all but the tracked player's. Your own count is built from the same data as before.
7. Team total in the matches table, in the console after each match and in `matches.csv` (`team_chests`, appended as the last column).
8. The report no longer reloads while a match detail is open; the open details survive the automatic reload.
9. `tests/SelfTest`, run by CI before each build.

## Additions (v1.5.0)

10. **Seasons** (`Seasons.cs`): the major game version of each replay is the season number (v21 = Chapter 3 Season 3, v42 = Chapter 7 Season 4).
11. **Loot rarity** (`Loot.cs`): rarity comes from the suffix of the item id (`_UC`, `_VR`...).
12. Report: by season, by mode, teammates, player search (data embedded in the page, searched in the browser), `players.csv`.
13. Per-version release notes with the SHA-256 of the exe; `CHANGELOG.md`.

## Merge of upstream 1.4.0 (this fork's v1.6.0)

14. Taken from LED-N 1.4.0 as is: HUD overlay, console (`ConsoleUi.cs`), tray icon (`Tray.cs`), "logbook" report design with the embedded
    Pirata One font (SIL OFL), team treasures, parser patches 12-15 of `lib/PATCHES.md`, analyzer changes up to version 15.
15. On top of it, from this fork: `PlayerChestStats`/`BuildRoster` (with the same "stale search" rule as the tracked player), match detail,
    seasons, modes, teammates, player search, loot rarity, `players.csv`; hardened updater and workflow; `tests/SelfTest`.
16. `release-notes/v<version>.md` replaces `RELEASE_NOTES.md`: it is built into the exe and is the text of the GitHub release.

## Merge of upstream 1.5.1 (this fork's v1.7.0)

17. Taken from LED-N 1.5.1 (`c4ca140`, 10 commits, reviewed): the window (`GuiWindow.cs`, `GuiServer.cs`, `GuiPage.cs`), chances and treasure collection
    (`TreasureCatalog.cs`, `TreasureImages.cs`, `content/content.json`, `assets/treasures/`), `GameModes.cs`, the new analyzer rules (analyzer version 17),
    teammates' chest counts (`MatchRecord.TeamChests`), the "logbook" report with chances, collection and paging.
18. Changed in this fork on top of it: `SafeLinks.cs` and the window's link/navigation handling, notice buttons without inline JavaScript, no network
    unless the update check is on, pictures built into the exe (`TreasureImages.EnsureBundled`), fixed `content.json` address, development hooks removed,
    uninstaller guard. `MatchRecord.SquadOpened` (you + your teammates) replaces this fork's former `TeamChests` total.
19. Contributors of the merged upstream code: koiseka, tbpg58 (LED-N repository).

20. Added by this fork (v1.8.0): eliminations and lobby from the replay (`ReplayAnalyzer.BuildEliminations`), Power Rankings from a local list
    (`PowerRankings.cs`), their sections in the report. Not part of the original.

The Fortnite-specific counting logic and the parser (`lib/`) are LED-N's and Shiqan's work.
