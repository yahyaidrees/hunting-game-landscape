# Handoff: Farmer of the Jungle

Written 2026-12-14. State of `main`: commit 9102481, pushed to GitHub.

## Where things are

| What | Where |
|---|---|
| Revamp plan (full design, roadmap, gates) | [GamePlan/Hunting-Game-Relaunch-Plan.md](GamePlan/Hunting-Game-Relaunch-Plan.md) |
| Current phase plan and milestone status | [GamePlan/Phase2-Plan.md](GamePlan/Phase2-Plan.md) |
| Every decision taken | [DecisionsLog.md](DecisionsLog.md) |
| Old game (read-only, never modify) | `C:\Projects\huntinggame`, inventory in [OldProjectInventory.md](OldProjectInventory.md) |
| Asset licences | `Assets/_Game/Data/Credits/LicenceLog.csv` |

Unity 6000.3.26f1 (Unity 6.3 LTS), URP, Android.

## The revamp in short

The old hunting game is rebuilt as a new project on the same Play Store listing. The core is a tracking hunt on the player's own farm: a predator takes an animal, the player reads signs, follows and shoots. Around it come a farm home screen, economy, daily loop, store and ads. Revenue aim: half purchases, half ads. Quality comes before speed.

## Done

- **Phase 1, the hunt:** the Meadow region, first-person controls and touch HUD, tracking, wolf AI, shooting, kill camera, sound, night tutorial story and hunt 2, settings, quality tiers, analytics, store build pipeline with Play Asset Delivery. Latest build on Play that we have a record of: **105** (internal testing, 2026-12-10). Build **106** (2026-12-14, playtest, `Builds/Android/FarmerOfTheJungle-106.aab`) has M1 to M3 and is built but not uploaded.
- **Phase 2 M1:** save file, wallet, Boot and Farm scenes, old-player migration.
- **Phase 2 M2:** farm home screen, income, upgrades, field-journal UI kit.
- **Phase 2 M3:** hunt board, briefing, stars, hunter and farm level, hunts 3 to 5 (fox, jackal, grey wolf) with their openings and live-prey rescues.

M1 to M3 are checked **in the editor only**. None of it has run on a phone. The last test run (2026-12-14) had 36 of 36 edit-mode tests passing.

## Open bugs and loose ends

Cosmetic, seen while recording the hunt 5 cutscenes:
- The calf lying at the kill site sinks partly into the sloping ground.
- In the last shot, the calf's head overlaps its mother.

Project and release:
- Unity sometimes deletes the "PC" quality level and switches Unity Connect on by itself. Check `git status ProjectSettings/` at the start of a session and do not commit that drift.
- Before production: Crashlytics symbol upload (needs the Firebase CLI and a login) and the trader status declaration in Play Console.

Not yet done or not recorded:
- The owner has not reported on the new hunts 3 to 5.
- The Gate B playtest (on build 105) was not finished as of 2026-12-14 (owner). Releasing 106 on internal testing would replace 105 for those testers.
- Build 106 has its data in the install-time asset pack (105 had it in the base module); check on a phone that it starts and loads.
- The last version code used (106) is only in the uncommitted `ProjectSettings.asset`.
- M2 leftovers: 30 fps check of the farm on the A30s, sounds for collecting, building and raids, the buildings' upgrade looks.
- M3 leftover: hunts 3 to 5 played on a phone.

## Owner's environment changes

**No unfinished request is on record.** The suggestions announced on 2026-11-26 were given on 2026-11-27 (a farm look with natural fences and livestock) and built, and the flicker reported on 2026-12-01 was addressed. Add any new ones here:

- 

## Next step

1. Owner plays hunts 3 to 5 and lists changes; add any environment changes above.
2. Check M1 to M3 with build 106 on the A30s (the weakest phone), including frame rate with the new cutscenes and farm.
3. Start **M4, the daily loop**: daily missions and chest, login ladder, daily hunt, trail camera, the dog, workshop, notifications.

## Working notes

- **Scenes are generated.** Change the builder code, not the scene: `Game > Graybox > Build R01 Meadow Graybox`, then `Game > Farm > Build Farm Scene` (UI kit first, if it changed). After editing a builder, wait for Unity to recompile before running it.
- **Testing a later hunt's cutscenes:** clear `SaveGame.Data.story.openingsSeen` and the static `IntroCutscene.openingsPlayedThisRun`, then `SceneFlow.ToHunt("R01_Meadow_Graybox", "R01_H0x")`. Back up `save.json` before play tests.
- **Secrets** (signing keystore, `google-services.json`, API keys) stay out of the repo. Keys are Windows user environment variables.
- **Android builds** go through the `Game/Build` menu only, so the Unity MCP plugin is left out.
