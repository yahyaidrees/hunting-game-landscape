# Handoff: Farmer of the Jungle

Updated 2026-12-24. State of `main`: everything up to the end of **M4** is committed and pushed (b055744): hunts 7 to 10 (58bb1cf), testing from any hunt, hunt 8's second chance, the tool tips and the board pins (7b8d996), the owner's reviews of hunts 8 to 10 with their openings staged anew (b361e39), and a natural walk for the fox, hunt 10's goats led home through the pen's gap and room for the farm animals (b055744). On 2026-12-24 the owner skipped build 107 and started **M5, store, purchases and ads**. Part 1, the **store**, is built and checked in the editor with a test shop; it was not committed when this was written (see `git log`). Google's payments wait for the owner to sign in to Unity Hub.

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

- **Phase 2 M4 (started 2026-12-15):** daily missions and the daily chest (committed 6664d53); the login ladder with its day-7 bolt-action rifle, the gun choice on the briefing and its own shot sound (committed 93fac0a); the daily hunt, a prowler at one of five pens tracked to where it lies up, with a weekly streak (committed ce20a3d); the trail camera, left at the kill site after a won hunt, with three night photos on the farm 4 hours later (committed 977a06f). The **hunting dog** (2026-12-16, committed): it arrives on day 1 and is named by the player, lives at a kennel on the farm, and on hunts points at the nearest unread sign from a dog button. The **workshop** (2026-12-16, committed 2026-12-26): it goes up on day 1 and opens on day 2; one craft at a time on timers, finished early for gems; it makes the 6x scope, the cage trap (halves a raid for 8 hours), the predator call (daily hunt) and the wind checker (a scent cone on the ground). The **materials row and the woodpile** (committed 005049b): wood, iron and leather now show under the coins and gems on the farm, and the log stack by the farmhouse gives 1 wood every 8 hours, up to 3, collected by tap. **Hunt 6 "The vixen"** (2026-12-16, committed): part 1 at dusk sets the cage trap and the trail camera on her path; 3 real hours later (or at once for gems, from the board) part 2 at first light follows her fresh trail past an old one to her bed, with the camera's night photo on the briefing. **Hunt 6 cutscenes** (2026-12-21, committed 5b8ab8a): the vixen's opening at dusk, the farmer setting the cage trap and strapping on the trail camera (that night: the flash and her photo), and the sprung trap at first light before part 2. The trap now stands outside the hen run. **Phone notifications** (2026-12-16, committed 5b8ab8a): a raid starting and the storage filling up, at most 2 a day, none at night, asked for by a farm card after the first win. The daily hunt, the trail camera, the dog, the workshop, the woodpile, hunt 6 with its cutscenes and notifications are not in any phone build yet. See Phase2-Plan, M4 status.

