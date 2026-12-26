# Phase 2 build plan: Farm and store

Written 2026-12-10, while the Gate B playtest of build 105 runs. Source: the game plan (sections 7 to 12, 17, 19 and 21), the decisions log and what is in the project today. Phase 2 starts once Gate B has passed; fixes that Gate B turns up come first.

## 1. The goal

Phase 2 turns one good hunt into a game people come back to. The plan's roadmap gives it four jobs: the **farm home screen**, the **economy and progression**, the **store, ads and daily loop**, and **saves** (the story tutorial is already done).

**Gate C** (the end of Phase 2) passes when:

1. A new player can play **days 0 to 3** of the first-week calendar (plan section 10) from start to finish.
2. A **test purchase** works, and **every rewarded ad placement** works.
3. **Saves survive an app update and a change of phone.**

## 2. What is already there

| Ready | Not started |
|---|---|
| The hunt chain, the wolf, tracking, shooting, the kill camera | Any farm, economy, store, ads or save code (those folders are empty) |
| The tutorial story and hunt 2, with sound and voice | A Boot scene and scene flow (today the game is one scene) |
| The farm buildings and livestock as scenery in the Meadow | A wallet (coins, gems, materials), levels, unlocks |
| Result card with stars and coins (shown, not kept) | Hunt board, briefing and loadout screens |
| Firebase: Analytics, Crashlytics, Remote Config | Google Play Games sign-in, cloud save |
| Play Asset Delivery, store builds, quality tiers | Google Play Billing, AppLovin MAX ads, consent |
| Staged models: fox, coyote (stands in for the jackal), dog, more livestock | A UI kit in the field-journal style (section 12) |

## 3. What Gate C needs from the calendar

The calendar's days 0 to 3 decide most of the scope. Each line says what must exist for that day to play.

| Day | Headline (plan) | Systems it needs |
|---|---|---|
| 0 | First hunt and the farm reveal; free first upgrade; first trail camera placed; starter rifle | Farm scene, building upgrade with timers, trail camera, wallet, save |
| 1 | The hunting dog arrives; camera photos reveal a wolf; hunts 3 to 5; daily missions; starter pack offer | Dog on the farm, camera photos, 3 more hunts, daily missions, store with one offer |
| 2 | Workshop and first craft; daily hunt; hunter pass visible; first scope | Workshop and crafting, generated daily hunt, pass panel, weapon attachment |
| 3 | Region 2, the pine forest; first wolf pack; wind taught; starter pack expires | A second region (**Phase 3 content**: see decision 2), offer timer |

## 4. The milestones

Each milestone ends with a phone build you can play and a short checklist. They are in build order: each one stands on the ones before it.

### M1. Foundations (save, wallet, scene flow)

