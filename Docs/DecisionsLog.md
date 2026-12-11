# Decisions log

Every owner decision from section 21 of the game plan, with the date it was made. Until the owner answers, the agent uses the default. Status is **Default** (not yet answered) or **Decided**.

## Decided

| Date | # | Decision | Answer |
|---|---|---|---|
| 2026-11-19 | — | Old project render pipeline | Built-in. Old materials are converted to URP during the quality gate |
| 2026-11-19 | — | How old assets come in | Through the staging folder `Assets/_Incoming/OldGame/`. No old scripts are copied |
| 2026-11-19 | — | Where Phase 1 starts | Hunt-first graybox in the Meadow region. Final art comes after the hunt is fun |
| 2026-11-19 | — | Asset delivery | Play Asset Delivery through Addressables for Android: base about 150 MB, Region 2 fast-follow, later content on-demand. Plan section 17 updated |
| 2026-11-26 | 9 | Existing Firebase project | Reuse the old game's Firebase project (its google-services.json, kept out of Git). The new build uses Firebase 14.2.0 with Analytics, Crashlytics and Remote Config. GameAnalytics from the old game is not carried over. Google Play Games is still open |
| 2026-11-19 | 19★ | Meshy plan | Paid plan: private licence, no credit needed. Check the live terms on the first generation day and note the plan name in the licence log rows |
| 2026-11-19 | — | Staging in Git | `Assets/_Incoming/` and `SourceAssets/OldGame/` stay local only (6.6 GB of old assets); only gate-passed assets are committed |
| 2026-11-20 | — | Old environments (Alpine, Savanna, Snow) | Accepted as the starting base after the URP port, though they don't match the Built-in look. They'll be expanded (farm elements, more ground as the player walks) or replaced later if needed. Likely cause of the look difference: this project is Linear colour space, while the old art was baked for the old project's (probably Gamma) colour space. Regrade the materials when the look is worked on |
| 2026-11-19 | — | Unity version | 6000.3.26f1 (Unity 6.3 LTS), URP 17.3. Stay on this LTS line |
| 2026-11-24 | 6★ | Old project | `C:\Projects\huntinggame`, inventoried read-only in `Docs/OldProjectInventory.md`. App ID `com.MetaphaseGames.PredatorHunting`, version code 99: the relaunch keeps the app ID and signing key and ships version code 100 or higher. Play Console test track access still to confirm |
| 2026-11-24 | — | Meadow time of day and look | A clear, bright morning (reads well through the scope) with a little mist only in far valleys, rather than the plan's dawn. The owner's reference video is used for general qualities only (clean light, contrast, rich greens, detail), not copied. Step A done (light, shadows, colour grade); B (ground), C (plants, rocks, trees) and D (distance, mood) follow, guided by the owner's style images |
| 2026-11-24 | 8 | Old purchases | Unknown whether anyone bought `removeads` / `unlockall`. Default kept: all restored. The new store (Phase 2) restores Play purchases for both product IDs and also honours the old `ShowAds = 0` / `BuyEverything = 1` PlayerPrefs flags |
| 2026-11-24 | 2 | Old monetisation | AppLovin MAX with the AdMob adapter; products `removeads` and `unlockall` (not sold by the current code). Old players' `ShowAds` / `BuyEverything` flags must be honoured |
| 2026-11-24 | 7★ | Old animal licences | The old game had no wolf. Its animals are the Truebones "Z-OO" pack, licensed from Truebones on Gumroad (https://truebones.gumroad.com/l/skZMC), already in staging; the wolf and the HQ FPS Weapons pack are owner Asset Store licences. Dinosaur folders (one named "PrimalCarnage") are not carried over |
| 2026-12-01 | — | Low graphics tier on weak phones | Render scale 0.85, no post-processing (light and saturation lifted instead), no MSAA, decals drawn as ground meshes. The owner compared 0.6, 0.7, 0.85 and 1.0 on the Galaxy A30s and chose 0.85 |
| 2026-12-01 | — | Relaunch version name | 3.0.0 (the live game is 2.0); store builds ship 32- and 64-bit ARM with native debug symbols |
| 2026-12-02 | — | First playtest result (Gate B) | Not passed: 4 of 6 testers did not know what to do, clues were hard to see, the wolf fled. Most would play again. Fix the first hunt, then playtest again with new people |
| 2026-12-02 | — | The first hunt is the tutorial | The goat pen becomes a guided tutorial hunt (plan section 10: inspect, follow one track, one shot): marker to the next sign, controls shown step by step, a calmer wolf, a short visible trail. The harder version moves to a later story hunt |
| 2026-12-02 | — | Intro cutscene (owner's idea) | Before the tutorial: night at the farm, a wolf breaks into the goat pen and takes a young goat, the farmer takes his rifle and goes after it. Filmed with the farmer seen on screen (a farmer character model is needed) |
| 2026-12-02 | — | Speaker portraits | The mentor's portrait beside his lines and the farmer's beside the farmer's own lines |
| 2026-12-10 | 18 | AI sound tool | ElevenLabs on the owner's paid subscription (sound effects and text to speech). The farmer's voice is the premade voice "Bill" (Eleven v3). Every clip gets a licence log row |
| 2026-12-10 | — | Phase 2 plan | `Docs/GamePlan/Phase2-Plan.md`: milestones M1 to M6 toward Gate C. Phase 2 starts after Gate B passes; Gate B fixes come first. The owner accepted all ten recommendations below |
| 2026-12-10 | — | Farm home screen | Its own light Farm scene, built from the existing farm pieces |
| 2026-12-10 | — | Day 3 and Region 2 at Gate C | Gate C checks day 3's systems (starter pack expiry, first legend clue teaser) with Region 2 shown as "coming next"; the pine forest is built in Phase 3 |
| 2026-12-10 | — | The hunting dog in Phase 2 | Arrives on day 1 and lives on the farm (kennel, name, walk and rest), and comes on hunts with one skill: it stops and points toward the nearest sign. Scent tracking comes in Phase 3 |
| 2026-12-10 | — | Purchase receipt checks | On the phone (Google's signed receipt) for now; a server check (Firebase Cloud Functions) before the soft launch |
| 2026-12-10 | — | Store prices | Starter pack at the lowest regional tier (about $0.99–1.99), no-interstitial pack about $2.99, five gem packs from $0.99 to $19.99 with a clearly best-value tier. Final prices are set in Play Console |
| 2026-12-10 | — | Hunter pass in Phase 2 | The pass system with one placeholder season (free and premium tracks), visible from day 2. Real seasons come with live operations |
| 2026-12-10 | — | Veteran reward | A rifle skin and 100 gems, plus a short "what's new" screen |
| 2026-12-10 | — | Notifications | Scheduled on the phone (Unity Mobile Notifications), no server |
| 2026-12-10 | 12 | Farmer's look | One farmer for now; the choice of two looks comes with the style items in Phase 3 |
| 2026-12-10 | — | Third ad network | Unity Ads, alongside AppLovin MAX and AdMob; checked against fill rates in the soft launch |
| 2026-12-10 | — | Asset tools (owner rule) | Images and UI art: ChatGPT through the Codex CLI on the owner's Plus plan. 3D models: Meshy API, or Sketchfab API (CC0 / CC BY only, each download confirmed). Sound and voice: ElevenLabs API |
| 2026-12-10 | — | M1 save format | One JSON file (save.json) with a checksum line, written to a temporary file and swapped in, the previous copy kept as a backup; versioned, with a migration step per version. A file from a newer build is read but never overwritten. Device settings stay in PlayerPrefs |
| 2026-12-10 | — | M1 old-player detection | A player is a veteran if any old-game key exists (Coins, OpenLevels, levelno, Gun, OtherGun, LevelSelected, ModeSelected) or they bought removeads/unlockall. Old keys are read once and never changed. The playtest builds' own keys (intro_seen, raid_seen, hunt_done_*) are imported, so testers keep their place |
| 2026-12-10 | — | M1 hunt rewards | Plan section 9 values from now on: 100 coins + 50 per star, and 1 to 3 of the hunt's material (leather for predators). Until M3's optional goals, a clean kill is 3 stars and any other kill 2, so hunt 1 pays 250 coins + 3 leather (it paid 400 + clues before) |
| 2026-12-10 | — | M1 result card | "Next hunt" is replaced by "Back to the farm"; "Hunt again" stays. The next story hunt is started from the farm |
| 2026-12-10 | — | M1 farm screen | A plain placeholder home screen (wallet, next hunt, Go hunting, the veteran welcome) until M2 builds the 3D farm and the field-journal UI kit |
| 2026-12-10 | — | UI style check (M2) | Owner approved the field-journal look (farm top bar and goat pen panel). Polish after the check: numbers use Lato Bold (Zilla Slab's old-style numerals dip below the line), progress bars get a parchment rim |
| 2026-12-10 | — | M2 farm scene | Copied from the Meadow scene file and stripped of the hunt (Game/Farm/Build Farm Scene), so the farm looks exactly like the hunt's farm; camera from the south-west, drag, pinch and tap |
| 2026-12-10 | — | M2 buildings | Goat pen, paddock and fences, six levels each (1 min, 5 min, 30 min, 2 h, 8 h timers). Income 22 coins an hour at the start (a full 8-hour storage is about one story hunt). First upgrade free; the next two cost under one hunt. One upgrade at a time (one builder). Finish now: 1 gem per 10 minutes left. All in data or Remote Config |
| 2026-12-10 | — | M2 upgrade costs | Coins plus leather (the only material hunts pay today). Wood and iron costs wait until M3 gives them a source |
| 2026-12-10 | — | M2 raids | A raid starts 24 hours after the last won hunt and takes 50% of the income (fences lower it to 20% at the top level; 60% with no fences); a won hunt ends it; animals are never lost |
| 2026-12-10 | — | M2 farm level | A stand-in until M3: one farm level per two finished upgrades |

## Open (defaults in use)

| # | Decision | Default in use | Status |
|---|---|---|---|
| 1★ | Current D1/D7/D30, session length, DAU, installs per day, top 5 countries | "Today" column in section 2 stays empty | Default |
| 2 | Current ad and IAP revenue per daily user; ad networks and mediation | Section 11 example stays illustrative | Default |
| 3★ | Owner hours per week for review and phone testing | About 10 hours a week | Default |
| 4 | iOS later? | Android only; nothing blocks iOS | Default |
| 5 | Monthly budget for paid tools and assets | Free sources plus one paid Meshy plan | Default |
| 6★ | Old project folder; signing key, app ID, Play Console test track access | Owner provides in Phase 0; no secrets in the repo | Default |
| 7★ | Which old animal models and animations the owner holds licences for | Checked in the inventory; unclear means not reused | Default |
| 8 | Existing purchases that must keep working | Yes, all restored | Default |
| 10 | Keep current name or new title | Same name, new subtitle | Default |
| 11 | Blood level and age rating | Light blood with an off switch, teen rating | Default |
| 12 | Fixed farmer or choice of look; third person on farm | One farmer for now (2026-12-10); choice of two looks in Phase 3; first person in hunts | Partly decided |
| 13 | Setting (fictional South Asian foothills) | Accepted as in section 4 | Default |
| 14 | Fully offline? | Hunts and farm offline; ads, store, cloud save and on-demand packs need a connection | Default |
| 15 | Launch languages | English, then top languages from #1 | Default |
| 16 | Mentor voice | Text with subtitles plus about 40 AI-voiced lines | Default |
| 17 | AI-generated music acceptable? | Yes, from section 14 prompts | Default |
| 18 | Which AI sound tool and image tool | Sound: ElevenLabs (decided 2026-12-10). Images: ChatGPT through the Codex CLI (2026-12-10) | Decided |
| 20★ | Three test phones (low, mid, high) | Owner names three; Low budget set from the weakest | Default |
| 21 | Paid Asset Store packs as fallback | Yes, after asking each time | Default |
| 22 | Five outside playtesters for gate B | Friends or family who have not seen the game | Default |
| 23 | Who updates privacy policy and Data safety form | Agent drafts, owner reviews and submits | Default |
| 24 | Soft launch: open test on main listing or second listing | Decided from installs per day (#1) | Default |
