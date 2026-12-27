# Global leaderboards: configuration still required

The release menu contains six stunts. Free Fall remains in source as a deferred prototype, but is absent from the menu, Android/Web build scripts, and release build scenes.

## Included code

- Authentication 3.9.1, Leaderboards 2.4.1 and their Core dependency, installed with Unity Package Manager.
- `StuntOnline`: optional account consent, guest reads, submission eligibility, and board IDs.
- `StuntUgsBackend`: official SDK integration, separate guest/account profiles, browser sign-in, cached-account restoration and serialized service operations.
- `StuntMenuOnline`: startup account choice, guest browsing, per-stunt/per-record boards, pagination, refresh, sign-in and sign-out.
- `StuntLeaderboardPopup`: automatically shows two ranking tabs after a signed-in result. Reads wait for score submission, then show ten rows in one compact table: ranks 1–10 for a player in the top five, otherwise the top three plus seven nearby entries, filling from the available side at the edges. A divider appears only where ranks are skipped; boards with fewer than ten entries use empty slots. The player is highlighted and duplicate player IDs appear once. Next Round advances the match, Play Again restarts after round three, and Main Menu returns to stunt selection. The rankings popup has no manual refresh button; rankings load automatically after submission. Global Rankings reopens the popup from the normal result controls.
- `StuntBowling`: captures identity at round start. Three-round totals qualify only if all rounds began with the same signed-in account. Duplicate result callbacks do not submit twice.

`Assets/Resources/StuntOnlineSettings.asset` is disabled by default. No online requests, fabricated scores, API keys or dashboard resources are included in this unconfigured state. Local records continue to work. Guest records are never queued for later upload. A failed submission leaves the local record intact; this first version does not queue retries.

## Connect UGS later

1. Link the project in Unity Project Settings > Services. Choose the target Unity cloud project and environment.
2. Enable Authentication and configure Unity Player Accounts in the Dashboard. Complete the Player Accounts client configuration in the Editor, including Android application redirects/deep links for this package ID and the supported platforms. The sign-in flow opens the system browser; do not embed service-account keys or secrets in the game.
3. Create the following all-time leaderboards in that environment. Use descending order and **keep the best/highest score**, rather than summing submissions. Disable buckets so a guest can read without first submitting a score. Do not enable automatic resets for these all-time records.

The 12 `.lb` resources under `Assets/UGS/Leaderboards` are ready for the Deployment Window. They all import with descending order, `keepBest`, no buckets, and no resets. Deploy these resources to the selected environment after linking the project; they have not been deployed yet. UGS stores one entry per player ID per board, and `keepBest` prevents a lower subsequent score from replacing it.

| Stunt | Best single result | Best 3-round total |
| --- | --- | --- |
| Football | `crashout_football_round` | `crashout_football_match` |
| High Jump | `crashout_highjump_jump` | `crashout_highjump_match` |
| Long Jump | `crashout_longjump_jump` | `crashout_longjump_match` |
| Bowling | `crashout_bowling_round` | `crashout_bowling_match` |
| Darts | `crashout_darts_round` | `crashout_darts_match` |
| Ring of Fire | `crashout_ringoffire_round` | `crashout_ringoffire_match` |

High/Long Jump use distance/height as their single-result board. The extra global round-score board previously considered for those stunts is no longer submitted or shown. Local record fields remain compatible.

4. Set the matching environment and enable `enabledForPlayers` on the settings asset only after configuration is ready.
5. Validate on an Android device: browser success, browser cancellation/return, offline fallback, guest reads, cached account restoration, sign-out, each board's ordering, and signed-in score submission. Test that a guest round cannot enter the match leaderboard after later sign-in.

## Before making competitive rankings live

This task adds client code and UI; no cloud resources were deployed. `StuntUgsBackend.SubmitAsync` currently calls the Leaderboards SDK directly. Its account-only check prevents accidental guest submissions through this game, but is not server-side enforcement or score verification. Before enabling public competitive submissions, route this method through trusted server logic which checks linked identity and validates score eligibility, then deny direct player score writes. Local save files must not be used as proof of competitive scores.

Complete the UGS notification/account-management requirements for the enabled services before launch. Player Accounts provides its account-management flow; service data deletion needs to cover leaderboard data too.

## Checks

`AgentScripts/CheckPersonalLeaderboard.cs` checks ranks #1–#7/#500/#799/#800, overlap removal, two tabs, submission-before-read, lower-score replacement, offline retry and imported board settings. Its preview uses Editor-only fixture data.

`AgentScripts/CheckStuntOnline.cs` checks guest access, account gating, cancellation, sign-out, account changes, invalid values, no retroactive uploads, real round carry and duplicate results. Menu checks cover the startup prompt, decline, unavailable state, guest navigation and the six visible stunts. Its `Preview` method uses test data only in the Editor; those fixtures are outside Assets and are not included in builds.

## Official references consulted

- [How Authentication works](https://docs.unity.com/en-us/authentication/how-authentication-works)
- [Sessions and cached players](https://docs.unity.com/en-us/authentication/session-management)
- [Unity Player Accounts](https://docs.unity.com/en-us/authentication/unity-player-accounts)
- [Leaderboards Unity SDK tutorial](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk)
- [Get scores and pagination](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk/get-score)
- [Add a score](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk/add-new-score)

- [Player-centered score ranges](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk/get-range-score-player-centered)