- **Save system:** one versioned save file (JSON) on the phone, written safely (a temporary file, then swap) so a crash mid-save can't lose progress. Every later system keeps its state here.
- **Old players:** on first launch, read the old game's PlayerPrefs once: give the veteran reward, and honour `ShowAds = 0` (remove ads) and `BuyEverything = 1` (unlock all).
- **Wallet:** coins, gems, materials (wood, iron, leather), with every change logged to analytics.
- **Scene flow:** a small Boot scene (loads the save, checks asset packs), then the Farm, then a hunt, then the result, then back to the Farm. The first launch still goes straight into the night intro and the tutorial (no menu before the first hunt).
- **Economy values as data:** rewards, prices and timers in data assets, overridable from Remote Config (plan section 9's starting values).
- **Text in string tables** from here on (Localization package), so languages can be added later without touching screens.

*You check:* the tutorial ends on the farm instead of the result card loop; coins earned in a hunt are still there after closing and reopening the app.

**Status (2026-12-10): built, checked in the editor, waiting for a phone build.** Save file (`Scripts/Save`), wallet and economy values (`Scripts/Economy`, `Data/Economy/Resources/EconomyConfig`, Remote Config keys `eco_*`), Boot and Farm scenes (`Game/Flow/Build Boot and Farm Scenes`), the story hunt list (`Data/Hunts/HuntCatalog_Story`), the "UI" string table (`Game/Localization/Sync UI String Table`), and 13 edit-mode tests (`Assets/_Game/Tests/EditMode`). `Game/Save/Start As New Player` resets the editor's progress. Still to come in later milestones: the 3D farm (M2), and moving the Phase 1 hunt HUD's text into the string table screen by screen.

### M2. The farm home screen

- **The farm as a real 3D scene:** the camera glides over the farm, the animals walk in their pens, tap a building to open it (plan section 8). Built from the farm we already have, as its own light scene so it loads fast on the A30s.
- **Top bar and side panels:** level, coins, gems, settings; daily missions and events on the left; raid alerts and the big Hunt button on the right (section 12).
- **Livestock income:** healthy animals earn coins over time; collect on opening the game; storage fills in about 8 hours.
- **Predator pressure:** after a day without hunting a raid appears and lowers income. Animals are never lost.
- **Buildings and upgrades with timers** (1 min, 5 min, 30 min, 2 h, 8 h): pens and fences first, then the vet hut, workshop, kennel and camera station as the calendar needs them. The first upgrade is free.
- **The field-journal UI kit:** parchment panels, leather-tag buttons, the palette and fonts from section 12, as shared prefabs so every later screen is built from the same parts.

*You check:* the farm runs at 30 fps on the A30s; collecting income, starting an upgrade and seeing it finish after closing the app all work.

**Status (2026-12-10): built and checked in the editor, waiting for a phone build.** The owner approved the UI style. Farm scene (`Game/Farm/Build Farm Scene`: the Meadow's farm without the hunt), the farm rules and their tests (`Scripts/Farm`, 12 edit-mode tests), buildings in `Data/Farm` (goat pen, paddock, fences), the farm screen (`Scripts/UI/FarmHomeView`, `Scripts/UI/Farm`), the UI kit (`Game/UI/Build UI Kit`). Checked in the editor: Boot to the farm, a free first upgrade finishing, income and a raid over three hours away, collecting, the Hunt button to the Meadow and a won hunt back to the farm. Done on 2026-12-25: the sounds for collecting, building and raids, and the buildings' looks (one for every level; made in code, not in Meshy). Still open in M2: the 30 fps check on the A30s (needs a phone build). The left-side missions and events come with M4, the store behind the plus buttons with M5, the farm's settings screen later; the farm level is a stand-in until M3.

### M3. Hunts, stars and progression

- **Hunt board:** the Meadow map with pins (story hunts, later the daily hunt), each showing the predator, the reward and the stars earned.
- **Briefing and loadout:** what happened, the suspected predator, the wind, the three optional goals.
- **Stars:** every hunt gets three optional goals (for example clean shot, no livestock lost, under a time); stars pay more (section 9: 100 coins, plus 50 per star).
- **Hunter level and farm level**, with unlocks tied to them.
- **Hunts 3 to 5 in the Meadow**, so day 1 has its hunts: a fox hunt, a coyote (jackal) hunt and a harder wolf hunt, built from the staged models through the same quality gate as the wolf.

*You check:* the five Meadow hunts can be played in order from the board; stars and levels add up as expected.

**Status (2026-12-11): M3 built and checked in the editor; a play-through on a phone is left.** Optional goals (`Scripts/Hunt/HuntGoals`), stars saved per hunt (`SaveData.huntStars`), the hunt board on the farm (`Scripts/UI/Farm/HuntBoardPanel`, `HuntPin`; the map is captured by `FarmSceneBuilder.Board`), the briefing's suspect, wind and goals, and the result card's goals with the new stars. Predators: FOX 2 (owner's licensed pack) is the fox and a golden jackal made in Meshy is the coyote slot (`Tools/Meshy/meshy.py`), both through `GrayboxR01Builder.Predators` (URP materials, controller, prefab with the wolf's AI parts, hit zones, tracks); the jackal was remade in a straight neutral pose from a ChatGPT reference image (owner's rule: every model straight before rigging). Hunts 3 to 5 (`GrayboxR01Builder.LaterHunts`): the hen house (fox), under the fence (jackal), the grey wolf; 19 new signs, board icons for the fox and jackal, five pins on the board. Hunter level and farm level (`Scripts/Economy/Progression`, `Data/Economy/Resources/ProgressionConfig`): hunter XP from hunts, saved (save version 2); farm XP worked out from the buildings and livestock; the result card shows the XP, a new level and what it opens; the farm shows the hunter level under the farm's level bar and a toast on a new farm level; the board names the next region and its farm level (Pine forest at 3). Checked in the editor: board with 5 pins, hunts 3 and 4 from the board, the fox and the new jackal feeding at their kills and bolting, a won hunt 4 paying 200 XP and raising the hunter from level 2 to 3, the farm showing it, 37 edit-mode tests passing. Fox and jackal calls made with ElevenLabs (`Tools/ElevenLabs/sfx.py`): a calm call now and then while they feed (fox barks or a vixen's scream, jackal howls and yips), an alarm and a hurt cry, through `AnimalVoice`; checked in play (the jackal called 7.5 s into hunt 4, both yelp when hit). **Owner's review of hunts 3 to 5 (2026-12-11):** each now has its opening (the attack) and a rescue after the kill (`Hunt/IntroCutscene.Openings`, `IntroCutscene.Rescues`, `Editor/GrayboxR01Builder.Stories`): the hen carried home to the run; the lamb given water fetched from the new pond in a bucket; the calf led home on its rope, collapsing, and vaccinated from the medicine box; "kill the predator first" if it got away; the jackal's coat made more distinct. Every opening and rescue cutscene recorded in play mode and checked frame by frame, all three hunts to the result; 37 edit-mode tests pass. Still to do: the owner's play-through; hunts 3 to 5 on a phone.

### M4. The daily loop

- **Daily missions** (3 a day) and a **free daily chest**.
- **Login ladder:** 7 days, forgiving (a missed day pauses the streak, it never resets to zero), ending in a weapon.
- **Daily hunt:** one hunt a day generated from the hunt data (animal, trail, weather), with a streak bonus.
- **Trail camera:** placed on day 0; photos arrive after a few hours and reveal the next predator.
- **The dog arrives on day 1:** see decision 3 for how much of the dog Phase 2 includes.
- **Workshop and first craft:** craft the first scope from materials (day 2).
- **The workshop's first tools (owner, 2026-12-15),** so coins and materials have something to buy from day 2:
  - **Cage trap:** wood and iron. It is reusable; set at a pen, it lowers that pen's raid loss for 8 hours.
  - **Predator call:** leather and wood, with three uses a charge. Fox and jackal answer it.
  - **Wind checker:** coins, in packs of five, with the first three free.
  - Hunt 9 and the daily hunts use the call; hunt 8 uses the wind checker.
- **Hunt 6, "The vixen"** (game plan section 16, Region 1's ten hunts): a trap and survey hunt.
  - The farmer sets the cage trap and the trail camera on the vixen's path.
  - A few hours later, the camera photos send him after her, along a fresh trail beside an old one.
  - It uses only M4's pieces (the trail camera, the trap), so day 2 gets a story hunt with its new tools.
  - Hunts 7 to 10 were planned for Phase 3 (they need the watchtower, the wild dog pack, the stakeout and the herd escort); the owner asked for them on 2026-12-21, and they are built (see below).
- **Notifications:** at most two a day, opt-in, asked for only after the first win, and always about something real ("Your trail camera has new photos").

*You check:* play days 0 to 2 with the phone's date moved forward; every day has something new and a reason to return.

**Status (2026-12-16): daily missions, the daily chest, the login ladder with its bolt-action rifle, the daily hunt, the trail camera, the dog and the workshop with its first four tools are built and checked in the editor, and so are the farm's materials row, the woodpile, hunt 6 "The vixen" and phone notifications.**
- **Code:** rules in `Scripts/Economy/DailyConfig` (`DailyRules`); the runtime in `Daily`; values in `Data/Economy/Resources/DailyConfig`; saved in `SaveData.daily`, with no version bump.
- **Missions:** each day gets three: one easy, one medium, one hard, each of a different kind, with none repeated from the day before. The kinds are: win hunts, earn stars, read signs, clean kills, rescue animals, and collect livestock income.
- **Where progress counts:** hunts count in `HuntSession.Finish`, and income counts when it is collected on the farm.
- **Farm screen:** a Daily button with a badge sits above the income card. The panel (`UI/Farm/DailyPanel`, `MissionRow`, built by `FarmSceneBuilder.Daily`) holds the chest, the three missions with their rewards and a Claim button each, the "finish all three" bonus, and the time until new missions.
- **Hunt result card:** names the daily mission the hunt finished. If the hunt finished more than one, it gives the number instead, on one line.
- **Six new icons:** chest, open chest, notebook, track, scope and hammer.
- **Checks:** 13 new edit-mode tests (50 in all, all passing). In play mode the chest, all three claims, the bonus and the next day were checked.
- **Login ladder:** rules in `Scripts/Economy/LoginConfig` (`LoginRules`), the runtime in `Login`, values in `Data/Economy/Resources/LoginConfig`, saved in `SaveData.login`.
  - It starts on the first farm visit and gives its first reward the next day. One reward a day; a missed day pauses it and never resets it; moving the clock back gives nothing.
  - First week: 100 coins; 3 wood; 5 gems; 150 coins and 2 iron; 3 leather; 10 gems; **the bolt-action rifle**. Later weeks repeat a smaller week ending in 300 coins and 15 gems. A rifle already owned turns into 25 gems.
  - Farm screen: a Rewards button with a badge above the Daily button. The panel (`UI/Farm/LoginPanel`, `LoginDayCard`, built by `FarmSceneBuilder.Login`) shows the seven days, ticks the taken ones, rings today's, and has a Take button or the time to the next reward. It opens by itself once a day when a reward is ready.
- **Bolt-action rifle** (day 7): its own model (Sketchfab, CC BY, maker marks painted out) on the hunting rifle's rig and clips (`GrayboxR01Builder.BoltRifle`, `Tools/Blender/build_bolt_rifle.py`), `Weapon_BoltRifle` (steadier, a 6.7x scope, a quicker bolt, further and harder, a slower reload) and its own heavier shot (WPN-07, ElevenLabs).
  - The gun is chosen on the hunt briefing (a Gun button beside Start, shown only when the hunter owns two guns); the choice is saved (`SaveData.huntWeapon`) and equipped when a hunt starts (`Hunt/WeaponLoadout`).
  - Hunter level 5 now opens **quiet boots** instead of the rifle.
- **Checks:** 8 login tests and 5 gun-choice tests (63 edit-mode tests, all passing). In play mode: the panel on day 0, days 1 to 7 each paid once, the rifle granted, the gun switched on the briefing, its bolt cycle, reload and empty reload in first person.
- **Daily hunt** (owner: a prowler came round a pen, nothing taken): rules in `Scripts/Hunt/DailyHuntRules` (the day's plan, the streak, one paid win a day), the runtime in `DailyHunt`, the layout in the Meadow in `DailyHuntLayout`, values in `Data/Hunts/Resources/DailyHuntConfig`, saved in `SaveData.dailyHunt`.
  - Opens after hunt 2. Each day: one of the predators met so far, one of five pens, one of 55 routes on the navigation mesh (52 to 93 m) to one of 12 resting spots, dawn about a third of days, a random wind, 2 signs at the pen, 3 or 4 on the trail and the bed 14 m before the predator lying up. Never the same predator or pen two days running when there is a choice.
  - Pays the story hunt's coins and leather plus 3 gems, the first win of the day only. Streak: +10% coins a day, day 7 +60% and 12 extra gems; a missed day pauses it.
  - Built by `GrayboxR01Builder.Daily` (routes after the navigation mesh is baked; a resting wolf, fox and jackal; one sign of each kind to copy). The hunt board has its pin and card (`HuntBoardPanel`); the result card names the gems and the streak day and hides Hunt again once it is won.
  - **Checks:** 10 new edit-mode tests (73 in all, all passing). In play mode: the board's pin and card, a wolf day (briefing, the wolf lying at the end of its trail, a clean kill paying 200 coins, 2 leather and 3 gems, streak day 1, no story stars or hunt marked done), a replay the same day paying nothing, the board's done state, a jackal day at dawn and a fox day, and six days of layouts.
- **Trail camera** (owner: left after a won hunt; its photos reveal what comes and pay a small reward): rules in `Scripts/Economy/TrailCamConfig` (`TrailCamRules`), the runtime in `TrailCam`, values in `Data/Economy/Resources/TrailCamConfig`, saved in `SaveData.trailCam`; the photos are JPG files in `persistentDataPath/TrailCam`.
  - After a won hunt the result card has a "Leave trail camera" tab (`HuntFlowView`). One camera, so the tab shows only while it is free.
  - The photos are taken there and then (`Hunt/TrailCamShooter`, about 0.3 s): three night shots from a camera strapped 3.6 m from the kill site, the predator posed 3 to 4.6 m away from its own walk, sniff or idle clips.
    - Each shot is lit by an infrared flash (the sun turned to face from the camera, black fog from 2 m to 18 m), then turned black and white with a vignette and grain.
    - Who comes: the next story hunt's predator, and on the middle photo tomorrow's daily prowler when that is a different animal. Once every story hunt is won, all three are tomorrow's prowler.
    - The hunt's own trail, its dead predator, its rescued animal, the hunter and the decals are hidden from the photos.
  - 4 hours later the farm's Camera button (above Rewards, with a red dot) shows the three photos with their time stamps (21:00 to 05:00) and who came by. Collect pays 20 coins and 15 XP a photo, and the photos go to an album (24 kept, 6 a page).
  - Built by `FarmSceneBuilder.TrailCam` and `GrayboxR01Builder.Hunt`; the TL-02 sound (ElevenLabs) is `Cue_TrailCamPlaced`; a new trail camera icon.
  - **Checks:** 9 new edit-mode tests (82 in all, all passing). In play mode: hunt 2 won, the camera left (fox, wolf, fox), the photos checked at four kill sites, the farm's waiting and ready states, Collect paying 60 coins and 45 XP, and the album's pages.
- **The dog** (decision 3): rules in `Scripts/Economy/DogRules`, the runtime in `Dog`, saved in `SaveData.dog`, with no version bump. Its body is `Scripts/Animals/DogMotor`, shared by the farm (`Farm/FarmDog`) and the hunt (`Hunt/HuntDog`).
  - **Arrival:** the first farm visit marks day 0, and the dog comes on the next visit from day 1. A panel shows it with a suggested name (one of 12, such as Sheru, Moti, Raja or Toofan) and an "Another name" button. The player can also type a name: up to 12 letters, digits, apostrophes or hyphens, with the first letter raised. Welcome names it, and the dog runs in from the farm's east edge and wags. On that day the login reward waits until the dog has come.
  - **On the farm:** a kennel stands in front of the farmhouse (Meshy, with a closed front and an arched door). The dog lies in its doorway, gets up to wander the yard, sniffs, sits, looks about, scratches or shakes, then walks back to lie down.
    - During a raid it trots to the paddock and barks toward the raiders.
    - A tap on the dog or the kennel makes it stand, face the player, wag and bark. Then a panel opens with its name, the signs it has found and a Rename button.
  - **On hunts:** it joins at the first sign (the Investigate or Track stage) and keeps to the hunter's right, walking, trotting or running to catch up. While it waits it looks about and sniffs, and after 20 s it sits.
    - The **dog button** sits on the left under Sense and shows its name. It sends the dog to the nearest unread sign within 45 m that it can reach (never the kill site or a bed). The dog stops 1.4 m short of the sign, points with its nose up, and the sign gets a ring for 25 s. Then the button rests for 20 s.
    - A sign the hunter reads while the dog points, or within a minute after, counts as one the dog found and earns a wag.
    - With the predator within 30 m, the dog growls instead of going. In the stalk and while following blood it stays silent, and the button is dimmed and says why.
    - It leaves at the rescue, the treatment and the result. Real scent tracking stays in Phase 3.
  - **Model:** the Truebones dog (licensed, as in the inventory) with its tan coat and black saddle, plus 18 of its clips. The run and trot are played in place: their clips carry the dog 7 m and 4.5 m a loop on the root bone, which the importer leaves in the pose, so `DogMotor` holds that bone under the dog after the animator has posed it (seen by the owner: the body ran ahead and snapped back). Sit, rest and lie-down are timed in code: lie-down is the get-up clip played backward.
  - **Built by:** `GrayboxR01Builder.Dog` (model, controller, material, prefab, the four sound cues, the hunt's dog and its HUD button in `.Tracking`), `FarmSceneBuilder.Dog` (kennel, the dog's spots and the panel) and `MeshyPropBuilder.Kennel`.
  - **Sounds:** eight ElevenLabs sounds (point whine, happy bark, alert bark, growl, two takes each). Two new icons: dog and kennel.
  - **Checks:** 7 new edit-mode tests (89 in all, all passing). In play mode, on the farm: the arrival panel, a name suggested and adopted, the arrival, rest, wander and lie-down cycle, the tap (wag, then the panel, also from lying down), and the raid guard. In a hunt: the dog joins, the button and its name, a point at hunt 5's first print with the ring, signs read during a point and just after it counted, the growl near the wolf, silence in the stalk, and leaving at the result.
- **The workshop** (owner, 2026-12-16; decisions log): rules in `Scripts/Economy/WorkshopRules`, the runtime in `Workshop`, the recipes and values in `WorkshopConfig` (`Data/Economy/Resources/WorkshopConfig`), saved in `SaveData.workshop` and `FarmData.trapUntilUtc`, with no version bump.
  - **Building:** the first farm visit marks day 0. On the first visit from day 1 a timber frame goes up east of the house, with a tag counting down to midnight. The next day the finished workshop (Meshy) stands there, its open front to the yard, and three wind checker puffs are given.
  - **The bench:** one craft at a time, each with a timer. A tap on the workshop or its tag opens the panel (`UI/Farm/WorkshopPanel`, `WorkshopRow`): what is on the bench, its bar and time left, **Finish now** for gems (the building upgrades' rate), and **Collect** when done. Under it are the four recipes, each with its picture, what it does, the time, the cost (red when short) and **Make**, or why not ("Made", "Bench busy", "Hunter level 3", "Opens with the daily hunt"). The tag over the workshop shows the time left and an amber dot when something is ready, and a toast says so if it finishes while the farm is open.
  - **6x scope:** 250 coins, 2 wood, 1 iron, 2 hours, from hunter level 3. Fitted to the hunting rifle for good (`Hunt/WeaponLoadout`; `WeaponDefinition.scopeUpgradeItem`): field of view 15 to 10 degrees, scope sway 0.55 to 0.5. It replaces the plan's "2x scope", which would have been weaker than the rifle's own 4x; the hunter level 3 unlock is now `scope_6x`.
  - **Cage trap:** 50 coins, 3 wood, 2 iron, 1 hour, kept for good. It stands by the paddock's north fence (built in code by `Editor/CageTrapBuilder`, a welded-mesh cage with a drop door and treadle, drawn 1.5 times life size so it reads from the farm camera). A tap sets it: the door goes up and for 8 hours a raid takes half (`FarmRules.RaidLossAt`, also in the offline income). Then it springs, the door drops and its tag says "Trap sprung: tap to set". When it is collected, the bench closes and the camera goes to the trap, whose tag says "Cage trap: tap to set". During a raid with the trap not set, an amber "Set the cage trap: halve this loss" strip sits over the raid alert and sets it in one tap; while it is set, the alert's line ends "(trap set)".
  - **Predator call:** 1 wood and 2 leather, 10 minutes, 3 uses a craft, for the daily hunt. A fox or jackal that is not alarmed, within 150 m, gets up and comes toward the hunter (`AnimalBrain.HearCall`, the new Answer state), stops about 35 m short, looks for 12 s, then goes back to its bed. After two calls in 3 minutes it stops answering. Wolves ignore it.
  - **Wind checker:** 40 coins for 5 puffs, 10 minutes, on any hunt. A puff of powder drifts downwind, and for 20 s a soft amber fan on the ground (a decal) shows how far and how wide the target predator smells the hunter, from its own smell range and cone and the wind's strength.
  - **On hunts:** `Hunt/HuntTools` and two HUD buttons (`UI/ToolButtonView`) in a second column beside Sense and the dog, each with the count left, shown only while usable. The message line says whether anything answered the call and what the fan means.
  - **Built by:** `FarmSceneBuilder.Workshop` (workshop, frame, trap, tags, panel), `MeshyPropBuilder.Workshop` and `.WorkshopFrame`, `CageTrapBuilder`, and `GrayboxR01Builder.Workshop` (the tools, the scent fan texture, the HUD buttons, the four sound cues).
  - **Assets:** the workshop and its frame (Meshy); four icons (workshop, cage trap, predator call, wind checker); eight ElevenLabs sounds (the call, the puff, the trap being set, crafting; two takes each).
  - **Checks:** 8 new edit-mode tests (97 in all, all passing). In play mode, on the farm: the frame and its countdown on the building day, the workshop and the three free puffs the next day, the panel, a cage trap made, finished for gems and collected, the trap appearing sprung, set by a tap, and the raid loss halved. In the daily hunt: both buttons, the 6x scope fitted, a jackal lying up 51 m away answering the call and stopping at 36 m, and the puff with its fan opening downwind.
- **Materials row and the woodpile** (owner, 2026-12-16: "add the materials row and make the woodpile give wood"):
  - **Materials row:** a pill under the coin and gem counters on the farm shows wood, iron and leather, each counting up when it changes (`CurrencyCounter`). Before it, nothing on screen showed the materials.
  - **Woodpile:** the log stack beside the farmhouse can now be tapped. It makes 1 wood every 8 hours (`eco_woodpile_hours`) and holds up to 3 (`eco_woodpile_cap`). It starts with 1 ready on the first farm visit. A tag over it reads "Firewood: N wood" with an amber dot when there is wood, otherwise "Wood in …" with a bar. A tap collects everything ready, with its own sound and a toast. Collecting keeps the time already counted toward the next wood, unless the pile was full. If the phone's clock is moved back, the pile restarts from empty.
  - **Code:** `FarmRules.BeginWoodpile`, `WoodReady`, `WoodNextSeconds` and `CollectWood`; `Farm.CollectWood`; `FarmWoodpile` (the tap target); `FarmCamera.WoodpileTapped`. Saved as `FarmData.woodFromUtc`, with no version bump. Analytics: `woodpile_collect`.
  - **Built by:** `FarmSceneBuilder.Workshop` (`PlaceWoodpile`, `MaterialsRow`) and `GrayboxR01Builder.Workshop` (`Cue_WoodCollect`).
  - **Assets:** two ElevenLabs takes of firewood being gathered.
  - **Checks:** 2 new edit-mode tests (99 in all). In play mode, a new player's farm showed the row and "Firewood: 1 wood". A tap gave +1 wood, with the toast; the tag changed to "Wood in 7 h 58 min" with its bar, and the wood counter went to 1.
- **Hunt 6, "The vixen"** (owner, 2026-12-16: "move on to the vixen hunt"; four answers in the decisions log):
  - **Part 1, at dusk:** the trap and the camera. At the hen run's torn wire the player reads two signs, then sets the cage trap (lent by the ranger: nothing is crafted or given) and follows her trail (two signs) past the house to the big oak, where the trail camera is strapped on. No goals, no shot; the result card reads "The trap is set" with the farm button only, and the camera's night photo of her is rendered then (`TrailCamShooter.SurveyPhoto`, walking the way her trail goes).
  - **The wait:** 3 real hours (`surveyWaitHours`, remote key `hunt_survey_wait_hours`), saved in `SaveData.surveys` (no version bump). On the board her pin stays Open; the card shows "The trap and the camera are out. Back in …" beside a "Go now: N gems" button (the workshop's rate, `eco_finish_minutes_per_gem`); without the gems it says so. Analytics `survey_set`, `survey_trap`, `survey_rush`.
  - **Part 2, at first light:** the briefing shows the camera's photo. The trap is sprung and empty (fur on its door), and the farmer says so (voiced). Her fresh trail (3 h old) runs east from the oak to her bed; an old one (40 h, crumbled prints) splits off south at the oak and ends at a cold bed, where the ranger says to go back. Goals: clean kill, **take the fresh trail first time** (new `GoalKind.FreshTrail`, lost by reading any old-trail sign), unseen. She is a warier fox (`Behaviour_Fox_Vixen`: hears 1.5 times farther, alerts sooner, flees 45 m and settles).
  - **Changed from the plan:** the Meadow has no stream, so the split is at the big oak, not "where the stream splits".
  - **Code:** `Hunt/HuntSurveys` (`HuntSurveyRules` pure, `HuntSurveys` runtime); `HuntSession` stages `SetTrap`, `SetCamera`, outcome `Set`; a `HuntSetup` with a `partOne` child; `HuntBoardPanel.ShowWaiting`; `HuntFlowView` (briefing photo, the Set card). Built by `GrayboxR01Builder.Vixen` (trails, props, the vixen, both hunt definitions `Hunt_R01_06_Vixen`, `Hunt_R01_06a_VixenSet`) and added to the catalog by `FlowScenesBuilder`.
  - **Assets:** a trail camera made in Meshy (`MeshyPropBuilder.TrailCam`); two farmer lines (ElevenLabs, David Gruff); the cage trap from `CageTrapBuilder`.
  - **Cutscenes** (owner, 2026-12-21: "short cutscenes for level 6, like opening scene, cage trap and trail camera"; four answers in the decisions log), in `Hunt/IntroCutscene.Vixen`, each skippable:
    - **Opening, before part 1** (`OpeningKind.Vixen`, once): dusk at the hen run. The vixen (the fox puppet at 0.9 scale) slips in through the old hole and the hens panic. The door bangs, the farmer comes out with his rifle, and she is gone before he can aim. A close shot of the red fur on the wire, then his line "She's back…" (voiced, VixenBack).
    - **Setting the trap** (part 1, at the trap spot): he carries the trap by its handle to her gap, kneels, lowers it into place, lifts the door in its guides, drops the bait in, and the catch clicks. The bucket's carry is lent to the trap (and to the camera).
    - **Strapping on the camera** (part 1, at the oak): he kneels and straps it to the trunk, and its red light blinks as he walks off. Then night: she trots along her line, the flash goes, and the frame becomes her photo (the same one part 2's briefing shows) with its caption. The photo is now rendered before this cutscene.
    - **Morning, before part 2** (`OpeningKind.VixenMorning`, once): first light, he walks to the trap, kneels with his hands on it, a close shot of the fur in its shut door, and his line "The trap's sprung…" (voiced, VixenTrap).
    - The two voiced lines moved from the mentor into the cutscenes. The mentor's opening lines are new, unvoiced farmer lines, as in hunts 3 to 5.
    - **Fixed on the way:** the trap stood half inside the hen run. Its door end is now at the wire by the hole, and the fur sign is at its door.
    - Checked in play mode, frame by frame: all four scenes, a skip in the middle of the camera scene, and part 2's briefing photo. 111 edit-mode tests pass.
  - **Checks:** 7 new edit-mode tests (106 in all, all passing). In play mode: part 1 to "The trap is set" with the photo saved; the board's countdown, "Go now: 17 gems", the short-gems note and a rush that opened part 2; part 2's briefing with the photo, the old trail's cold bed with the ranger's line and the lost star, the fresh trail to her bed (5 of 5 signs counted, the old trail not counted), and a clean kill.
- **Phone notifications** (owner, 2026-12-16; decision 8: scheduled on the phone, no server; four answers in the decisions log):
  - **What is sent:** only two things, chosen by the owner: a raid starting ("Wolves near the paddock!", with the income loss) and the farm's storage filling up ("Your farm's storage is full", with the coins waiting). Trail camera photos, the vixen's wait, builds, crafts and the daily reward send nothing.
  - **Limits:** at most 2 a day (local day, counting those already sent), the raid kept first; nothing between 22:00 and 08:00: those due then come at 08:00. Remote keys `notify_max_per_day`, `notify_quiet_start`, `notify_quiet_end`, `notify_ask_again_days`.
  - **How:** planned when the game goes to the background or quits, from the farm's own timers (the raid's start; the storage's fill time counted forward on a copy of the farm, raids, the trap and finishing upgrades included), and all cancelled when the player comes back, so nothing pops up while playing. Rescheduled after a phone restart. Small icon: a white wolf head (Codex). Channel "Farm alerts".
  - **Asking:** a farm card after the first win ("Farm alerts": "Yes, tell me" or "Not now"); only Yes shows Android's permission dialog. After "Not now", it asks once more after a later win at least 3 days on, then never; a "Farm alerts" switch in Settings (a hunt's pause menu or briefing) turns them on or off any time, opening the phone's notification settings when Android will not ask again.
  - **Code:** `Farm/NotifyRules` (pure: quiet hours, the daily cap, when to ask), `FarmRules.StorageFullUtc`, `UI/PhoneNotifications` (Unity Mobile Notifications 2.5.0), the card in `FarmHomeView` built by `FarmSceneBuilder.Notify` (which also sets the package's project settings), `GameSettings.Notifications`, `SaveData.notify` (no version bump). Analytics: `notify_ask_shown`, `notify_ask_answer`, `notify_permission`, `notify_scheduled`, `notify_opened`, `notify_off`.
  - **Checks:** 5 new edit-mode tests (111 in all, all passing). In play mode on the farm: the card after the first win, Yes turning alerts on with its toast, leaving the game planning the storage notice (due at 01:40, moved to 08:00) and the raid (17:33 the next day) with their texts, coming back after the first counting it toward the cap, turning them off, and the "Farm alerts" row in a hunt's Settings (shown, not tapped). Nothing has run on a phone: the Android dialog, delivery and the icon are untested.
- **Hunts 7 to 10** (owner, 2026-12-21: "move on to hunt 7, hunt 8, hunt 9 and then hunt 10 … make the recommended choices on your own"; the agent's choices are in the decisions log, 2026-12-21 and 2026-12-22). Each has an opening cutscene with two voiced farmer lines, the hunt, and three goals; all four were played through in the editor.
  - **Hunt 7, the pack at the paddock** (night, watch post): the watchtower, three waves of wild dogs down five lanes, breaches, the scarred leader who cannot die yet; the rifle lamp and the dogs' eye shine. Code: `Hunt/WatchPost`, `EyeShine`, `GrayboxR01Builder.Pack`/`.WildDog`, `IntroCutscene.Pack`.
  - **Hunt 8, the jackal's cache** (dusk, stakeout): three brush hides, only the downwind one works; the jackal comes back, listens, eats. Code: `Hunt/Stakeout`, `GrayboxR01Builder.Cache`, `IntroCutscene.Cache`.
  - **Hunt 9, the fox in the long grass** (day, calling): the trail lost in long grass, the call from the high ground, a crosswind that pushes the bullet, the hen carried home. Code: `Hunt/CallOut` (with `HuntMode.OnCall`), `GrayboxR01Builder.FoxGrass`, `IntroCutscene.FoxGrass`.
  - **Hunt 10, the pack leader** (day, herd escort): the dog finds the three lost goats in the new south-east woods, they follow the hunter home while the pack's dogs shadow and rush them, then the leader at his den. Code: `Hunt/Escort` (with `HuntMode.DogFind`/`DogFound`, `Livestock.Follow`), `GrayboxR01Builder.Escort`, `IntroCutscene.Goats`.
  - **Fixed on the way:** the "Unseen" goal failed on every kill: the shot's noise went out before the shot was counted, so the animal "saw" the hunter (`WeaponController.Fire` now traces and reports the shot first), and lying up after running counted as fleeing again (`HuntSession.OnTargetState` now counts only Flee and Charge). The session also skips a hidden (inactive) target's health, and the dog no longer reacts to a hidden predator.
  - **Checks:** 5 new edit-mode tests for the mission goals (115 in all, all passing). Nothing has run on a phone.
- **M4 is built.** More cameras come from the workshop later.

### M5. Store, purchases and ads

- **Store screen** with tabs (Offers, Gems, Coins, Gear, Farm, Pass, Style), opening on Offers; the plus buttons on the coin and gem counters open it.
- **Products for Gate C:** the starter pack (48 hours, from day 1), five gem packs, the no-interstitial pack, and the old `removeads` and `unlockall` restored for anyone who bought them.
- **Google Play Billing** through Unity IAP, with receipt checks (decision 4).
- **AppLovin MAX** (the old game's mediation, with AdMob) plus one more network so they compete.
- **Rewarded placements:** double hunt rewards, double farm collection, cut an upgrade timer, refill Hunter Sense, retry after a failed hunt, a second daily chest, reveal camera photos early.
- **Interstitials, carefully:** none in the first session or first 10 minutes; only after a hunt result; at least 3 minutes apart with a daily cap; never right after a rewarded ad; all of it set from Remote Config.
- **Consent and privacy:** the consent form for regions that need it; I draft the privacy policy and the Play Data safety answers, you review and submit them.
- **Hunter pass:** the panel is visible from day 2 (see decision 6 for how much of it Phase 2 builds).

*You check:* a test purchase on a licence-tester account grants its gems once; each rewarded placement pays its reward; no interstitial appears in the first session.

**Status (started 2026-12-24, on the owner's word, before a phone build of M4). Part 1, the store, is built and checked in the editor; the payments in it are a test shop.**

- **The store** (owner's decisions 4 to 6; the agent's choices of packs and prices are in the decisions log, 2026-12-24):
  - **On the farm:** a Store button at the top right under the materials; under it the starter pack's tag with its real time left, while it is on offer. The pluses on the coin and gem counters open the store on their tab.
  - **The screen:** tabs Offers, Gems, Coins, Gear and Farm (and Pass, since part 4). Offers shows the starter pack (after it, the gem pack with the best value) beside "No ads between hunts". Prices in money are the shop's own; prices in gems ask for a second tap. Locked gear says what opens it. Too few gems leads to the Gems tab with how many are missing. "Restore purchases" and "Try again" sit under the cards.
  - **Paying out:** an order is given and saved first and confirmed to the shop only then, so a crash in between delivers it again and never loses it; its order id in the save stops a second payout. If the save cannot be written, the shop is not told until it can be. A payment that is still on its way (cash at a shop) says so on its card, cannot be ordered twice, and is given when it goes through, also in the middle of a hunt; the thank-you then waits on the farm. Several purchases that come back at once (a new phone) are thanked for one after another.
  - **Old players:** `removeads` and `unlockall` come back and are never sold.
  - **Code:** `Scripts/Store` (`StoreConfig` values, `StoreRules` pure rules, `Shop` the running store, `IBilling` the way to a real shop, `TestBilling` the editor's), `UI/Farm/StorePanel`, `StoreCard`, `StoreThanks`, `FarmSceneBuilder.Store`, menu `Game > Store`; `SaveData.store` (no version bump). Remote Config: `store_<product id>` (a product's gems), `store_price_<good id>`, `store_starter_hours`. Analytics: `store_open`, `store_tab`, `store_buy_tap`, `store_paid`, `store_not_paid`, `store_gems_short`, `store_restore`, `store_lost`, `starter_offer_start`, `starter_offer_seen`, `old_unlock_kept`.
  - **On a phone** the store opens and gem prices work, but nothing can be bought with money until Google's payments are in: the screen says so.
  - **On the way:** panels wider than the screen now shrink to fit (`KitPanel`), so the store, the workshop, the daily and login panels keep their close button on 4:3 tablets; the hunt board had this for itself. The daily hunt's streak line no longer touches its third goal.
  - **Checks:** 18 new edit-mode tests (135 in all, all passing). In play mode, by real taps: every tab, each way a payment can end, restore, a lost connection, the offer running out, a restart, an old player's purchases, payments arriving during a hunt, and the screen at 16:9, 19.5:9 and 4:3. The scripts also compile for Android. Nothing has run on a phone.

**Part 2, the ads (2026-12-24), is built and checked in the editor. The ad in it is a stand-in; real ones need AppLovin MAX and the owner's key.**

- **Ads a player chooses, for a reward.** Offered from the first won hunt on, each with its own number a day (the agent's values, decisions log, 2026-12-24). Every offer is the same slate button with a small screen on it. It is there only while an ad can really be watched, and an ad closed early pays nothing and says so.

  | Reward | Where | A day |
  |---|---|---|
  | The hunt's coins and materials once more | result card of a won hunt (not the tutorial's first win; the daily hunt's gems are not doubled) | 10 |
  | The livestock income doubled | beside Collect, from 30 waiting coins | 3 |
  | 30 minutes off an upgrade or a craft, or finished when less is left | building panel, workbench; with more than 2 minutes to go | 6 |
  | Sense without its long wait for the rest of the hunt | a badge over the Sense button while it cools down; a card asks first, "Not now" puts it away for that hunt | 3 |
  | A lost hunt taken up again, the trail kept | result card of a lost hunt, once per hunt | 3 |
  | One more daily chest | daily panel, once the free one is open | 1 |
  | The trail camera's photos at once | camera panel while it waits | 2 |

- **A lost hunt taken up again** goes on from the last sign read while the animal knew nothing of the hunter, with the signs read so far on the map. Hunt 7 goes on from its wave, with at most one breach kept; hunt 8 keeps out the hides the jackal has already found; hunt 9 goes on from the hill once the call was used; hunt 10 with the goats home. Sense refilled by an ad in the lost play stays refilled. The daily hunt only on its own day.
- **Ads between hunts** show only on the way out of a won hunt's result card: from the second visit on, after 10 minutes of play in all, 3 minutes apart, 3 minutes after an ad watched for a reward, at most 4 a day. None after a lost hunt or the tutorial's first win, and none for a player with "No ads between hunts" (or the old `removeads`, `unlockall`). No banners.
- **Under an ad** the game stands still and silent, and Back and the pause menu do nothing. The pause menu, which opens by itself when the phone sends the game away in a hunt, stays shut under an ad and under the Sense card: the hunt already stands still there, and two owners of the clock could leave it frozen.
- **Code:** `Scripts/Ads` (`AdsConfig` values, `AdRules` pure rules, `Ads` the running part, `IAdNetwork` the way to a real network, `TestAds` the editor's), `Hunt/HuntCheckpoint` (with `HuntSession.Keep`, `Retry`, and `HuntMode.Keep`, `Resume`), `UI/AdOfferButton`, `UI/SenseOfferView`, `FarmSceneBuilder.Ads`, `GrayboxR01Builder.Ads`, menu `Game > Ads`; `SaveData.ads` (no version bump). Remote Config: `ads_rewarded`, `ads_day_<placement>`, `ads_from_hunts`, `ads_cut_minutes`, `ads_income_from`, `ads_between`, `ads_between_from_session`, `ads_between_after_minutes`, `ads_between_gap`, `ads_between_after_reward`, `ads_between_day`, `ads_between_after_loss`. Analytics: `visit`, `ad_offer`, `ad_watch`, `ad_reward`, `ad_closed_early`, `ad_failed`, `ad_between`, `hunt_retry`, `hunt_doubled`, `farm_timer_cut`, `workshop_timer_cut`, `trailcam_reveal`, `daily_chest_extra`.
- **On a phone** there is no ad network yet, so nothing is offered and nothing shows between hunts.
- **On the way:** the building panel has its own message strip ("Not enough coins" went to the farm's, which the panel hides); the wild dogs read "Wild dog" on the board, the briefing and the photos, and the trail camera takes their picture (it showed a wolf); the result card's camera tab is whole on 4:3 tablets.
- **Checks:** 22 new edit-mode tests (157 in all, all passing). In play mode, by real taps: every reward watched to the end, closed early, failing and with none loaded; hunts 2 to 10 and the daily hunt lost and taken up again, and hunt 5 then won (hunt 10's goats were put in the pen from code, not led); the ad between hunts and each reason for none; the Back button; the phone sending the game away with the Sense card or an ad open; the tutorial; the screens at 16:9, 19.5:9 and 4:3, and the Sense badge left-handed and at both button sizes. The scripts also compile for Android. Nothing has run on a phone.

**Part 3, consent and privacy (2026-12-24), is built and checked in the editor. The consent form in it is a stand-in for Google's, which comes with AppLovin MAX.**

- **Where players must be asked first** (European Economic Area, United Kingdom, Switzerland), nothing is sent and no ad is loaded before a yes. The form opens once, on the farm, from the first won hunt on: 3 quiet seconds into a visit, with nothing else open. A visit asks one question at most, so the farm alerts card waits for the next one. A "no" costs the player nothing: ads still come, but are not picked for them. A game closed with the form open asks again at the next start.
- **Everywhere else** there is no form. Statistics, crash reports and personal ads run until the player switches them off.
- **One form for ads and statistics:** Google's form can ask about both ("consent mode for analytics", switched on in AdMob), so there is no second one. For statistics the player's last word counts, in the form or in Settings.
- **Settings on the farm,** behind the gear, with four pages: Sound, Graphics, Controls and Privacy, the same options as in the hunt's pause menu. The Privacy page has a switch for statistics and crash reports, one for personal ads (in Europe: the way back to the form), the link to the privacy policy once it has an address, and the player's support number with a Copy button while statistics are on. Language, account and credits join with their content.
- **Where the answers are kept:** on the phone (PlayerPrefs), not in the save. Without a connection the last answer holds, and a first start waits.
- **Before the game says yes, the libraries are silent:** Firebase starts switched off (`Assets/Plugins/Android/GamePrivacy.androidlib`). Unity's own engine diagnostics can only be switched per build and never per player, so every build leaves them out (`EngineDiagnosticsOff`). Remote Config is always fetched: the game needs its values.
- **For the owner to review, publish and enter:** the [privacy policy](../Store/PrivacyPolicy.html) and the [answers for Play Console](../Store/DataSafety.md). The policy's address goes into `Assets/_Game/Data/Settings/Resources/PrivacyConfig.asset` (or Remote Config `privacy_policy_url`); a store build warns while it is empty.
- **Code:** `Core/Consent` (`PrivacyRules` pure rules, `Privacy` the one place that ads and statistics ask, `IConsentForm` the way to a real form, `PhoneRegion` the guess from the network, SIM card and clock before the form's service has answered, `PrivacyConfig`), `Ads/TestConsentForm`, `UI/Farm/SettingsPanel`, `UI/SettingLabel`, `FarmSceneBuilder.Settings`, menu `Game > Privacy`. No change to the save. Analytics: `settings_open`, `consent_answer`.
- **On a phone** there is no form yet, so in Europe statistics stay off until the player switches them on, and there are no ads anyway.
- **Checks:** 26 new edit-mode tests (183 in all, all passing). In play mode, by real taps, on a save of its own: the form answered with no, with yes and with only one of the two; the game closed with the form open; a second start with the answer kept; the answer changed in Settings; no connection; a player outside Europe; every slider and switch in Settings; the pages at 16:9, 19.5:9 and 4:3. The store and the hunt's pause menu, whose parts changed, were looked at again. The scripts compile for Android, and Google's manifest merger takes the new piece. Nothing has run on a phone: the guess of the country, Google's real form and the libraries' silent start are untested.

**Part 4, the hunter pass (2026-12-24), is built and checked in the editor. Its premium is sold by the test shop there; on a phone it waits for Google's payments, like everything for money.**

- **Every player has seasons of their own.** The first begins on the farm visit that finds the workshop open (day 2) and lasts 28 days; the next begins on the first visit after it. So nobody joins a season that is nearly over, and the days shown are real. It is one placeholder season that comes again (decision 6); real ones come with live operations.
- **Points and steps:** 20 steps, 100 points apart, the first open at once. A won hunt gives 10 points and 5 for each star of that play, the daily hunt's paid win 15 more, a daily mission 15, 25 or 35. A day with the three missions, the daily hunt and two more hunts brings about 150, so the last step takes about two weeks of such days.
- **Rewards,** all of them things the game already has:

  | | Coins | Gems | Wood, iron, leather | Wind checker, predator call | Also |
  |---|---|---|---|---|---|
  | For everyone | 2,100 | 45 | 7, 7, 7 | 10, 6 | |
  | Premium adds | 5,000 | 500 | 18, 8, 8 | 10, 6 | the cage trap (25 gems for a player who has it) |

- **Premium** costs $4.99 for one season and never renews by itself. It is bought on the pass's panel or on the store's new Pass tab, and counts for the steps already reached. A payment that goes through after the season's end, or a second one in the same season, is kept for the next season.
- **When a season ends,** rewards that were reached but not taken are paid out, and a card on the farm names them.
- **A wrong date on the phone costs nothing.** A season cut short by a date that was ahead goes on once the date is right, with the points and the premium from the meantime. A date far in the past (an empty battery) changes nothing.
- **On the farm:** a button above the Camera's with the step (on the last three days, the time left) and the number of rewards waiting. The panel shows the steps side by side, everyone's rewards above the rail and premium's below; a tap takes one, "Take all" takes everything. Points are named where they are earned: on the hunt's result card and beside each daily mission's reward.
- **Code:** `Economy/PassConfig` (values and steps), `PassRules` (pure rules), `HunterPass` (the running part), `Goods` with `Payout` (what a purchase or a step gives, shared with the store), `UI/Farm/PassPanel`, `PassStepColumn`, `PassRewardTile`, `GoodsPictures`, `FarmSceneBuilder.Pass`, menu `Game > Pass`; `SaveData.pass` (no version bump). Remote Config: `pass_on` (off: a running season goes on to its end, no other begins, premium is not sold), `pass_days`, `pass_step_points`, `pass_points_hunt`, `pass_points_star`, `pass_points_daily_hunt`, `pass_points_easy`, `pass_points_medium`, `pass_points_hard`; the rewards ship with the game. Analytics: `pass_season_start`, `pass_season_end`, `pass_step`, `pass_take`, `pass_premium`, `pass_open`.
- **On the way:** messages on the farm wait for each other and stay long enough to be read; one that a player left behind is told at the next visit, if it is still true then. The tags over the buildings stand beside the buttons on the left, not behind them. One privacy test no longer depends on what the editor remembers from the last play.
- **On a new phone** premium comes back with the cloud save (M6), not with "Restore purchases": Google gives a purchase for one season only once.
- **Checks:** 19 new edit-mode tests (202 in all, all passing). In play mode, by real taps, on a save of its own: the season's first day; a reward taken, one too early, one of premium's, and all at once; the payment cancelled, failing, waiting and going through, on the panel and in the store, and one kept for the next season; points from the missions, a story hunt and the daily hunt (once a day); the last day; a season's end with rewards waiting and with none, at midnight with the panel open, and with the farm left at once; the phone's date 300 days ahead and back, and in 2015; a restart; the steps dragged without taking anything; the screens at 16:9, 19.5:9 and 4:3. The scripts compile for Android. Nothing has run on a phone.
- **Part 5, Google's payments (2026-12-25): built, not yet proven on a phone.**
  - Unity IAP 5.3.1 behind `IBilling`: `GoogleBilling` holds the logic, `UnityPlayStore` is the thin layer over the package. The editor keeps its test shop.
  - Each receipt is checked against the app's licence key: Google's signature, this app, this product, this purchase. A bad one gives nothing and is never confirmed, so real money comes back after three days.
  - An order is asked for again on every connection, each time the farm opens and each time the player comes back to the game, until Google has heard that it was given. The save keeps a short fingerprint of each order, so none is paid out twice.
  - "Already owned" makes the game look for the unfinished purchase and deliver it. A connection that does not answer within 30 seconds counts as lost and is tried again.
  - Prices show as Google writes them; a money sign our fonts lack becomes letters ("AED 19.99").
  - Tests: 14 new ones (`GoogleBillingTests`), 216 in all.
- **Part 6, real ads and Google's consent form (2026-12-25): built, not yet proven on a phone.**
  - AppLovin MAX 9.7.1 behind `IAdNetwork`, with Google AdMob and Unity Ads connected to it: `MaxAds` holds the logic, `MaxLibrary` is the thin layer over the package. The editor keeps its test ads.
  - One ad of each kind is kept ready. One that does not load is tried again after 2, 4, 8 and up to 64 seconds.
  - Each ad gets exactly one answer, so the game cannot stay frozen: a reward that arrives up to a second after the ad closed still counts, and an ad that never appears is given up after 20 seconds.
  - Google's own consent form behind `IConsentForm` (`GoogleConsentForm`, Google's library 4.0.0). AppLovin is not started before the player has answered, and a changed answer reaches it at once.
  - What an ad earned goes to the statistics as `ad_impression`, when the player allows statistics.
  - AppLovin's key is put into each build from the Windows user variable, never into the project. Its detailed log and its Quality Service stay out.
  - Checks: 14 new tests (`MaxAdsTests`), 230 in all. In play mode on AppLovin's own test screens (`Game > Ads > Use AppLovin's Test Screens`): a reward watched to the end and one closed early, an ad between hunts, personal ads switched off and on. The scripts compile for Android, Google's manifest merger takes all the new parts, and the new native libraries fit phones with 16 KB memory pages.
- **M5 now waits for the owner:** the settings for ads in AdMob, AppLovin and Unity ([Play Console answers](../Store/DataSafety.md), section 7), and for the payments the products, licence testers and the licence key. Then a build on the internal test track has to prove both.

### M6. Cloud save and Gate C

- **Google Play Games sign-in** and **cloud save** (Saved Games), merged safely with the phone's save.

**Status (2026-12-25): the cloud save is built and checked in the editor, where a stand-in plays Google's part. It has never met the real Google Play Games: it needs the settings in Play Console ([steps](../Store/DataSafety.md), section 8), their project number in `CloudConfig.asset`, and a phone build. Without the number a build has no cloud save and says so.**

- **What it does:** the farm is saved in the player's own Google Play Games account. A new phone finds it on the title card, before the first hunt begins, and two phones play the same farm.
- **Two farms become one, and the player never has to choose.** What was done stays done: hunts, stars, buildings, things owned, purchases. Coins, gems, materials, tools and points: what each phone earned and spent since the last saved farm that both know, each counted once. With nothing in common, the higher amount. Where there can be only one (the bench, the camera, the day's missions, the season), the one that is further.
- **Who connects when:** in Europe (EEA, United Kingdom, Switzerland) nothing starts before the player taps "Connect". Elsewhere the game connects by itself, without ever opening a window, if Google signs the player in to games on that phone; it says so once. Players who are not connected are asked on the farm after two won hunts and once more a week later, only while there is a connection.
- **When it saves:** while the farm is open, every 90 seconds if something has changed, and when the app goes to the background. It looks for another phone's progress when the farm opens and every five minutes. A changed farm is taken in on the farm only, with nothing open and no payment or ad running, never in a hunt.
- **What cannot get lost:** nothing is ever saved over a farm that this phone has not seen. Two phones that save at the same moment are joined too. The farm is on the phone's own storage before it leaves for Google. Before a joined farm takes its place, the old one is kept beside it (`save-before-cloud.json`, for support). A farm saved by a newer version of the game is not touched; the page says "Update".
- **Another account on the phone:** nothing is saved until the player moves the farm there, with two taps.
- **Settings > Account:** who is connected, when the farm was last saved, "Connect" or "Save now", and the way out. The Privacy page's first sentence names the cloud save too.
- **What stays on each phone:** the trail camera's pictures. Photos of a camera that the other phone put up are paid for, but not shown or kept.
- **Code:** `Save/SaveJoin` (the rules for two farms, no clock and no files), `Save/CloudText` (the saved text), `Scripts/Cloud` (`CloudSync` one phone's side, `CloudSave` the running part, `ICloudGames` the way to a service, `PlayGamesCloud` Google's, `TestCloud` the editor's, `CloudConfig` values), `Plugins/Android/CloudGames.java` (Google's library 22.1.0), `Editor/CloudBuild`, `UI/Farm/AccountPage`, `UI/Farm/FarmPicture`, `FarmHomeView.Cloud`, menu `Game > Cloud`; `SaveData.cloud` (no version bump). Remote Config: `cloud_on`, `cloud_ask_from_hunts`. Analytics: `cloud_account`, `cloud_joined`, `cloud_ask`, `cloud_off`, `cloud_moved`, `cloud_problem`, `cloud_newer_game`, `cloud_damaged`; `boot` has `cloud_ms` and `restored`.
- **Checks:** 96 new edit-mode tests (326 in all, all passing), one of them with three phones that play, spend, save and lose their connection at random. In play mode, on a save of its own: a new phone that gets everything back and nothing twice, two phones at once, another account, a newer game's farm, no connection at the start and later, the question and its answers, turning it off, and the pages at 16:9 and 4:3. The Java part ran on this PC against Google's own library, with a pretend phone and a pretend Google service, in eleven cases. That found a fault no editor test could show: started after the app, Google's library would never have signed anyone in. The scripts compile for Android, and Google's manifest merger takes the new parts. Not checked, because only a phone can: the real sign-in, Google's window over the game, and how fast a saved farm arrives.

- **Gate C test run:**
  - a new player plays days 0 to 3;
  - the test purchase and every rewarded placement are checked;
  - an update is installed over an existing save;
  - the save is moved to a second phone.

**Status of Gate C (2026-12-25): what the editor can show is done. The rest needs a phone build, and the owner's settings for payments, ads and the cloud save.**

- **Days 0 to 3 as a new player,** in the editor, from the title card to the first sign of the pine forest, with the app closed between the days: works from start to finish. Copies of three older saves, all from 16 December, opened without losing anything: one from before the dog came, and two with the dog and the workshop's tools, saved while the PC's date was ten days ahead.
- **Faults this turned up, all fixed:**
  - a won daily hunt did not end a raid on the farm;
  - the first farm visit did not say what to do: now the ranger speaks twice, with an arrow at the free upgrade;
  - pins on the hunt board and tags over the farm lay over one another;
  - the login reward opened over the dog's message;
  - a building's panel could still show another building's message.
- **A phone's date that had been ahead** froze the income, upgrades, missions, the chest and the login reward until that date came. Now the save goes back with the date (`Save/SaveClock`; analytics `clock_set_right`).
- **The veteran's rifle** (decision 7): the starting rifle in walnut, silver and brass with a wolf's head on the stock, in the hunter's hands at once and on the welcome card (`GrayboxR01Builder.VeteranRifle`, `Tools/Textures/veteran_rifle.py`). On the way the rifle in the cutscenes got the butt it lacked.
- **Day 3** (decision 2): the board shows the pine forest as "coming next" from the start. The first sign of Three-Toes is found with a won hunt from the fourth day on and goes into the farmer's journal; its drawing then hangs on the forest's page too (`Economy/LegendClues`, `UI/Farm/LegendPanel`; Remote Config `legend_first_day`; analytics `legend_clue`, `legend_page`). Things that are not built yet are no longer announced.
- **Sounds on the farm:** coins, a hammer, the farm's bell, and a howl during a raid (`FarmHomeView.Sounds`).
- **Signs on the trails:** fur on a broken twig, feathers and droppings in place of balls and sticks, in every hunt (`GrayboxR01Builder.Signs`).
- **The buildings' looks:** every level brings a part or an animal; the panel names it before the player pays, and when it is done the view goes to it (`GrayboxR01Builder.FarmLooks`, `FarmBuilding`).
- **Checks:** 30 new edit-mode tests (356 in all, all passing). The scripts compile for Android, for the store build and the test build. Nothing has run on a phone.
- **Only a phone can show:** a real test purchase, every rewarded placement with a real ad, Google's consent form, an update over an existing install, the move to a second phone, and 30 fps on the A30s.

*You check:* progress made on the A30s appears on the A06 after signing in.

### Before Phase 3: the hunt screen, the hands and the guns

Asked for by the owner on 2026-12-25, before Phase 3 begins: a final look for the screen of a hunt, guns to choose from, and lighter hands and guns.

**The hunt screen (built, played in the editor).** Until now it was a first version, made to try the controls.

- **One look with the farm:** the kit's parchment, wood and leather, its two fonts, and icons painted like the farm's. This goes for the thumb controls, the objective, the wind, the noise meter, the tutorial's cards and arrows, the clue card, the map, the pause menu, the briefing, the result, the scope and the cutscenes' Skip button (`Assets/_Game/Scripts/Editor/Hud/`).
- **Controls that answer:** a button sinks and lights up under the thumb. Fire shows the rounds left and the bolt's way back, Hold breath how much breath is left, the stick how loud the hunter walks.
- **The map** is a picture of the meadow with the trail drawn on it. **The result card** shows the stars, the three goals, the pay and the new level at a glance.
- **Lighter to draw:** the pictures lie on two sheets (`UiAtlas`): about 11 draws for the whole screen instead of about 50.
- **The start screen** has a painted picture: the farmer and the dog above the farm in the morning.
- **Checked in play:** all controls with a pretend finger, hunts by day and by night, phones from 20:9 to a 4:3 tablet, the largest and the smallest button size, left-handed.

**The hands and guns (built, seen in play).**

- **Lighter:** the first three guns had about 27,000 triangles each with the arms; every gun now has 10,300 to 11,200 (`MeshReducer`, `WeaponKitBuilder`). Triangles go where the hunter sees them least, measured in the picture over 27 moments of a gun's movements. The hands stay the same hands, because the movements were made for them; both arms are now drawn at once.
- **Sharper than before:** the hunting rifle had looked crumpled round the bolt since November. The old project's import setting ("High" mesh compression) had rounded every point of it by up to 2 mm. It is off now.
- **The small scope** on the hunting rifle and the veteran's rifle pointed 4 degrees up. It runs along the barrel now, and sits lower.

**The gun rack (built, played in the editor).** The plan's "Armory" screen: a button on the farm under the store, and the gun's button on the briefing. The tags over the farm make room for the button.

- **The list** shows every gun with its picture and what it is to the player: in hand, owned, for sale with its price, opened by a hunter level, or won another way.
- **The gun looked at** has five bars (damage, range, steadiness, reload, quiet), and shows what gets better or worse against the gun in hand. One button takes it along or buys it.
- **What a gun is** stands in its own data (`WeaponDefinition`: description, price, how to get it). The list is `GunCatalog.asset`, made from the same table as the hunt's guns (`GrayboxR01Builder.GunRack`).

**New guns (built, played in the editor, 2026-12-26).** From the owner's three sets the best fit is "30 Best Sniper Rifles Ready": wooden and camouflaged hunting rifles, where the other two are mostly military. The first four all work a bolt, so the hands' movements fit them:

| Gun | What it is for | Hunter level | Coins |
|---|---|---|---|
| Oak Classic | A steadier hold and more reach; good at everything | 4 | 1,200 |
| Ammo Stock | Loaded again in 1.8 seconds | 6 | 2,000 |
| Camo Silencer | Heard only within 90 metres; does not reach as far | 8 | 3,000 |
| Stag Hunter | The long shot: 8x scope, flat path; kicks and loads slowly | 10 | 5,000 |

- **The levels:** ten hunts with three stars bring a player to about hunter level 7. Levels 8 and 10 come with replays, daily hunts and the next region.
- **Repaired:** each model was one solid piece with a bolt painted on it, a painted handle on both sides and different paint on each side. The better half was kept and mirrored, the painted bolt and handles were cut off, and each gun got the bolt of our own bolt-action rifle, which the hand opens and shuts (`Tools/Blender/repair_rifles.py`). The Camo Silencer's bright green tape is olive now, and it carries our own scope.
- **The silencer** has its own shot (ElevenLabs, two takes) and a small flash. Animals hear it within 90 metres instead of 250. The owner has not heard it yet.
- **Reloads, on every rifle:** a reload with rounds left in the gun played only its first third, and the bolt snapped shut by itself. It is whole now. On the rifles with a closed receiver and a scope the hand went through both; it loads from the right now. That goes for the bolt-action rifle as well, which was in the game before.
- **The kick of a shot:** on four rifles, the bolt-action rifle among them, the scope came into the hunter's eye and the camera cut it open for a tenth of a second. Each gun now jumps back only as far as its scope allows.
- **Played on a save of its own:** the rack with all seven guns on three screen shapes, a purchase, two guns that are still locked, a hunt with each new gun (hip, shot, both reloads, scope), and the result card that names a gun when its level is reached.
- **Open:** where each of the four comes from (the Asset Store pack, or the Sketchfab author) for the licence log. No gun ships without that. Nothing has run on a phone.

## 5. Decisions

**Decided 2026-12-10:** the owner accepted every recommendation below. They are recorded in `Docs/DecisionsLog.md`.

| # | Decision | Answer |
|---|---|---|
| 1 | Is the farm home screen its own scene, or the hunt region seen from a farm camera? | **Its own light Farm scene**, built from the existing farm pieces: faster to load, easier to keep at 30 fps on the A30s, and the base download holds it anyway |
| 2 | Day 3 unlocks Region 2, but regions 2 and 3 are Phase 3 content. How does Gate C treat day 3? | **Gate C covers day 3's systems** (the starter pack expiring, the first legend clue as a teaser) **with Region 2 shown as "coming next"**. The pine forest itself is built in Phase 3. The alternative is a small pine-forest edge in Phase 2, which costs about a milestone |
| 3 | How much of the hunting dog comes in Phase 2? | **The dog arrives and lives on the farm** (kennel, name, walking and resting animations) and **comes on hunts with one simple skill**: it stops and points toward the nearest sign. Real scent tracking comes in Phase 3 |
| 4 | Purchase receipts: checked on a server (Firebase Cloud Functions, needs Firebase's pay-as-you-go plan with a budget alert) or on the phone? | **On the phone now** (Google's signed receipt, free), **server check before the soft launch** |
| 5 | Store prices | **Starter pack** at the lowest regional tier (about $0.99–1.99); **no-interstitial pack** about $2.99; **gem packs** from $0.99 to $19.99 with a clearly best-value tier. You set the final prices in Play Console |
| 6 | The hunter pass in Phase 2? | **The pass system with one placeholder season** (free and premium tracks, rewards from the existing items), so day 2 can show it. Real seasons come with live operations |
| 7 | The veteran reward for players of the old game | **A rifle skin and 100 gems**, plus a short "what's new" screen |
| 8 | Notifications: phone-scheduled or sent from a server? | **Scheduled on the phone** (Unity Mobile Notifications): every planned notification is caused by something on the phone, so no server is needed |
| 9 | The farmer's look: one farmer, or a choice of two (plan decision 12)? | **One farmer for now**; the choice of two comes with the style items in Phase 3 |
| 10 | A third ad network besides AppLovin and AdMob | **Unity Ads**, the simplest to add alongside MAX; checked against fill rates in the soft launch |

## 6. What I will need from you during Phase 2

- **AppLovin SDK key** as a Windows user environment variable (like the signing key), never in the repository.
- **Play Console:** create the new in-app products once the prices are agreed, add licence testers, and later the Data safety form.
- **Google Play Games:** turn it on in Play Console for the app (I can guide you through it in Chrome).
- **A UI style check:** approve the first field-journal screens (the farm top bar and one building panel) before the rest are built.
- **Playtests:** each milestone build on the A30s; a short days 0 to 3 run with one or two new players before Gate C.

## 7. Risks

| Risk | What could happen | Answer |
|---|---|---|
| Phase 2 grows too big | The farm, store and daily loop each invite more features | Build only what days 0 to 3 and Gate C need; everything else goes on a Phase 3 list |
| The farm screen is slow on the A30s | Home screen below 30 fps | Its own light scene (decision 1), measured at the end of M2 |
| Ads or Billing SDKs break the build | Play rejects the upload (target API, 16 KB pages) | Add each SDK alone, upload a test build to internal testing right after |
| Economy feels wrong | Too slow (players quit) or too fast (nothing to buy) | All values in Remote Config, tuned from playtests and analytics |
| Save bugs | Lost progress, the worst possible review | Safe writes, a versioned format, and tests for update and phone change before Gate C |

## 8. Not in Phase 2

These belong to Phase 3 or later and stay out unless you decide otherwise: regions 2 and 3, the other predators, legend hunts beyond a teaser, the watch post and other modes, the full skill tree, weekly events and leaderboards, the hunting club, the farmer's-club subscription, iOS.