- **Hunts 7 to 10 (2026-12-21/22, committed 58bb1cf).** The owner asked for them and left the choices to the agent (DecisionsLog, 2026-12-21 and 2026-12-22). Each has a skippable opening with two voiced farmer lines, the hunt and three goals, and all four were played through in the editor. **Hunt 7, the pack at the paddock** (night): from a log watchtower over the paddock, three waves of wild dogs (Indian dholes, a new Meshy model) come down five lanes at the sheep; three breaches lose the night; the scarred leader comes last and cannot die yet, only be hit. The rifle has a lamp, and the dogs' eyes shine in it. **Hunt 8, the jackal's cache** (dusk): a jackal has buried a hen by the big rock; of three brush hides round the cache only the downwind one works (the wind is fixed; the wind checker is lent); the jackal comes back, stops to listen, then eats. **Hunt 9, the fox in the long grass** (day): the trail is lost in long grass in the north valley; from the hill the lent call brings the fox out (a third call and it leaves); a crosswind pushes the bullet on this hunt; the hen is carried home. **Hunt 10, the pack leader** (noon, Region 1's finale): the pack scatters the three goats into new woods south-east of the farm; the dog points to each, they follow the hunter home in a line while the pack's dogs shadow and rush them (a shot drives one off), then the leader is tracked to his den among the rocks. New goals: no breach, hit the leader, few misses, few calls, no goat reached. Hunt 10's trophy is not made.

- **Phase 2 M5, part 1: the store (2026-12-24).** A Store button and the starter pack's tag on the farm, the store screen with five tabs, gem prices, and payments through a test shop in the editor. The packs and prices are the agent's choices (DecisionsLog, 2026-12-24). See Phase2-Plan, M5 status.

M1 to M5 are checked **in the editor only** (M1 to M3 are in build 106, which the owner played on the A30s; nothing after it has run on a phone). The last test run (2026-12-24) had 135 of 135 edit-mode tests passing.

## Open bugs and loose ends

Cosmetic, seen while recording the hunt 5 cutscenes:
- The calf lying at the kill site sinks partly into the sloping ground.
- In the last shot, the calf's head overlaps its mother.

Project and release:
- Unity sometimes deletes the "PC" quality level and switches Unity Connect on by itself. Check `git status ProjectSettings/` at the start of a session and do not commit that drift.
- Before production: Crashlytics symbol upload (needs the Firebase CLI and a login) and the trader status declaration in Play Console.

Trail camera (2026-12-15), seen or untested:
- None of it has run on a phone. The photos are rendered on the spot (about 0.3 s in the editor); check the pause on the A30s.
- The placed sound (TL-02) has no beep: none of the three ElevenLabs takes had one, so take 2 (strap, buckle, latch) is used.
- The photo sky is dark grey, so tree outlines show; can be made fully black if the owner prefers.
- The camera label wrap and the album's back-arrow fix were rebuilt but not captured in play again.
- A won story hunt replay still pays in full every time (100 coins + 50 per goal, leather, XP). The owner has not asked to reduce it.

The dog (2026-12-16), seen or untested:
- None of it has run on a phone. Check the dog button's place against the move stick on a real screen, and the farm's frame rate with the dog walking.
- Its point is the Truebones "sense" clip: standing square with the nose raised into the air, not a classic pointer's pose. The owner may want a different look.
- The name field on the arrival panel has a greyish background (the kit's bar sprite); it could be made paper-coloured.
- A growl or sniff while it is catching up stops it for a moment, then it carries on.
- Not checked in play: the dog left behind by more than 60 m catching up out of sight. (A sign read during the point, and one read after the hunter walked up to it, were both counted.)

The workshop (2026-12-16), seen or untested:
- None of it has run on a phone. Check the second column of HUD buttons (call, wind checker) against the move stick on a real screen.
- From the farm camera the workshop stands half behind the farmhouse's right side; the owner may want it moved (`FarmSceneBuilder.WorkshopAt`).
- The cage trap is drawn 1.5 times life size on the farm. After collecting it the camera goes to it; during a raid a "Set the cage trap" strip over the raid alert sets it (2026-12-26, checked in play: the loss went from 32% to 16%).
- Seen in the 2026-12-26 farm captures, not investigated: fine white speckles on the house, the workshop and the cows after the camera zooms in. They were not in the 2026-12-16 captures and may come from the capture itself.
- The call was checked once, on a jackal lying up (it answered and stopped at 36 m). Not checked in play: a fox answering, the walk back to its bed, and the third call being ignored.
- The "workshop is ready" toast on day 2 was not seen: the dog's arrival panel opened first, and the toast waits for panels to close.
- The workshop opened from its tag in the test; a tap on the building itself (the ray pick) was not tried.
- Triangles: workshop 8,390, frame 6,588, cage trap 434.

The materials row and the woodpile (2026-12-16), seen or untested:
- None of it has run on a phone. The row sits under the coin and gem pills at the top right; check it on a narrow screen.
- Checked in play on a new player only: 1 wood ready, collected by its tag. Not tried: a full pile of 3, a tap on the logs themselves (the ray pick), and the clock moved back.
- The woodpile's tag sits near the Fences tag over the house; they do not overlap in the default camera view, but may when the camera is zoomed.
- Wood is now easy to get, so the workshop's wood costs (2 to 3 a craft) may need a second look once the owner has played with it.

Hunt 6 "The vixen" (2026-12-16), seen or untested:
- None of it has run on a phone. The photo is rendered when the camera is strapped on (about 0.3 s in the editor).
- The fine white speckles are also in the trail camera's night photos (on the farmhouse), so they are a real rendering issue, not only the captures. Not investigated.
- Hunt 6's cutscenes (2026-12-21) are an opening and the set-up scenes; the morning of part 2 starts on its sprung-trap scene.
- Not checked: whether the Meadow's grass and shrubs hide either bed from a crouching hunter; the vixen was visible from 23 m in a test view.
- Part 1 is not paid and gives no stars; leaving it before the camera is strapped on starts part 1 again next time.
- The vixen's bed is about 36 m north-east of the oak. A stalk from the south-west was checked only in a test view, not walked.

Phone notifications (2026-12-16), seen or untested:
- Nothing has run on a phone: Android's permission dialog, delivery at the planned times, the wolf icon in the status bar, rescheduling after a restart and `notify_opened` are all untested. In the editor nothing is sent; `[notify]` lines say what would be.
- The farm's gear button still says settings come later, so the "Farm alerts" switch is only in a hunt's Settings (pause menu or briefing), where it sits under Controls. The card's "Not now" toast says so.
- The card's close cross closes it without an answer; that still counts as one of its two asks.
- The plan's example "Your trail camera has new photos" is not sent: the owner chose raids and full storage only.
- The ask comes after the first win on any farm visit, not tied to the trail camera (the first-session script places the camera first; the camera sends nothing).
- Notification texts are English only for now; the channel name is set from the language at the first notification.
- Adding the package changed `Packages/manifest.json` and `packages-lock.json` (Mobile Notifications 2.5.0) and created `ProjectSettings/NotificationsSettings.asset`: these must be committed with it, unlike the usual drift in those files.

Hunts 7 to 10 (2026-12-21/22), seen or untested:
- The board's pins (2026-12-22) are spread apart by the board builder (`FarmSceneBuilder.Spread`, gap `HuntBoardPanel.PinGap`), so they sit near, not exactly on, their hunts' trails; the day's daily pin steps clear of them and of the farm at runtime. Small edges still touch (pin 4's badge on the "Your farm" label).
- Nothing has run on a phone. Hunt 7's night with the lamp, eye shine and up to eight dogs, and hunt 10's woods (29 more trees, 140 bushes), need a frame-rate check on the A30s.
- Hunt 7: the last change to the flock shot of its opening was re-recorded and is fine; the leader's "can't die yet" is by design (he is hunt 10's).
- The jackal's dig (2026-12-22, owner): Meshy has no dig clip for any four-legged animal, so `JackalDigClip` in `GrayboxR01Builder.Predators.cs` makes `Jackal_Dig.anim` from the idle's first frame (`PoseLoop`: each listed bone turned about its local x by a function of the loop phase; positive pitches down or swings a leg back). It is the "Dig" state on the jackal's controller. Hunts 4 and 8's openings play it, and `DigDirtAt` throws the dirt up and back behind the jackal. Hunt 8's dig site is under the run's **north** wire at (17, 16.45), clear of the hen house. Its old place at the west wire put the coop in every close shot. Reviewed from recorded frames in the editor.
- Hunt 8: tested with the right hide (clean kill, 3 stars) and both wrong hides (scented, escaped). The hides are Meshy models from a Codex picture. Since 2026-12-22 (owner): the first scenting is not the end. The jackal bolts, the farmer says it will circle back, and after 4 s the hunt is back at "Choose a hide" (that hide is no longer offered); a second scenting ends it as before. The lost "Don't let it see you" goal is the cost. Tested: wrong hide 1, then hide 0, clean kill with 2 stars.
- Hunt 9's long grass (2026-12-22, owner): the fox bolts when the hunter walks into the grass (`CallOut.grass`, the `LongGrassCover` box, 0.75 m in from its edge) or comes within 8 m. Before, anywhere within 30 m of the bed flushed it, and the last sign is 11 m from the bed. While bedded, it sees out at the grass's 25% (`AnimalSenses.SightScale`); before, it saw a hunter walking up to the edge from 16 m. Played on foot from the farm to the result (kill, 2 stars), with `FootWalk` in `.ai-game-dev/snippets`. It walks the player's own controller through navigation-mesh paths: `FootWalk.Go(new[]{x1,z1, x2,z2, ...})`, logging to the scratchpad's footwalk.txt.
- Tips (2026-12-22, owner): until the player has used the tool once in that hunt, the tutorial coach's banner and arrow point at the wind checker at hunt 8's cache ("Tap the wind checker to see where your scent goes", then "Pick the hide the smoke drifts toward") and at the call on hunt 9's hill ("Tap the call to bring the fox out"). Saved in `story.tipsDone`; "Skip tips" hides them for the hunt; a tip waits while a hunt message is on screen. Seen in the editor only.
- Hunt 9: the call spot is on the hill's brow (−27.1, 90.7); the fox's stops are 51 m and 37 m from it on open ground (`FoxGrassStops`). The fox is marked while it comes and looks, for its first two answers only (`CallOut.markedAnswers`). The "long shot" goal is 45 m. The bullet's wind drift is on for this hunt only (`WeaponController.WindDriftAt100m`, 1.1): about 7 cm at 40 m in this wind. Tested on foot in the editor; check on a phone that the fox reads at 51 m on a small screen.
- Hunt 10 was tested by moving the hunter in steps from code, not by walking with the stick: check the goats keeping up on a phone. Since 2026-12-23 the goats follow the navigation mesh round fences and trees and go into the pen by themselves, through the gap in its torn side (`Livestock.Led.cs`, `Escort.AtThePen`, the points under `EscortProps/PenWays`). The torn side's hanging rails have no colliders: `Livestock.Rim` keeps the goats' heads off them. A shot can hit a goat, with no effect. The leader's charge when wounded is untested; the wind at the den is random, so some tries start downwind. The den replaced the plan's stream crossing, because the Meadow has no stream yet.
- The openings of hunts 9 and 10 (2026-12-23, owner): `Fox_Trot.anim` and `Fox_Stalk.anim` are made by `GrayboxR01Builder.Gaits.cs` (states "Trot" and "Sneak", so `Fox.controller` has real changes). `BodyBend` (Game.Animals) is added to an animal with `Bend(animator)` for one opening and taken off at its end. `ShowSigns(false)` hides the hunt's clues and prints until the theft; `End()` always shows them again, also after Skip. `HideGoats()` keeps hunt 10's goats out of sight through its briefing, also after Skip or on "hunt again". Checked in the editor only; edit-mode tests 117/117 (2026-12-23). The fox's walk is `Fox_Amble` everywhere since 2026-12-23, and hunts 3 and 6 use the trot and the stalk too.
- Farm animals (2026-12-23): `Livestock` picks a spot with room for its body (`WayRoom`, `InSolid`, `StepBack`); its `body` size is measured by the builder. An opening that needs them in set places holds them with `Hold(...)` and lets them go with `ReleaseHerd()`; `MoveInto` puts a flock into a new area at once. The red fur sign (`FurAndTwig`, hunts 3 and 6) is a stretched ball and reads as an orange egg in close shots: a proper tuft is still to be made.
- New models and sounds (wild dog, watchtower, lantern, brush hide, wild dog sounds, 8 farmer lines) have their LicenceLog rows.

The store (2026-12-24), seen or untested:
- Nothing has run on a phone, and no real payment exists yet: `Shop.CreateBilling` gives the editor its test shop and phones none, so the store there says that buying with money is not open.
- **Google's payments need** Unity's In-App Purchasing package (`com.unity.purchasing`, 5.6.2 tried). Unity refuses to download it until the owner signs in to Unity Hub on this PC ("You are not signed in"). Do not work around it. The editor's own account state is no proof: it said "signed in" on 2026-12-24 while the download was still refused; a new sign-in in the Hub and a restart of Unity from the Hub should cure that. The adapter goes behind `IBilling`; the receipt check needs the app's licence key from Play Console (decision 4). `IBilling.Waiting` must name every payment still on its way at each connection.
- **From the owner for a real test purchase:** the products in Play Console under the ids in `StoreConfig` (`starter_pack`, `no_ads`, `gems_1` to `gems_5`), their prices, and licence-tester accounts.
- "No ads between hunts" is sold in the test shop, but there are no ads yet; it sets `entitlements.noAds`, which the interstitials must respect.
- The purchase sound (coins on a wooden counter, two takes) was measured, not listened to.
- On a 4:3 tablet the farm's long messages touch the Store button.
- The fine white speckles on the farm (see the workshop's list) still show in captures. This PC's graphics chip (Intel Iris Xe, Direct3D 11) shows such specks even with Unity's own shader, so look on a phone before searching for a bug.

Not yet done or not recorded:
- The owner has not reported on the new hunts 3 to 5.
- The Gate B playtest (on build 105) was not finished as of 2026-12-14 (owner). Releasing 106 on internal testing would replace 105 for those testers.
- Build 106 has its data in the install-time asset pack (105 had it in the base module); check on a phone that it starts and loads.
- The last version code used (106) is only in the uncommitted `ProjectSettings.asset`.
- M2 leftovers: 30 fps check of the farm on the A30s, sounds for collecting, building and raids, the buildings' upgrade looks.
- M3 leftover: hunts 3 to 5 played on a phone.

## Owner's environment changes

**No unfinished request is on record.** The suggestions announced on 2026-11-26 were given on 2026-11-27 (a farm look with natural fences and livestock) and built, and the flicker reported on 2026-12-01 was addressed. Add any new ones here:

- **Owner's review of build 106 (2026-12-14), in progress.** The owner played all five hunts on the A30s (runs fine) and is listing changes hunt by hunt. Done: (1) the farmer's 35 lines remade in the ElevenLabs library voice "David - Gruff Cowboy" (owner's pick; Bill sounded robotic); (2) the raid's wolf panting replaced (the old one rang hollow). Not yet in a phone build.
- **The owner's 15-point list (2026-12-14): done and checked in play mode, committed (6de91b7), not in a phone build.** Hunt 4's "fox" is the jackal and the lamb; hunt 5's "cow" is the calf. Summary in DecisionsLog (2026-12-14, "The owner's 15 changes"). Meadow rebuilt; edit-mode tests 37/37. Since the first pass: the tutorial goat stays on its side on the table into its treatment (`HuntSession.AfterRescue` no longer re-places an animal after a played cutscene; a skipped rescue lays it there, `LayKidOnTable`), and it gets up once the farmer has stepped to the opening's post (he hid it); hunt 5's get-up camera checks back faces and the lens (`ClearShot`, 7 places); the pond bank is dark mud fading to olive; the fox's and the jackal's digs are soft dug-earth decals with clod heaps (`DugEarth`, `SoilHeap`, M_Farm_DugEarth, M_Farm_LooseSoil). Other growl takes: `SourceAssets/Generated/Audio/Animals/Wolf/WOLF_GrowlLow_take2_alt.mp3`, `_take3_alt.mp3`. Next: the owner's go-ahead for build 107.
  - Noticed, not on the list: at the hunt 5 kill site the trampled-ground patch has a saw-toothed hard edge.
- **The owner's second list (2026-12-15): done and checked in play mode, committed (6de91b7), not in a phone build.** The tutorial goat gets up onto its feet, then the farmer lifts it from its left flank, with no turn (a new camera across the goat); hunt 4's opening is at dawn like the hunt (texts and the vow line changed to "this morning"/"first light"; `VO_Farmer_JackalVow.mp3` remade, licence row updated); the calf rope is orange; the vaccine syringe is ×1.3, he kneels at the calf's neck and the needle tip sits on its skin (probe `.ai-game-dev/snippets/SyringeProbe.cs`), with a close shot. Summary in DecisionsLog (2026-12-15). Meadow and Farm rebuilt; edit-mode tests 37/37. Next: the owner's go-ahead for build 107.
- 

## Next step

1. Go on with **M5** (Phase2-Plan, M5 status). The store is built; next, each on its own: Google's payments (once the owner is signed in to Unity Hub), rewarded ads and interstitials (a test ad in the editor first; AppLovin MAX needs the owner's SDK key as a Windows user variable), the consent form with the privacy policy and Data safety drafts, and the hunter pass with one placeholder season. Then M6.
2. A phone build (107) when the owner asks for one: they skipped it on 2026-12-24. It would be the first with anything from M4 and M5; check it on the A30s, frame rate included.
3. Region 1's ten hunts are in the game plan, section 16 (agreed 2026-12-15); hunts 7 to 10, planned for Phase 3, were built early on the owner's word.

## Working notes

- **Scenes are generated.** Change the builder code, not the scene: `Game > Graybox > Build R01 Meadow Graybox`, then `Game > Farm > Build Farm Scene` (UI kit first, if it changed). After editing a builder, wait for Unity to recompile before running it.
- **Testing a later hunt's cutscenes:** clear `SaveGame.Data.story.openingsSeen` and the static `IntroCutscene.openingsPlayedThisRun`, then `SceneFlow.ToHunt("R01_Meadow_Graybox", "R01_H0x")`. Back up `save.json` before play tests.
- **Secrets** (signing keystore, `google-services.json`, API keys) stay out of the repo. Keys are Windows user environment variables.
- **Play mode that does not move:** if `Time.frameCount` stays put, check `EditorApplication.isPaused`. The console's Error Pause stops play on any logged error, including a failed MCP snippet. Set `Application.runInBackground = true` so play keeps running while Unity is not in focus. `EditorApplication.Step()` moves play by one frame.
- **Testing the daily loop:** `Daily.ClockOverride = () => DateTime.Now.AddDays(1); Daily.Refresh();` moves to the next day. `Daily.Count(MissionKind.X, n)` adds progress.
- **Testing the login ladder:** the same clock override; the ladder starts on the first farm visit, so day 1 is ready at `AddDays(1)`. The panel's Take button is `LoginPanel.takeButton`. The farm panels fade in on real time: unpause play (`EditorApplication.Step()` leaves it paused) before capturing.
- **Testing the trail camera:** win a hunt (`StoryTest.Kill()`, then `StoryTest.GoTask()` through a rescue), press the result card's camera tab, then on the farm set `TrailCam.ClockOverride` to 4 hours ahead (reset it to null afterwards). `.ai-game-dev/snippets/CamProbe.cs` takes photos at any kill site without winning (in a loaded hunt). The photos are files in `persistentDataPath/TrailCam`: delete the test ones when the save is restored.
- **Testing the daily hunt:** from the farm, `SceneFlow.ToHunt("R01_Meadow_Graybox", "R01_DAILY")` (or the board's daily pin); `Daily.ClockOverride` picks the day. Play mode often does not tick while a csharp-exec snippet waits: drive it with `EditorApplication.Step()` in an await loop. `HuntSession.Active.DailyPlan` gives the day's predator, pen, route and signs.
- **Testing the dog:** its save is `Dog.Data` (a non-public static property, reached by reflection). For the arrival, set `firstDay` to yesterday's key and reload the Farm. To start with it already there, set `arrived = true` and a name, then reload the Farm or load a hunt. `FarmHomeView.OnDogTapped(farmDog)` (non-public) is the tap; `HuntDog.Active.Seek()` is the dog button. Its point lasts 25 s and its button rests 20 s, so check the point inside one snippet. Restore `save.json` afterwards.
- **Testing the workshop:** set `SaveGame.Data.workshop.firstDay` to yesterday's key (`DailyRules.DayKey(DateTime.Now.AddDays(-1))`) and reload the Farm for the building day; `Daily.ClockOverride` a day ahead and reload for the opening. Its panel is `WorkshopPanel` (Make is each `WorkshopRow`'s "Make" button; the bench's buttons are `Card/Body/Bench/Finish` and `Collect`). The tags are `WorkshopTag` and `TrapTag` under the farm canvas's Markers. On a hunt, `HuntTools.Active.Call()` and `.Puff()` are the two buttons; give stock with `WorkshopRules.AddStock(SaveGame.Data.workshop, id, n)` and the scope with `SaveGame.Data.Grant("scope_6x")` before loading the hunt. Restore `save.json` afterwards.
- **Testing hunt 6:** part 1 runs when `SaveGame.Data.surveys` has no `R01_H06` entry (`StoryTest.ToHunt("R01_H06", false)`). For part 2 set `HuntSurveys.ClockOverride` to 3 hours ahead (in play, before loading the hunt; it resets on entering play), or rush from the board. Its signs can be read from code with `TrackingSystem.Discover(clue)`; `StoryTest.GoTask()` walks to the trap and camera spots. The photo is `persistentDataPath/TrailCam/survey_R01_H06_*.jpg`: delete it with the test save.
- **Starting from any story hunt** (2026-12-22): in the editor, `Game > Save > Open Hunts Up To > Hunt N` marks hunts 1 to N-1 as won in the editor's save (nothing paid, no stars; `Start As New Player` undoes it). In the editor, development builds and the playtest upload (`GAME_PLAYTEST`), a locked hunt's card on the board has a grey "Test: open it" button that does the same on the phone (analytics `board_test_open`); store releases never show it. Both use `HuntCatalog.OpenUpTo`.
- **Seeing the tips again:** clear `SaveGame.Data.story.tipsDone` (keys `wind_checker`, `predator_call`).
- **Testing hunts 7 to 10:** `StoryTest.ToHunt("R01_H07".."R01_H10", opening)`, then `HuntSession.Active.BeginHunt()`. The probes in `.ai-game-dev/snippets` (not in git) move things on: `PackProbe` (hunt 7: waves, `ShootAt(name, lead)`), `CacheProbe` (hunt 8: the hides), `GrassProbe` (hunt 9: the call spot and the fox), `EscortProbe` (hunt 10: `SendDog`, `GoGoat(i)`, `StepHome`, `State`). Each mode is a `HuntMode` component on the hunt's setup (`WatchPost`, `Stakeout`, `CallOut`, `Escort`). Restore `save.json` afterwards.
- **Checking a cutscene for actors in walls and fences:** `.ai-game-dev/snippets/CutFilm.cs`: `CutFilm.Go(prefix, every, from, to)` just before `StoryTest.ToHunt(id, true)` films the opening at a fixed 30 steps a second into the scratchpad's `film` folder and logs in `<prefix>.txt` each solid collider an actor's body is inside. `OpeningSweep.Go(tag, every, ids)` does a list of hunts. `PathCheck.Run(...)` (Edit mode) measures a planned path's clearance before filming. Expected contacts: hunt 2's wolf jumping the paddock fence (and its farmer crossing the fence off camera), and the predators in the hole under the fence or wire in hunts 3, 4 and 6.
- **Recording a cutscene:** `.ai-game-dev/snippets/CutRecorder.cs`. `CutRecorder.Start(prefix, interval, max)` saves a frame of the story camera, subtitles and captions included, every `interval` seconds into the scratchpad's `cuts` folder, while a cutscene plays. It survives scene loads, so start it just before `SceneFlow.ToHunt`. For hunt 6's set-up scenes, jump part 1 to its stage (the session's non-public `Enter(HuntStage.SetTrap)` or `SetCamera`), then `StoryTest.GoTask(0.3f)`. For part 2's morning, move the survey's `setUtc` back 4 hours and reload. The hunt 6 openings are seen per part: `R01_H06_set` and `R01_H06` in `openingsSeen`.
- **Shots round the hen run:** the run is west of the trap, the house close east, and the field walls north. The open ground is the strip north of the trap and the gap south of it. The oak's trunk flares wide at its foot: cameras close to the trail camera end up inside it, and the bark vanishes (backface culling). Film the camera from about 2 m out in front with a long lens.
- **Testing the store:** play from Boot; the editor's test shop answers after about a second and takes no money. `Game > Store > Next Test Purchase` picks how the next purchase ends (pays, cancelled, waits, fails, no connection), `Let Waiting Payments Through` completes the waiting ones, `Offer The Starter Pack Now` starts its 48 hours in the editor's save, `Forget Purchases` starts over. `Shop.ClockOverride` (Unix seconds) moves the offer's clock. `.ai-game-dev/snippets/StoreProbe.cs`: `Tap("StorePanel/Card/Body/TabGems")` taps through the real UI and says what covers a button, `State()` lists what the save and the shop hold, `Overflow("StorePanel")` finds texts too big for their box. `FarmCapture.Shot(name, 1440, 1080)` shows a tablet. Restore `save.json` afterwards.
- **Testing notifications:** they need a won hunt (`huntsDone` not empty) and the switch off (`GameSettings.Notifications`, a PlayerPrefs value: set it back to false after a test). The card opens 3 s into a farm visit. `PhoneNotifications.Away()` plans as if leaving and `LastPlan` lists it; `PhoneNotifications.ClockOverride` moves its clock; `Back()` is coming back. Restore `save.json` afterwards (`notify` holds the asks).
- **Testing the woodpile:** its tag is `WoodpileTag` under the farm canvas's Markers; `GameObject.Find("WoodpileTag").GetComponent<Button>().onClick.Invoke()` collects. Move `SaveGame.Data.farm.woodFromUtc` back by hours to fill it. Set wallet amounts with `Wallet.Add`: writing `SaveGame.Data.wallet` directly does not update the materials row until the farm reloads.
- **The bolt-action rifle's model** comes from `Tools/Blender/build_bolt_rifle.py` (Blender 4.5, `-b --factory-startup --python`), which needs the Sketchfab download in `SourceAssets/Downloads/Sketchfab/BoltRifle/` (not in git, 324 MB; uid 09c6c23bde8547b1880d76d6b95cd481). It writes the skeleton and meshes only, never clips: Blender's FBX round trip spoils the rifle's clips. `GrayboxR01Builder.BoltRifle` puts the meshes on the hunting rifle's own rig, working each bone's bind pose out again from the old gun's.
- **Firebase is off in the editor** (2026-12-26): its desktop library sent nothing and its Remote Config fetch failed ("fetching failure: http code 0"). Events still print as `[analytics]` lines; tuning uses the values in code. The scripting define `GAME_FIREBASE_IN_EDITOR` turns it back on. Phones are unchanged.
- **A ScriptableObject's class needs its own file of the same name**, or its asset is saved with no script and never loads (`ProgressionConfig` was inside `Progression.cs` until 2026-12-26 and ran on its code defaults; its asset had the same values).
- **Android builds** go through the `Game/Build` menu only, so the Unity MCP plugin is left out.
