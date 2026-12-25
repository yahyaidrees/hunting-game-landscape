# Google Play's privacy forms: what to enter

Answers for the first version with ads, purchases and the cloud save, for whoever fills in Play Console. They follow what the game and its libraries (Firebase, AppLovin MAX, Google AdMob, Unity Ads, Google Play Games) send. Checked against Google's, Unity's and AppLovin's own pages on 24 and 25 December 2026.

All of it is on the **App content** page of Play Console, in the menu under Policy and programs.

## When to change them

Google keeps **one** set of answers for all versions of the app that players can get. A version on the internal test track needs none. So:

1. Leave the old game's answers alone while the new version is on the internal test track only.
2. Enter the answers below when the new version goes to a closed, open or production track.

## 1. Privacy policy

The text is in [PrivacyPolicy.html](PrivacyPolicy.html), as a finished web page.

1. **Fill in the four yellow places:** the date, the contact e-mail (twice) and the postal address (the one Google Play shows for your developer account). The age in the text is 16; section 5 below says why.
2. **Check the promises in it.** They bind you:
   - a player who writes gets an answer within 30 days
   - players' e-mails are deleted after a year at the latest
   - statistics about single installations are kept for 14 months at most. Set this in Google Analytics: Admin > Data retention > 14 months
3. **Publish it.** The best place is the address the old game's policy has now, because the listing already points there. The page must open without signing in, from every country, and must not be a PDF or a page that visitors can edit.
4. **Enter the address in two places:** in Play Console under Privacy policy, and in the game, in `Assets/_Game/Data/Settings/Resources/PrivacyConfig.asset`, field Policy Url. Settings > Privacy then shows a link to it. Google asks for both.

If the page ever moves, the Remote Config value `privacy_policy_url` corrects the address in versions that are already on phones.

## 2. Data safety

### The first questions

