# Global leaderboards: configuration still required

The release menu contains six production stunts. Normal Android/Web builds exclude Free Fall. The separate Free Fall Demo APK includes its prototype scene and adds a demo button in stunt selection; its scores remain local and do not use UGS leaderboards.

## Guest-only release

`allowAccountSignIn` is disabled on `Assets/Resources/StuntOnlineSettings.asset`. This release automatically creates/restores guest sessions, generates persistent names and submits guest scores when UGS is connected. The Account button shows guest information only; sign-in, sign-out and name editing are hidden and their service methods are disabled. No external provider setup is needed for this release.

Cached player identities are preserved rather than deleted or unlinked. The account-linking implementation stays in source for a later release; enable its feature flag only after provider configuration and device testing. Guest accounts have no cross-device/reinstall recovery.

## Included code

- Authentication 3.9.1, Leaderboards 2.4.1 and their Core dependency, installed with Unity Package Manager.
- `OnlineService`: persistent guest names, guest/linked submissions, identity eligibility, public-name validation, and board IDs.
- `UgsBackend`: official SDK integration, automatic cached guest/linked sessions, random UGS names, guest-to-account linking, existing-account switching, browser sign-in and serialized service operations.
- `MainMenu.Online.cs`: a top-right Account button replaces the old round-count badge. Its popup shows name and guest/linked status, guest sign-in, linked-account public-name editing, and sign-out. Startup initializes a guest session without forcing a login popup.
- `LeaderboardPopup`: automatically shows two ranking tabs after a guest or linked-account result. Reads wait for score submission, then show ten rows in one compact table: ranks 1–10 for a player in the top five, otherwise the top three plus seven nearby entries, filling from the available side at the edges. A divider appears only where ranks are skipped; boards with fewer than ten entries use empty slots. The player is highlighted and duplicate player IDs appear once. Next Round advances the match, Play Again restarts after round three, and Main Menu returns to stunt selection. The rankings popup has no manual refresh button; rankings load automatically after submission. Global Rankings reopens the popup from the normal result controls.
- `StuntManager`: captures identity at round start. Three-round totals qualify only when all rounds belong to the same UGS player ID. Linking a guest to a new account keeps that ID and remains eligible; switching to another account excludes the mixed match. Initial guest setup may finish during round one without losing eligibility. Duplicate result callbacks do not submit twice.

`Assets/Resources/StuntOnlineSettings.asset` is disabled by default. No online requests, fabricated scores, API keys or dashboard resources are included in this unconfigured state. Local records continue to work. Connected guest rounds are submitted automatically. Offline local records are never uploaded retroactively. A failed submission leaves the local record intact; this first version does not queue retries.

## Connect UGS later

The project currently has no Cloud Project ID, and `enabledForPlayers` is off. Authentication 3.9.1, Leaderboards 2.4.1, Core 1.19.1 and Deployment 1.8.1 are already installed. No additional packages or client code are needed for the guest leaderboard test.

