using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using UnityEngine;

public sealed class StuntUgsBackend : IStuntOnlineBackend
{
    const string GuestProfile = "crashout-guest", AccountProfile = "crashout-account", ProfileKey = "Crashout.UgsProfile";
    readonly string environment;
    readonly SemaphoreSlim gate = new(1, 1);
    bool initialized;
    public StuntUgsBackend(string environment) => this.environment = environment;
    // An expired access token does not change the cached player identity.
    public string PlayerId => initialized ? AuthenticationService.Instance.PlayerId : null;
    public bool IsLinked => PlayerId != null && !string.IsNullOrEmpty(AuthenticationService.Instance.PlayerInfo?.GetUnityId());
    public string PlayerName => initialized ? AuthenticationService.Instance.PlayerName ?? StuntOnline.GuestName : StuntOnline.GuestName;
    async Task InitializeAsync()
    {
        if (initialized) return;
        await UnityServices.InitializeAsync(new InitializationOptions().SetEnvironmentName(environment));
        initialized = true;
        string legacy = PlayerPrefs.GetInt("Crashout.OnlineConsent", 0) == 1 ? AccountProfile : GuestProfile;
        Profile(PlayerPrefs.GetString(ProfileKey, legacy));
        Debug.Log("[Online] Unity services initialized.");
    }
    void Profile(string name)
    {
        var auth = AuthenticationService.Instance;
        if (auth.Profile == name) return;
        if (auth.IsSignedIn) auth.SignOut();
        auth.SwitchProfile(name);
    }
    async Task EnsureSessionAsync()
    {
        await InitializeAsync();
        var auth = AuthenticationService.Instance;
        if (auth.Profile == AccountProfile && !auth.SessionTokenExists && !auth.IsSignedIn)
        {
            Profile(GuestProfile); PlayerPrefs.SetString(ProfileKey, GuestProfile); PlayerPrefs.Save();
        }
        if (!auth.IsAuthorized)
        {
            if (auth.IsSignedIn) auth.SignOut();
            // Cached credentials preserve the same guest or linked identity across launches.
            await auth.SignInAnonymouslyAsync();
            Debug.Log("[Online] Player session authenticated.");
        }
        if (string.IsNullOrEmpty(auth.PlayerName)) await auth.GetPlayerNameAsync();
    }
    public async Task RestoreAsync()
    {
        await gate.WaitAsync();
        try { await EnsureSessionAsync(); }
        finally { gate.Release(); }
    }
    public async Task SignInAsync(CancellationToken cancel)
    {
        await gate.WaitAsync(cancel);
        try
        {
            await EnsureSessionAsync();
            if (IsLinked) return;
            var accounts = PlayerAccountService.Instance;
            if (!accounts.IsSignedIn)
            {
                var complete = new TaskCompletionSource<bool>();
                void SignedIn() => complete.TrySetResult(true);
                void Failed(RequestFailedException error) => complete.TrySetException(error);
                accounts.SignedIn += SignedIn; accounts.SignInFailed += Failed;
                try
                {
                    using var registration = cancel.Register(() => complete.TrySetCanceled());
                    await accounts.StartSignInAsync(); await complete.Task;
                }
                finally { accounts.SignedIn -= SignedIn; accounts.SignInFailed -= Failed; }
            }
            cancel.ThrowIfCancellationRequested();
            var auth = AuthenticationService.Instance;
            string guestProfile = auth.Profile;
            try
            {
                // Linking, rather than creating a different player, preserves this guest's rankings.
                await auth.LinkWithUnityAsync(accounts.AccessToken);
            }
            catch (AuthenticationException error) when (error.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                // Keep the guest's cached credentials. Existing accounts retain their own records.
                auth.SignOut(); Profile(AccountProfile);
                try { await auth.SignInWithUnityAsync(accounts.AccessToken); }
                catch { Profile(guestProfile); await EnsureSessionAsync(); throw; }
            }
            PlayerPrefs.SetString(ProfileKey, auth.Profile); PlayerPrefs.Save();
            await auth.GetPlayerInfoAsync();
            await auth.GetPlayerNameAsync();
        }
        catch (OperationCanceledException)
        {
            if (initialized) PlayerAccountService.Instance.SignOut();
            throw;
        }
        finally { gate.Release(); }
    }
    public async Task SignOutAsync()
    {
        await gate.WaitAsync();
        try
        {
            await EnsureSessionAsync();
            // Clear only linked credentials: an anonymous-only identity must remain recoverable locally.
            if (IsLinked) AuthenticationService.Instance.SignOut(true);
            PlayerAccountService.Instance.SignOut();
            Profile(GuestProfile);
            PlayerPrefs.SetString(ProfileKey, GuestProfile); PlayerPrefs.Save();
            await EnsureSessionAsync();
        }
        finally { gate.Release(); }
    }
    public async Task RenameAsync(string name)
    {
        await gate.WaitAsync();
        try
        {
            await EnsureSessionAsync();
            if (!IsLinked) throw new InvalidOperationException("A linked account is required to change its name.");
            await AuthenticationService.Instance.UpdatePlayerNameAsync(name);
        }
        finally { gate.Release(); }
    }
    public async Task<StuntLeaderboardPage> ReadAsync(string board, int offset, int limit)
    {
        await gate.WaitAsync();
        try
        {
            await EnsureSessionAsync();
            var response = await LeaderboardsService.Instance.GetScoresAsync(board, new GetScoresOptions { Offset = offset, Limit = limit });
            var page = new StuntLeaderboardPage { total = response.Total };
            foreach (var entry in response.Results)
                page.rows.Add(new StuntLeaderboardRow { rank = entry.Rank + 1, playerId = entry.PlayerId, name = entry.PlayerName, score = entry.Score });
            return page;
        }
        finally { gate.Release(); }
    }
    public async Task<StuntLeaderboardPage> ReadAroundAsync(string board, int neighbours, string playerId)
    {
        await gate.WaitAsync();
        try
        {
            await EnsureSessionAsync();
            if (PlayerId == null || PlayerId != playerId) throw new OperationCanceledException();
            var page = new StuntLeaderboardPage();
            try
            {
                var response = await LeaderboardsService.Instance.GetPlayerRangeAsync(board, new GetPlayerRangeOptions { RangeLimit = neighbours });
                foreach (var entry in response.Results)
                    page.rows.Add(new StuntLeaderboardRow { rank = entry.Rank + 1, playerId = entry.PlayerId, name = entry.PlayerName, score = entry.Score });
            }
            catch (LeaderboardsException error) when (error.Reason == LeaderboardsExceptionReason.EntryNotFound) { }
            return page;
        }
        finally { gate.Release(); }
    }
    public async Task SubmitAsync(string board, double score, string playerId)
    {
        await gate.WaitAsync();
        try
        {
            await EnsureSessionAsync();
            if (PlayerId == null || PlayerId != playerId) throw new OperationCanceledException();
            await LeaderboardsService.Instance.AddPlayerScoreAsync(board, score);
        }
        finally { gate.Release(); }
    }
}
