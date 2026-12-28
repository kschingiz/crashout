using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public enum StuntLeaderboardMetric { Round, Match, Measurement }
public sealed class StuntLeaderboardRow
{
    public int rank;
    public string playerId, name;
    public double score;
}
public sealed class StuntLeaderboardPage
{
    public List<StuntLeaderboardRow> rows = new();
    public int total;
}
public interface IStuntOnlineBackend
{
    string PlayerId { get; }
    bool IsLinked { get; }
    string PlayerName { get; }
    Task RestoreAsync();
    Task SignInAsync(CancellationToken cancel);
    Task SignOutAsync();
    Task RenameAsync(string name);
    Task<StuntLeaderboardPage> ReadAsync(string board, int offset, int limit);
    Task SubmitAsync(string board, double score, string playerId);
    Task<StuntLeaderboardPage> ReadAroundAsync(string board, int neighbours, string playerId);
}

public sealed class StuntOnline
{
    const string ConsentKey = "Crashout.OnlineConsent";
    static StuntOnline shared;
    public static StuntOnline Shared => shared ??= Create();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => shared = null;
    static StuntOnline Create()
    {
        var settings = Resources.Load<StuntOnlineSettings>("StuntOnlineSettings");
        bool enabled = settings && settings.enabledForPlayers && !string.IsNullOrEmpty(Application.cloudProjectId);
        return new StuntOnline(enabled, enabled ? new StuntUgsBackend(settings.environment) : null, settings && settings.allowAccountSignIn);
    }
    readonly bool available;
    readonly IStuntOnlineBackend backend;
    CancellationTokenSource login;
    public bool PromptHandled { get; set; }
    public int IdentityVersion { get; private set; }
    public bool AccountFeaturesEnabled { get; }
    public bool IsSignedIn => AccountFeaturesEnabled && available && backend.IsLinked;
    public bool CanSubmit => available && !SigningIn && !string.IsNullOrEmpty(backend.PlayerId);
    public string PlayerId => available ? backend.PlayerId : null;
    public string PlayerName => !string.IsNullOrEmpty(PlayerId) ? backend.PlayerName : GuestName;
    public static string GuestName
    {
        get
        {
            const string key = "Crashout.GuestName";
            string name = PlayerPrefs.GetString(key, "");
            if (name.Length == 0) { name = "Guest-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant(); PlayerPrefs.SetString(key, name); PlayerPrefs.Save(); }
            return name;
        }
    }
    public bool SigningIn => login != null;
    public string Message { get; private set; }
    public StuntOnline(bool available, IStuntOnlineBackend backend, bool accountFeaturesEnabled = true)
    {
        this.available = available; this.backend = backend; AccountFeaturesEnabled = accountFeaturesEnabled;
        Message = available ? "" : "Global leaderboards are not available yet. Your records stay on this device.";
    }
    public async Task RestoreAsync()
    {
        if (!available) return;
        try { await backend.RestoreAsync(); Message = ""; Debug.Log("[Online] Player session ready."); }
        catch { Message = "Couldn't connect. You can keep playing offline."; }
    }
    public async Task<bool> SignInAsync()
    {
        if (!AccountFeaturesEnabled || !available || SigningIn) return false;
        string previousPlayer = PlayerId;
        var attempt = login = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        Message = "Finish signing in in your browser, or continue as a guest.";
        try
        {
            await backend.RestoreAsync();
            previousPlayer = PlayerId;
            await backend.SignInAsync(attempt.Token);
            return ConfirmSignIn(previousPlayer);
        }
        catch (OperationCanceledException)
        {
            if (IsSignedIn) return ConfirmSignIn(previousPlayer);
            Message = "Playing as a guest. New scores can still appear globally."; return false;
        }
        catch
        {
            // Account linking may have succeeded before a profile-detail request failed.
            if (IsSignedIn) return ConfirmSignIn(previousPlayer);
            Message = "Sign-in didn't finish. Try again or continue as a guest."; return false;
        }
        finally { if (previousPlayer != PlayerId) IdentityVersion++; login = null; attempt.Dispose(); }
    }
    bool ConfirmSignIn(string previousPlayer)
    {
        if (!IsSignedIn) return false;
        PlayerPrefs.SetInt(ConsentKey, 1); PlayerPrefs.Save();
        Message = previousPlayer != null && previousPlayer != PlayerId ? "Signed in to your existing account. Earlier guest scores remain on the guest profile." : "Signed in. Your guest identity and records are now protected.";
        Debug.Log("[Online] Account sign-in completed.");
        return true;
    }
    public void CancelSignIn() { login?.Cancel(); PromptHandled = true; }
    public async Task SignOutAsync()
    {
        if (!AccountFeaturesEnabled) return;
        string previous = PlayerId;
        PlayerPrefs.DeleteKey(ConsentKey); PlayerPrefs.Save();
        try
        {
            if (available) await backend.SignOutAsync();
            Message = "Signed out. You can keep playing and submitting scores as a guest.";
        }
        catch { Message = "Signed out. Guest scoring will reconnect when you're online."; }
        finally { if (previous != PlayerId) IdentityVersion++; }
    }
    public async Task<bool> RenameAsync(string name)
    {
        if (!AccountFeaturesEnabled) return false;
        name = name?.Trim();
        if (!IsSignedIn) { Message = "Sign in to change your public name."; return false; }
        if (string.IsNullOrEmpty(name) || name.Length > 30) { Message = "Choose a name with 1–30 letters, numbers, _ or -."; return false; }
        foreach (char letter in name)
            if (!char.IsLetterOrDigit(letter) && letter != '_' && letter != '-') { Message = "Use letters, numbers, _ or - without spaces."; return false; }
        try { await backend.RenameAsync(name); Message = "Public name updated."; return true; }
        catch { Message = "Couldn't update your name. Try again."; return false; }
    }
    public static StuntLeaderboardMetric PrimaryMetric(StuntMenu.Stunt stunt) => HasMeasurement(stunt) ? StuntLeaderboardMetric.Measurement : StuntLeaderboardMetric.Round;
    public static bool HasMeasurement(StuntMenu.Stunt stunt) => stunt is StuntMenu.Stunt.HighJump or StuntMenu.Stunt.LongJump;
    public static string BoardId(StuntMenu.Stunt stunt, StuntLeaderboardMetric metric)
    {
        if (stunt == StuntMenu.Stunt.FreeFall || !Enum.IsDefined(typeof(StuntMenu.Stunt), stunt)) throw new ArgumentOutOfRangeException(nameof(stunt));
        if (metric == StuntLeaderboardMetric.Measurement && !HasMeasurement(stunt)) throw new ArgumentOutOfRangeException(nameof(metric));
        string suffix = metric switch { StuntLeaderboardMetric.Round => "round", StuntLeaderboardMetric.Match => "match", StuntLeaderboardMetric.Measurement => "jump", _ => throw new ArgumentOutOfRangeException(nameof(metric)) };
        return "crashout_" + stunt.ToString().ToLowerInvariant() + "_" + suffix;
    }
    public async Task<StuntLeaderboardPage> ReadAsync(StuntMenu.Stunt stunt, StuntLeaderboardMetric metric, int offset, int limit = 8)
    {
        string board = BoardId(stunt, metric);
        if (offset < 0 || limit < 1 || limit > 100) throw new ArgumentOutOfRangeException(nameof(offset));
        if (!available) return null;
        try { var page = await backend.ReadAsync(board, offset, limit); Message = ""; Debug.Log("[Online] Leaderboard page loaded."); return page; }
        catch { Message = "Couldn't load the leaderboard. Check your connection and try again."; return null; }
    }
    public static StuntLeaderboardPage CombinePersonal(StuntLeaderboardPage top, StuntLeaderboardPage around)
    {
        var unique = new Dictionary<string, StuntLeaderboardRow>();
        foreach (var page in new[] { top, around })
            foreach (var row in page.rows)
                if (!string.IsNullOrEmpty(row.playerId) && (!unique.TryGetValue(row.playerId, out var old) || row.score > old.score)) unique[row.playerId] = row;
        var result = new StuntLeaderboardPage { total = top.total };
        result.rows.AddRange(unique.Values);
        result.rows.Sort((a, b) => a.rank.CompareTo(b.rank));
        return result;
    }
    public async Task<StuntLeaderboardPage> ReadPersonalAsync(StuntMenu.Stunt stunt, StuntLeaderboardMetric metric, string playerId)
    {
        if (!CanSubmit || PlayerId != playerId) return null;
        try
        {
            string board = BoardId(stunt, metric);
            var top = await backend.ReadAsync(board, 0, 10);
            var player = top.rows.Find(row => row.playerId == playerId);
            if (player == null)
            {
                var around = await backend.ReadAroundAsync(board, 3, playerId);
                player = around.rows.Find(row => row.playerId == playerId);
            }
            if (!CanSubmit || PlayerId != playerId) return null;
            if (player == null || player.rank <= 5) { Message = ""; return top; }
            int count = Math.Min(7, Math.Max(0, top.total - 3));
            int first = Math.Max(4, Math.Min(player.rank - 3, top.total - count + 1));
            var nearby = await backend.ReadAsync(board, first - 1, count);
            if (!CanSubmit || PlayerId != playerId) return null;
            top.rows.RemoveAll(row => row.rank > 3);
            Message = "";
            Debug.Log("[Online] Personal leaderboard loaded.");
            return CombinePersonal(top, nearby);
        }
        catch { Message = "Couldn't load your global ranking right now."; return null; }
    }
    public async Task<bool> SubmitRoundAsync(StuntMenu.Stunt stunt, float score, float measurement, float? match, string roundPlayer, string matchPlayer)
    {
        // Submit only rounds tied to this identity. Offline local records are never uploaded retroactively.
        if (!CanSubmit || roundPlayer != PlayerId || string.IsNullOrEmpty(roundPlayer) || stunt == StuntMenu.Stunt.FreeFall) return false;
        bool Valid(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        if (!Valid(score) || !Valid(measurement) || (match.HasValue && !Valid(match.Value))) return false;
        try
        {
            await backend.SubmitAsync(BoardId(stunt, PrimaryMetric(stunt)), HasMeasurement(stunt) ? measurement : score, roundPlayer);
            if (match.HasValue && matchPlayer == roundPlayer) await backend.SubmitAsync(BoardId(stunt, StuntLeaderboardMetric.Match), match.Value, roundPlayer);
            Message = "Global score submitted."; Debug.Log("[Online] Round score submission completed.");
            return true;
        }
        catch { Message = "Global score couldn't be sent."; return false; }
    }
}
