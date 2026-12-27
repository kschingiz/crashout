using System;
using System.Globalization;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public sealed partial class StuntMenu
{
    Page onlineReturn;
    StuntLeaderboardMetric metric;
    int boardStunt, boardOffset, onlineRequest;
    StuntLeaderboardPage boardPage;
    bool boardLoading;
    string boardMessage;
    async void OfferStartupSignIn()
    {
        var online = StuntOnline.Shared;
        if (online.PromptHandled) return;
        online.PromptHandled = true;
        await online.RestoreAsync();
        if (this && !online.CanSubmit) OpenSignIn(page);
        else if (this && page is Page.Driver or Page.Car or Page.Stunt) Show(page);
    }
    void OnlineButton(string title, float x, float y, float width, Action action, bool enabled = true)
    {
        var plate = Plate("DarkTab", x, y, width, 76);
        plate.gameObject.name = title;
        Click(plate, action);
        plate.GetComponent<UnityEngine.UI.Button>().interactable = enabled;
        Label(title, x, y - 2, width - 30, 68, 42);
    }
    void OpenSignIn(Page returnTo)
    {
        onlineReturn = returnTo;
        Show(Page.SignIn);
    }
    void CloseSignIn()
    {
        StuntOnline.Shared.CancelSignIn();
        if (onlineReturn == Page.Leaderboard) OpenLeaderboard(false);
        else Show(onlineReturn);
    }
    async void AttemptSignIn()
    {
        var task = StuntOnline.Shared.SignInAsync();
        Show(Page.SignIn);
        bool signedIn = await task;
        if (!this || page != Page.SignIn) return;
        if (signedIn) CloseSignIn(); else Show(Page.SignIn);
    }
    async void SignOutOnline()
    {
        await StuntOnline.Shared.SignOutAsync();
        if (this && page == Page.SignIn) Show(Page.SignIn);
    }
    void OpenLeaderboard(bool reset = true)
    {
        if (reset) { boardStunt = Array.IndexOf(stuntOrder, SelectedStunt); metric = StuntLeaderboardMetric.Round; boardOffset = 0; }
        LoadLeaderboard();
    }
    async void LoadLeaderboard()
    {
        int request = ++onlineRequest;
        boardLoading = true; boardPage = null; boardMessage = "LOADING SCORES…";
        Show(Page.Leaderboard);
        var result = await StuntOnline.Shared.ReadAsync(stuntOrder[boardStunt], metric, boardOffset);
        if (!this || request != onlineRequest || page != Page.Leaderboard) return;
        boardLoading = false; boardPage = result;
        boardMessage = result == null ? StuntOnline.Shared.Message : result.rows.Count == 0 ? "No scores yet. Be the first to set a record." : "";
        Show(Page.Leaderboard);
    }
    void ChangeLeaderboard(int direction)
    {
        boardStunt = (boardStunt + direction + stuntOrder.Length) % stuntOrder.Length;
        if (metric == StuntLeaderboardMetric.Measurement && !StuntOnline.HasMeasurement(stuntOrder[boardStunt])) metric = StuntLeaderboardMetric.Round;
        boardOffset = 0; LoadLeaderboard();
    }
    void DrawOnline(Page next)
    {
        var online = StuntOnline.Shared;
        Plate("SteelRail", 960, 40, 5000, 80);
        Plate("SteelRail", 960, 1058, 5000, 44);
        Plate("CrashoutLogo", 85, 44, 80, 80);
        Plate("Wordmark", 293, 49, 320, 78);
        if (next == Page.SignIn)
        {
            Plate("DarkTab", 960, 550, 1320, 820);
            Label(online.CanSubmit ? "YOU'RE IN" : "TAKE YOUR PLACE", 960, 260, 1150, 110, 86);
            Label(online.CanSubmit ? "SIGNED IN · " + online.PlayerName : "SIGN IN TO JOIN THE GLOBAL LEADERBOARDS", 960, 370, 1100, 70, 46).richText = false;
            Label(online.CanSubmit ? "New scores from your games can appear in the world rankings." :
                "Playing as a guest? Your records are saved on this device only.\nThey won't be recorded on the global leaderboards.\nYou can still browse the rankings without signing in.", 960, 490, 1120, 170, 40);
            if (!online.CanSubmit)
            {
                var signIn = Plate("OrangeTab", 960, 660, 650, 100);
                signIn.gameObject.name = "SIGN IN";
                Click(signIn, AttemptSignIn);
                signIn.GetComponent<UnityEngine.UI.Button>().interactable = !online.SigningIn;
                Label(online.SigningIn ? "SIGNING IN…" : "SIGN IN", 960, 657, 590, 90, 66);
            }
            else OnlineButton("SIGN OUT", 960, 660, 650, SignOutOnline);
            OnlineButton(online.CanSubmit ? "BACK" : "CONTINUE AS GUEST", 960, 780, 650, CloseSignIn);
            Label(online.Message, 960, 885, 1120, 80, 33);
            return;
        }
        Label("GLOBAL LEADERBOARD", 960, 140, 1400, 120, 89);
        OnlineButton("<", 430, 270, 100, () => ChangeLeaderboard(-1));
        Label(stuntNames[(int)stuntOrder[boardStunt]], 960, 270, 840, 85, 64);
        OnlineButton(">", 1490, 270, 100, () => ChangeLeaderboard(1));
        var metrics = StuntOnline.HasMeasurement(stuntOrder[boardStunt]) ?
            new[] { StuntLeaderboardMetric.Round, StuntLeaderboardMetric.Match, StuntLeaderboardMetric.Measurement } :
            new[] { StuntLeaderboardMetric.Round, StuntLeaderboardMetric.Match };
        for (int i = 0; i < metrics.Length; i++)
        {
            var value = metrics[i]; float x = 960 + (i - (metrics.Length - 1) / 2f) * 440;
            var button = Plate(value == metric ? "OrangeTab" : "DarkTab", x, 365, 420, 72);
            Click(button, () => { metric = value; boardOffset = 0; LoadLeaderboard(); });
            Label(value == StuntLeaderboardMetric.Round ? "BEST ROUND" : value == StuntLeaderboardMetric.Match ? "3-ROUND TOTAL" : "BEST JUMP", x, 363, 380, 64, 38);
        }
        Plate("DarkTab", 960, 633, 1440, 440);
        Label("RANK", 370, 445, 160, 54, 33);
        Label("PLAYER", 880, 445, 770, 54, 33).alignment = TextAlignmentOptions.Left;
        Label(metric == StuntLeaderboardMetric.Measurement ? "METRES" : "SCORE", 1450, 445, 270, 54, 33);
        if (boardPage != null)
        {
            for (int i = 0; i < boardPage.rows.Count; i++)
            {
                var row = boardPage.rows[i]; float y = 495 + i * 45;
                Label(row.rank.ToString(), 370, y, 150, 43, 35);
                var name = Label((string.IsNullOrWhiteSpace(row.name) ? "PLAYER" : row.name) + (row.playerId == online.PlayerId ? "  · YOU" : ""), 880, y, 770, 43, 37);
                if (row.playerId == online.PlayerId) name.color = new Color(1f, .72f, .3f);
                name.richText = false; name.alignment = TextAlignmentOptions.Left; name.overflowMode = TextOverflowModes.Ellipsis;
                Label(row.score.ToString(metric == StuntLeaderboardMetric.Measurement ? "0.0" : "0.#", CultureInfo.InvariantCulture), 1450, y, 270, 43, 37);
            }
        }
        if (!string.IsNullOrEmpty(boardMessage)) Label(boardMessage, 960, 630, 1200, 160, 43);
        OnlineButton("< PREVIOUS", 455, 900, 330, () => { boardOffset = Mathf.Max(0, boardOffset - 8); LoadLeaderboard(); }, !boardLoading && boardOffset > 0);
        OnlineButton("REFRESH", 960, 900, 330, LoadLeaderboard, !boardLoading);
        OnlineButton("NEXT >", 1465, 900, 330, () => { boardOffset += 8; LoadLeaderboard(); }, !boardLoading && boardPage != null && boardOffset + 8 < boardPage.total);
        OnlineButton("< BACK", 320, 990, 300, Back);
        Label(online.CanSubmit ? "SIGNED IN · " + online.PlayerName : "Your name could be here. Sign in to submit new scores.", 980, 990, 850, 70, 32).richText = false;
        OnlineButton(online.CanSubmit ? "ACCOUNT" : "SIGN IN", 1600, 990, 300, () => OpenSignIn(Page.Leaderboard));
    }
}
