# Google Play's privacy forms: what to enter

Answers for the first version with ads and purchases, for whoever fills in Play Console. They follow what the game and its libraries (Firebase, AppLovin MAX, Google AdMob, Unity Ads) send. Checked against Google's, Unity's and AppLovin's own pages on 24 December 2026.

All of it is on the **App content** page of Play Console, in the menu under Policy and programs.

## When to change them

Google keeps **one** set of answers for all versions of the app that players can get. A version on the internal test track needs none. So:

1. Leave the old game's answers alone while the new version is on the internal test track only.
2. Enter the answers below when the new version goes to a closed, open or production track.

## 1. Privacy policy

The text is in [PrivacyPolicy.html](PrivacyPolicy.html), as a finished web page.

1. **Fill in the five yellow places:** the date, the contact e-mail (twice), the postal address (the one Google Play shows for your developer account), and the age (section 5 below).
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
| Which ways of creating an account does the app have? | None: players cannot create an account |
| Do you provide a way for users to request that their data is deleted? | Yes. If it asks for a web address: the policy's address with `#delete` at the end |

### The data types

Tick these eight and nothing else. For **every one** of them the answers are the same:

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
| App activity | Other actions | | ✔ | ✔ | ✔ |
| App info and performance | Crash logs | | ✔ | ✔ | ✔ |
| App info and performance | Diagnostics | ✔ | ✔ | ✔ | ✔ |
| Device or other IDs | Device or other IDs | ✔ | ✔ | ✔ | ✔ |

### Why these answers

- **"Shared"** is for the ad companies, which also use the data for themselves. Firebase works for us only and would not count as sharing.
- **"Required", although the game has switches:** Google allows "optional" only when every player everywhere can switch the collection off. Ads that are not personal still send some data, and Unity Ads and AdMob collect play time and crash data for themselves.
- **User IDs** is there because Unity names it for Unity Ads. The game itself has no accounts.
- **Not ticked, although you might expect it:** card details (Google Play takes the payment, we never see them), photos (the trail camera's pictures never leave the phone), names (the dog's name is not sent).
- **AppLovin has no page with answers for this form.** What its privacy policy lists fits these eight types.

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

## 7. When the real ads go in

These belong to connecting AppLovin MAX, after your key is there. In AdMob, under Privacy & messaging > European regulations:

1. Create a message for the app with the three buttons Consent, Do not consent and Manage options.
2. Add all ad partners the game uses: AppLovin, Unity Ads and Google.
3. In the settings of European regulations, switch on consent mode for advertising **and** for analytics. The game's statistics wait for that second answer.
4. Publish the message.

The game already has a place for this form and shows it at the right moment. Until then a stand-in does its job in the editor.

## 8. When a player asks about their data

The player sends the support number from Settings > Privacy. To delete that player's data:

1. Google Analytics > Explore > User explorer.
2. Find the number in the list and open it.
3. Press "Delete user" at the top right. This cannot be undone.

The data leaves the reports within 24 hours and is gone for good within 63 days. For a copy instead, export what the same page shows. You need at least the Editor role there.

## What will change these answers

| Change | What to do |
|---|---|
| Google Play Games sign-in and cloud save (M6) | Update the policy's sections "What stays on your phone" and "What the game sends", and check the account question and User IDs again |
| Purchase checks on a server, planned before the soft launch | Add App functionality and Fraud prevention to Purchase history, and a sentence to the policy |
| A test version with the questions after each hunt goes to a closed or open track | Add Other user-generated content: collected, not shared, optional, for Analytics |
| The purchases package (Unity IAP) goes from 5.3.1 to 5.4 or newer | It then sends every purchase to Unity, also before a yes: do not, or ask first and add Unity's part to the policy and to Purchase history |
| A new ad network or any other library that sends data | Check its own page for this form, and add it to the policy's list |
