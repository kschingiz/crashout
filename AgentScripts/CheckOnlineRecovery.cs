using System;
using System.Reflection;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Models;
using UnityEngine;

// Exercise the real UGS adapter without network requests or cached credential changes.
public static class CheckOnlineRecovery
{
    public class ServiceProxy : DispatchProxy
    {
        public Func<MethodInfo, object[], object> Call;
        protected override object Invoke(MethodInfo method, object[] args) => Call(method, args);
    }

    static void Check(bool value, string message) { if (!value) throw new Exception(message); }

    public static async Task<string> Main()
    {
        const BindingFlags fields = BindingFlags.Static | BindingFlags.NonPublic;
        var authField = typeof(AuthenticationService).GetField("s_Instance", fields);
        var boardField = typeof(LeaderboardsService).GetField("s_Instance", fields);
        var previousAuth = authField.GetValue(null);
        var previousBoard = boardField.GetValue(null);
        bool authorized = false, signedIn = true, failRead = false, failRestore = false;
        string id = "recovery-player";
        int signIns = 0, writes = 0, rank = 1;
        try
        {
            var auth = DispatchProxy.Create<IAuthenticationService, ServiceProxy>();
            ((ServiceProxy)(object)auth).Call = (method, args) => method.Name switch
            {
                "get_IsSignedIn" => signedIn,
                "get_IsAuthorized" => authorized,
                "get_PlayerId" => id,
                "get_PlayerName" => "Recovery Guest",
                "get_Profile" => "crashout-guest",
                "SignOut" => SignOut(),
                "SignInAnonymouslyAsync" => Restore(),
                _ => throw new Exception("Unexpected authentication call: " + method.Name)
            };
            object SignOut() { signedIn = false; authorized = false; return null; }
            Task Restore()
            {
                signIns++;
                if (failRestore) throw new Exception("Offline fixture");
                signedIn = authorized = true;
                return Task.CompletedTask;
            }
            var boards = DispatchProxy.Create<ILeaderboardsService, ServiceProxy>();
            ((ServiceProxy)(object)boards).Call = (method, args) =>
            {
                Check(authorized, "Leaderboard request used an expired token");
                if (method.Name == "AddPlayerScoreAsync")
                {
                    writes++;
                    return Task.FromResult<LeaderboardEntry>(null);
                }
                if (method.Name == "GetScoresAsync")
                {
                    if (failRead) throw new Exception("Offline fixture");
                    return Task.FromResult(new LeaderboardScoresPage(0, 10, 20,
                        new System.Collections.Generic.List<LeaderboardEntry> { new LeaderboardEntry(id, "Recovery Guest", rank - 1, 100) }));
                }
                throw new Exception("Unexpected leaderboard call: " + method.Name);
            };
            authField.SetValue(null, auth);
            boardField.SetValue(null, boards);
            var backend = new StuntUgsBackend("production");
            typeof(StuntUgsBackend).GetField("initialized", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(backend, true);
            var online = new StuntOnline(true, backend, false);
            Check(online.PlayerId == id && online.CanSubmit, "Expiration discarded the cached identity");
            Check(await online.SubmitRoundAsync(StuntMenu.Stunt.Football, 100, 0, null, id, id), "Expired session did not recover for submission");
            Check(signIns == 1 && writes == 1, "Submission did not authenticate before writing");
            authorized = false;
            Check(await online.ReadPersonalAsync(StuntMenu.Stunt.Football, StuntLeaderboardMetric.Round, id) != null && signIns == 2,
                "Expired session did not recover for personal rankings");
            foreach (int place in new[] { 1, 8 })
            {
                rank = place; failRead = true;
                Check(await online.ReadPersonalAsync(StuntMenu.Stunt.Football, StuntLeaderboardMetric.Round, id) == null && online.Message.Length > 0, "Read failure missing");
                failRead = false;
                Check(await online.ReadPersonalAsync(StuntMenu.Stunt.Football, StuntLeaderboardMetric.Round, id) != null && online.Message == "", "Successful reload retained the error");
            }
            authorized = false; failRestore = true;
            Check(!await online.SubmitRoundAsync(StuntMenu.Stunt.Football, 100, 0, null, id, id) && writes == 1,
                "Failed restoration reported a successful upload");
            failRestore = false;
            Check(await online.SubmitRoundAsync(StuntMenu.Stunt.Football, 100, 0, null, id, id) && writes == 2,
                "Failed restoration prevented later recovery");
            id = "different-player";
            bool rejected = false;
            try { await backend.SubmitAsync("crashout_football_round", 100, "recovery-player"); }
            catch (OperationCanceledException) { rejected = true; }
            Check(rejected && writes == 2, "Changed identity silently accepted the submission");
            Debug.Log("[Review checks] PASS: expired identity retained, uploads/rankings reconnect, both ranking paths clear errors, failed restore and identity changes reject writes.");
            return "PASS: online recovery and stale-error regressions";
        }
        finally
        {
            authField.SetValue(null, previousAuth);
            boardField.SetValue(null, previousBoard);
        }
    }
}
