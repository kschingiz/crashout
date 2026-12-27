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
    readonly string environment;
    readonly SemaphoreSlim gate = new(1, 1);
    bool initialized;
    public StuntUgsBackend(string environment) => this.environment = environment;
    public string AccountId => initialized && AuthenticationService.Instance.IsAuthorized &&
        !string.IsNullOrEmpty(AuthenticationService.Instance.PlayerInfo?.GetUnityId()) ? AuthenticationService.Instance.PlayerId : null;
    public string PlayerName => AuthenticationService.Instance.PlayerName ?? "PLAYER";
    async Task InitializeAsync()
    {
        if (initialized) return;
        await UnityServices.InitializeAsync(new InitializationOptions().SetEnvironmentName(environment));
        initialized = true;
        Debug.Log("[Online] Unity services initialized.");
    }
    void Profile(string name)
    {
        var auth = AuthenticationService.Instance;
        if (auth.Profile == name) return;
        if (auth.IsSignedIn) auth.SignOut();
        auth.SwitchProfile(name);
    }
    public async Task RestoreAsync()
    {
        await gate.WaitAsync();
        try
        {
            await InitializeAsync(); Profile("crashout-account");
            var auth = AuthenticationService.Instance;
            if (!auth.IsSignedIn && auth.SessionTokenExists) await auth.SignInAnonymouslyAsync();
            if (AccountId != null) await auth.GetPlayerNameAsync();
        }
        finally { gate.Release(); }
    }
    public async Task SignInAsync(CancellationToken cancel)
    {
        await gate.WaitAsync(cancel);
        try
        {
            await InitializeAsync(); Profile("crashout-account");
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
            if (auth.IsSignedIn) auth.SignOut();
            await auth.SignInWithUnityAsync(accounts.AccessToken);
            await auth.GetPlayerNameAsync();
        }
        catch (OperationCanceledException)
        {
            // Invalidate a pending browser callback when the player chooses guest mode.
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
            if (!initialized) return;
            if (AuthenticationService.Instance.IsSignedIn) AuthenticationService.Instance.SignOut();
            PlayerAccountService.Instance.SignOut();
        }
        finally { gate.Release(); }
    }
    public async Task<StuntLeaderboardPage> ReadAsync(string board, int offset, int limit)
    {
        await gate.WaitAsync();
        try
        {
            await InitializeAsync();
            if (AccountId == null) Profile("crashout-guest");
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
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
            if (AccountId == null || AccountId != playerId) throw new OperationCanceledException();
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
            // Re-check identity after queued reads/sign-out, before making a write.
            if (AccountId == null || AccountId != playerId) return;
            await LeaderboardsService.Instance.AddPlayerScoreAsync(board, score);
        }
        finally { gate.Release(); }
    }
}
