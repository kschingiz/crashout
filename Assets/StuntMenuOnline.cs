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
    bool accountBusy;
    TMPro.TMP_InputField accountName;
    async void InitializeOnline()
    {
        var online = StuntOnline.Shared;
        if (online.PromptHandled && online.CanSubmit) return;
        online.PromptHandled = true;
        await online.RestoreAsync();
        if (this && (page is Page.Driver or Page.Car or Page.Stunt or Page.SignIn)) Show(page);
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
        await task;
        if (!this || page != Page.SignIn) return;
        Show(Page.SignIn);
    }
    async void SignOutOnline()
    {
        if (accountBusy) return;
        accountBusy = true; Show(Page.SignIn);
        await StuntOnline.Shared.SignOutAsync();
        accountBusy = false;
        if (this && page == Page.SignIn) Show(Page.SignIn);
    }
    async void SaveAccountName()
    {
        if (accountBusy || !accountName) return;
        string name = accountName.text;
        accountBusy = true; Show(Page.SignIn);
        await StuntOnline.Shared.RenameAsync(name);
        accountBusy = false;
        if (this && page == Page.SignIn) Show(Page.SignIn);
    }
    void OpenLeaderboard(bool reset = true)
    {
        if (reset) { boardStunt = Array.IndexOf(stuntOrder, SelectedStunt); metric = StuntOnline.PrimaryMetric(SelectedStunt); boardOffset = 0; }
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
        if (metric != StuntLeaderboardMetric.Match) metric = StuntOnline.PrimaryMetric(stuntOrder[boardStunt]);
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
            bool guestOnly = !online.AccountFeaturesEnabled;
            Plate("DarkTab", 960, guestOnly ? 530 : 550, 1320, guestOnly ? 680 : 820);
            Label("ACCOUNT", 960, 245, 1150, 100, 86);
            Label(online.IsSignedIn ? "SIGNED IN" : "GUEST PROFILE", 960, 330, 1100, 60, 42);
            Label(online.PlayerName, 960, 405, 1100, 75, 64).richText = false;
            string description = guestOnly ? (online.CanSubmit ? "Your scores can appear in the global rankings.\nYour guest profile is saved on this device." : "Playing offline. Your local records are saved.\nGlobal rankings will be available when online services are ready.") : online.IsSignedIn ? "Your profile is linked to an account.\nYour new scores can appear in the global rankings." : online.CanSubmit ?
                "Your guest scores can appear in the global rankings.\nSign in to protect your profile across devices." :
                "Playing offline. Your local records are saved.\nGlobal rankings will be available when online services are ready.";
            Label(description, 960, 510, 1120, 100, 40);
            if (guestOnly)
            {
                OnlineButton("BACK", 960, 670, 650, CloseSignIn);
                Label(online.Message, 960, 780, 1120, 80, 33);
                return;
            }
            if (!online.IsSignedIn)
            {
                var signIn = Plate("OrangeTab", 960, 670, 650, 100);
                signIn.gameObject.name = "SIGN IN";
                Click(signIn, AttemptSignIn);
                signIn.GetComponent<UnityEngine.UI.Button>().interactable = !online.SigningIn;
                Label(online.SigningIn ? "SIGNING IN…" : "SIGN IN", 960, 667, 590, 90, 66);
            }
            else
            {
                Label("PUBLIC NAME", 850, 575, 580, 24, 29);
                var input = Plate("DarkTab", 850, 625, 580, 76);
                accountName = input.gameObject.AddComponent<TMPro.TMP_InputField>();
                accountName.targetGraphic = input;
                accountName.textViewport = input.rectTransform;
                var text = Label("", 960, 540, 520, 66, 42, input.rectTransform);
                text.richText = false; text.alignment = TextAlignmentOptions.Left;
                accountName.textComponent = text; accountName.characterLimit = 30;
                accountName.text = online.PlayerName.Split('#')[0];
                accountName.interactable = !accountBusy;
                input.raycastTarget = true;
                accountName.onSubmit.AddListener(_ => SaveAccountName());
                OnlineButton("SAVE NAME", 1300, 625, 260, SaveAccountName, !accountBusy);
                OnlineButton("SIGN OUT", 960, 725, 650, SignOutOnline, !accountBusy);
            }
            OnlineButton(online.SigningIn ? "CANCEL SIGN-IN" : "BACK", 960, 815, 650, CloseSignIn);
            Label(online.Message, 960, 910, 1120, 80, 33);
            return;
        }
        OnlineButton("ACCOUNT", 1745, 100, 258, () => OpenSignIn(Page.Leaderboard));
        Label("GLOBAL LEADERBOARD", 960, 140, 1400, 120, 89);
        OnlineButton("<", 430, 270, 100, () => ChangeLeaderboard(-1));
        Label(stuntNames[(int)stuntOrder[boardStunt]], 960, 270, 840, 85, 64);
        OnlineButton(">", 1490, 270, 100, () => ChangeLeaderboard(1));
        var metrics = new[] { StuntOnline.PrimaryMetric(stuntOrder[boardStunt]), StuntLeaderboardMetric.Match };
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
                name.richText = false; name.alignment = TextAlignmentOptions.Left; name.overflowMode = TextOverflowModes.Truncate;
                Label(row.score.ToString(metric == StuntLeaderboardMetric.Measurement ? "0.0" : "0.#", CultureInfo.InvariantCulture), 1450, y, 270, 43, 37);
            }
        }
        if (!string.IsNullOrEmpty(boardMessage)) Label(boardMessage, 960, 630, 1200, 160, 43);
        OnlineButton("< PREVIOUS", 455, 900, 330, () => { boardOffset = Mathf.Max(0, boardOffset - 8); LoadLeaderboard(); }, !boardLoading && boardOffset > 0);
        OnlineButton("REFRESH", 960, 900, 330, LoadLeaderboard, !boardLoading);
        OnlineButton("NEXT >", 1465, 900, 330, () => { boardOffset += 8; LoadLeaderboard(); }, !boardLoading && boardPage != null && boardOffset + 8 < boardPage.total);
        OnlineButton("< BACK", 320, 990, 300, Back);
        Label((online.IsSignedIn ? "SIGNED IN · " : "GUEST · ") + online.PlayerName, 1100, 990, 1150, 70, 32).richText = false;
    }
}