| Question | Answer |
|---|---|
| Does your app collect or share any of the required user data types? | Yes |
| Is all of the user data collected by your app encrypted in transit? | Yes |
| Which ways of creating an account does the app have? | None: players cannot create an account. (They can connect Google Play Games, but that account is Google's, not ours) |
| If it then asks whether players can log in with accounts made outside the app | Yes: Google Play Games, to keep their progress. The game works without it |
| Do you provide a way for users to request that their data is deleted? | Yes. If it asks for a web address: the policy's address with `#delete` at the end |

### The data types

Tick these nine and nothing else. For **the first eight** the answers are the same:

- **Collected** and **Shared**: tick both
- **Processed ephemerally:** No
- **Required or optional:** Data collection is required

Only the purposes differ. Tick the same ones for "collected" and for "shared":

| Group | Data type | App functionality | Analytics | Advertising or marketing | Fraud prevention, security, and compliance |
|---|---|---|---|---|---|
| Location | Approximate location | ✔ | ✔ | ✔ | ✔ |
| Personal info | User IDs | ✔ | | | |
| Financial info | Purchase history | | ✔ | ✔ | |
| App activity | App interactions | | ✔ | ✔ | ✔ |
| App activity | Other actions | ✔ | ✔ | ✔ | ✔ |
| App info and performance | Crash logs | | ✔ | ✔ | ✔ |
| App info and performance | Diagnostics | ✔ | ✔ | ✔ | ✔ |
| Device or other IDs | Device or other IDs | ✔ | ✔ | ✔ | ✔ |
| App activity | Other user-generated content | ✔ | | | |

**The ninth, Other user-generated content, is different:**

- **Collected** only, not Shared
- **Processed ephemerally:** No
- **Required or optional:** Users can choose whether this data is collected

### Why these answers

- **"Shared"** is for the ad companies, which also use the data for themselves. Firebase works for us only and would not count as sharing.
- **"Required", although the game has switches:** Google allows "optional" only when every player everywhere can switch the collection off. Ads that are not personal still send some data, and Unity Ads and AdMob collect play time and crash data for themselves.
- **The cloud save** puts the farm into the player's own Google account, where we cannot see it. Google's page about Play Games still asks developers to count what the game stores there. That is why Other actions has App functionality (the player's progress) and why the ninth type is there (the dog's name, which the player types).
- **User IDs** is there because Unity names it for Unity Ads. It also covers the number of the player's Google Play Games profile.
- **Not ticked, although you might expect it:** card details (Google Play takes the payment, we never see them), photos (the trail camera's pictures never leave the phone, and the picture beside a stored farm is drawn by the game), names (the player's name in Google Play Games is only shown on their own phone).
- **AppLovin has no page with answers for this form.** What its privacy policy lists fits the first eight types.

## 3. Ads

Does your app contain ads? **Yes.**

## 4. Advertising ID

Does your app use an advertising ID? **Yes.** Tick Analytics, Advertising or marketing, and Fraud prevention, security, and compliance.

## 5. Target audience and content

Tick **Ages 16-17** and **Ages 18 and over**. This is a recommendation, the decision is yours.

- **Never tick a group under 13.** Google's Families rules would then apply, and AppLovin may not be used in apps for children.
- **Ages 13-15** would bring in players who may not consent for themselves in some European countries.
- **Only 18 and over** is the most careful choice, because Google says 16-17 can count as children in some countries. It does not lock younger players out by itself. If you choose it, change 16 to 18 in the privacy policy.

## 6. If Google asks about a foreground service

The app carries the permission "foreground service, data sync". It comes from Google's own library that unpacks downloaded parts of the game, not from our code. Google's help does not say whether that needs a declaration. If Play Console asks for one, tell the agent: it needs a short text and a video, or the permission can be taken out.

## 7. Before real ads can show

The game has the real ad library (AppLovin MAX) and Google's real consent form. They need the settings below in your accounts.

**Until the message in step 1 is published, a phone may show no ads at all, in any country.** The game waits for Google's answer before it loads one.

### Step 1: the consent message, in AdMob

Under Privacy & messaging > European regulations:

1. Create a message for the app with the three buttons Consent, Do not consent and Manage options.
2. Add all ad partners the game uses: AppLovin, Unity Ads and Google.
3. In the settings of European regulations, switch on consent mode for advertising **and** for analytics. The game's statistics wait for that second answer.
4. Publish the message.

### Step 2: the two ad units, in AppLovin

The game uses the old game's two ad units. Look under MAX > Manage > Ad Units whether they are still there, and whether Google AdMob is still switched on in both:

| Ad | Ad unit ID |
|---|---|
| For a reward | `299c94ab4459a918` |
| Between hunts | `ddc407766f89e4bf` |

If one is gone, create a new one for the Android app `com.MetaphaseGames.PredatorHunting` and give the agent its ID. It belongs in `Assets/_Game/Data/Economy/Resources/AdsConfig.asset`.

### Step 3: Unity Ads, the third network

1. In Unity's Monetization dashboard, open the project and then Settings. Under Mediation Partner choose AppLovin MAX and save.
2. Under Placements, make two new placements with the setup **Bidding**: one rewarded, one interstitial. An old "waterfall" placement does not work here.
3. In AppLovin, open each of the two ad units, switch on Unity Ads, enter Unity's Game ID and the ID of the matching placement, and save.

### Step 4: app-ads.txt, on your website

This small text file says which companies may sell ads in your game. Without it some buyers do not bid. Your old game may already have one: then add only the lines that are missing.

1. Copy the lines from each company:
   - AppLovin: Account > General > App-ads.txt Info
   - Google: in AdMob, Apps > View all apps > app-ads.txt
   - Unity: in the Monetization dashboard, Setup > Organization Settings > Show full list
2. Put them into one file, `app-ads.txt`, at the top level of the website that your Play listing names (`https://your-site/app-ads.txt`).

### Step 5: your test phone

Never tap a real ad in your own game: ad companies close accounts for it. Before the first build with ads:

1. On the phone, open Android's settings, then Google (or Privacy), then Ads, and copy the advertising ID.
2. In AppLovin, open MAX > Mediation > Manage > Test Mode, press Add Test Device, enter a name and that ID, choose a network and save.

The phone then gets test ads only.

## 8. Before the cloud save works

The game can save a player's farm in their Google Play Games account. Google needs these settings first, all in Play Console. The menu for steps 1 to 5 is Grow users > Play Games Services > Setup and management.

### Step 1: the Play Games project

1. Open **Configuration**. To the question whether the game already uses Google APIs, answer **"Yes, my game already uses Google APIs"**, choose the game's Firebase project from the list and press Use.
2. If it asks for the "Google Play Games Services API", switch that on in Google Cloud for the same project.
3. The page now shows the **Project ID** under the game's name: digits only. **Send that number to the agent.** It is public, not a secret, and belongs in `Assets/_Game/Data/Settings/Resources/CloudConfig.asset`. Until it is there, the game has no cloud save at all.

### Step 2: the consent screen and two credentials

On the same page, under Credentials:

1. Press **Configure** beside the consent screen. The list of scopes must have `games` and `games_lite`. Publish it at once: neither needs a check by Google.
2. Press **Add credential**, choose Android, then **Create OAuth client**. In Google Cloud choose Android, enter the package name `com.MetaphaseGames.PredatorHunting` and a SHA-1 fingerprint. Back in Play Console choose the new one from the list and save.
3. Do this twice, because Google signs the game with another key than this PC does:

   | For | SHA-1 fingerprint |
   |---|---|
   | The game from Google Play, test tracks included | In Play Console, on the App signing page (under Test and release): the one of the **app signing key**, not of the upload key |
   | Test builds put on a phone by cable | `34:4F:09:C5:FA:0F:C9:19:5A:96:5A:D9:88:D2:D7:42:8D:CE:8F:5A` |

### Step 3: Saved Games

Under Configuration, press **Edit properties**, switch **Saved Games** to **ON** and save. Google may take up to 24 hours until it works.

### Step 4: testers

Under **Testers**, press Add testers and enter the Google addresses of everyone who tests, **your own included**. Until step 5 nobody else can connect.

### Step 5: publish it, before the game

For this Google wants the description, the category and the pictures filled in under Edit properties, as in the store listing. Then open **Publishing** and follow it. Do it at least two hours before a version with the cloud save goes to players.

## 9. When a player asks about their data

The player sends the support number from Settings > Privacy. To delete that player's data:

1. Google Analytics > Explore > User explorer.
2. Find the number in the list and open it.
3. Press "Delete user" at the top right. This cannot be undone.

The data leaves the reports within 24 hours and is gone for good within 63 days. For a copy instead, export what the same page shows. You need at least the Editor role there.

A farm in Google Play Games is out of your reach: only the player can delete it. The policy says how.

## What will change these answers

| Change | What to do |
|---|---|
| The first version goes out without the cloud save (no number in `CloudConfig.asset`) | Leave out Other user-generated content, and App functionality on Other actions. In the policy, leave out what it says about Google Play Games |
| Purchase checks on a server, planned before the soft launch | Add App functionality and Fraud prevention to Purchase history, and a sentence to the policy |
| A test version with the questions after each hunt goes to a closed or open track | Add Analytics to Other user-generated content |
| The purchases package (Unity IAP) goes from 5.3.1 to 5.4 or newer | It then sends every purchase to Unity, also before a yes: do not, or ask first and add Unity's part to the policy and to Purchase history |
| A new ad network or any other library that sends data | Check its own page for this form, and add it to the policy's list |