1. Sign in to [Unity Cloud](https://cloud.unity.com). Select the organization that owns the game. Open **Home > Projects > Create project**, name it **Crashout**, complete the requested project details, and create it. If you already created a cloud project for this game, use that one.
2. In the Unity Editor, open **Edit > Project Settings > Services**. Choose **Use an existing Unity project ID**, select the same organization and cloud project, then click **Link project ID**. Confirm that a project ID appears.
3. In the cloud project's **Development > Products**, open **Authentication** and complete any initial setup shown. This release uses anonymous guest authentication, which the code already performs automatically. No Google, Apple or Unity Player Accounts provider configuration is needed. Leave `allowAccountSignIn` off.
4. Open **Leaderboards** from **Development > Products** and complete any initial setup shown. Use the **production** environment for the following steps, matching the game's settings asset.
5. In Unity, open **Services > Deployment**. Select **production** in its environment selector. Select all 12 `.lb` files from `Assets/UGS/Leaderboards` and click **Deploy Selected**. Wait for every file to report a successful deployment. Do not rename these files: their filenames become the IDs used by the game. These files already specify descending order and `keepBest`; they have no buckets or automatic resets.
6. In the Dashboard, open **Leaderboards > Overview**, select **production**, and confirm these exact IDs exist:

| Stunt | Best single result | Best 3-round total |
| --- | --- | --- |
| Football | `crashout_football_round` | `crashout_football_match` |
| High Jump | `crashout_highjump_jump` | `crashout_highjump_match` |
| Long Jump | `crashout_longjump_jump` | `crashout_longjump_match` |
| Bowling | `crashout_bowling_round` | `crashout_bowling_match` |
| Darts | `crashout_darts_round` | `crashout_darts_match` |
| Ring of Fire | `crashout_ringoffire_round` | `crashout_ringoffire_match` |

If creating boards manually instead, use **Add Leaderboard**, the exact ID above, **Descending** sorting, **Keep Best** updates, no buckets, and no scheduled resets. Do not use a sum or latest-score strategy. High/Long Jump single-result boards store height/distance; match boards store the game's three-round score total.

7. In the Unity Project window, select `Assets/Resources/StuntOnlineSettings.asset`. In the Inspector, turn **Enabled For Players** on, leave **Allow Account Sign In** off, and set **Environment** to `production`. Save. If you use another environment, change both the deployment destination and this field to that same name.
8. Stop and restart Play Mode from `MainMenu`. Wait for `[Online] Player session ready.` in the Console. Finish a Bowling round, then check for `[Online] Round score submission completed.` and your row in `crashout_bowling_round` in the Dashboard. Complete all three rounds to populate `crashout_bowling_match`. Test another lower result: the higher record should remain. Repeat with both jump measurement boards and the other stunts.
9. Build a new Android APK after linking and enabling online play. Install it as an update, complete a round, restart the app, and confirm that the guest identity and best score remain. The APK built before these steps remains configured for offline/local records.

If initialization fails, first check the project link and internet access. If submissions fail, check the exact board ID, target environment, and all 12 deployment results. Old offline scores are not uploaded retroactively, and failed submissions are not queued for retry.

Guest accounts have no cross-device/reinstall recovery. For a later account-sign-in release, configure Unity Player Accounts and Android browser redirects before enabling `allowAccountSignIn`.

## Guest and account identity

A guest receives a cached anonymous UGS player ID and a generated public name. The unconfigured/offline UI has a persistent local generated guest name. Signing into a new Unity Player Account uses `LinkWithUnityAsync` to preserve the guest's ID and rankings. The Account popup lets a linked player replace the generated name with their chosen public name; email addresses are never used as public names.

If the chosen Unity account already owns a different UGS player, sign-in switches to that existing account. The original guest credentials and records are retained on the guest profile, and the UI explicitly reports that those records are separate. This version does **not** merge two existing UGS player IDs. A secure server-side best-record merge and guest-entry cleanup remains required before promising that transfer; do not use force-link to overwrite an existing account.

Signing out clears only the linked profile's active/cached credentials and creates or restores an anonymous guest profile. An anonymous-only profile's credentials are never cleared. Guest identities are not recoverable across reinstalls/devices until linked to an account.

## Before making competitive rankings live

This task adds client code and UI; no cloud resources were deployed. `UgsBackend.SubmitAsync` currently calls the Leaderboards SDK directly. Its identity checks keep rounds associated with the correct guest or linked player, but are not server-side score verification. Before enabling public competitive submissions, route this method through trusted server logic which accepts authenticated guest/linked identities and validates score eligibility, then deny direct player score writes. Local save files must not be used as proof of competitive scores.

Complete the UGS notification/account-management requirements for the enabled services before launch. Player Accounts provides its account-management flow; service data deletion needs to cover leaderboard data too.

## Checks

`AgentScripts/CheckPersonalLeaderboard.cs` checks ranks #1–#7/#500/#799/#800, overlap removal, two tabs, submission-before-read, lower-score replacement, offline retry and imported board settings. Its preview uses Editor-only fixture data.

`AgentScripts/CheckStuntOnline.cs` checks guest submissions, identity/name persistence, linking, public-name validation, cancellation, logout to guest, existing-account switching, invalid scores, no retroactive uploads, real round carry, late initialization and duplicate results. Menu checks cover automatic guest startup, the top-right Account button, guest/linked popup states, saving a public name, sign-out and return navigation. Its `Preview` method uses test data only in the Editor; those fixtures are outside Assets and are not included in builds.

## Official references consulted

- [How Authentication works](https://docs.unity.com/en-us/authentication/how-authentication-works)
- [Sessions and cached players](https://docs.unity.com/en-us/authentication/session-management)
- [Unity Player Accounts](https://docs.unity.com/en-us/authentication/unity-player-accounts)
- [Leaderboards Unity SDK tutorial](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk)
- [Get scores and pagination](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk/get-score)
- [Add a score](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk/add-new-score)

- [Player-centered score ranges](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk/get-range-score-player-centered)

- [Authentication approaches and anonymous linking](https://docs.unity.com/en-us/authentication/approaches-to-authentication)
- [Player-name management](https://docs.unity.com/en-us/authentication/player-name-management)
