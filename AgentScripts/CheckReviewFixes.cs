using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckReviewFixes
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly Type GameType = typeof(StuntManager);
    static object Get(StuntManager game, string name) => TestAccess.Get(game, name);
    static void Set(StuntManager game, string name, object value) => TestAccess.Set(game, name, value);
    static void Run(StuntManager game, string name, params object[] args) => TestAccess.Run(game, name, args);
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    static async Task<StuntManager> Load(string name)
    {
        var load = SceneManager.LoadSceneAsync(name);
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(100);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
        game.enabled = false;
        return game;
    }

    sealed class Backend : IOnlineBackend
    {
        public string PlayerId => "save-failure-player";
        public string PlayerName => "Review Guest";
        public bool IsLinked => false;
        public Task RestoreAsync() => Task.CompletedTask;
        public Task SignInAsync(CancellationToken cancel) => Task.CompletedTask;
        public Task SignOutAsync() => Task.CompletedTask;
        public Task RenameAsync(string name) => Task.CompletedTask;
        public Task SubmitAsync(string board, double score, string player) => Task.CompletedTask;
        public Task<LeaderboardPage> ReadAsync(string board, int offset, int limit) => Task.FromResult(new LeaderboardPage());
        public Task<LeaderboardPage> ReadAroundAsync(string board, int neighbours, string player) => ReadAsync(board, 0, 10);
    }

    public static async Task<string> Main()
    {
        var recordsField = typeof(Records).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var onlineField = typeof(OnlineService).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var oldRecords = recordsField.GetValue(null);
        var oldOnline = onlineField.GetValue(null);
        string folder = Path.Combine(Path.GetTempPath(), "crashout-review-fixes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            recordsField.SetValue(null, new Records(Path.Combine(folder, "records.json")));
            onlineField.SetValue(null, new OnlineService(false, null));
            foreach (int scenario in new[] { 0, 1, 2 })
            {
                var game = await Load("LongJump");
                Run(game, "Launch", .5f);
                var rig = Get(game, "driver");
                var bodies = ((System.Collections.IEnumerable)rig.GetType().GetProperty("Bodies", F).GetValue(rig)).Cast<Rigidbody>();
                foreach (var body in bodies)
                {
                    body.position += Vector3.up * 10f;
                    body.linearVelocity = Vector3.right * .4f;
                    body.angularVelocity = Vector3.zero;
                }
                var landing = Get(game, "landingDetector");
                typeof(LandingDetector).GetField("<LandedAt>k__BackingField", F).SetValue(landing,
                    scenario == 1 ? Time.fixedTime - 6f : float.PositiveInfinity);
                Set(game, "flightTime", scenario == 2 ? 16f : 1f);
                Run(game, "UpdateShot");
                Check(Get(game, "phase").ToString() == "Flying",
                    "Long Jump cut off a moving driver after contact/elapsed time: " + scenario);
            }

            string blocker = Path.Combine(folder, "not-a-directory");
            File.WriteAllText(blocker, "block saving without touching real player data");
            recordsField.SetValue(null, new Records(Path.Combine(blocker, "records.json")));
            onlineField.SetValue(null, new OnlineService(true, new Backend(), false) { PromptHandled = true });
            var failure = await Load("Football");
            Run(failure, "Launch", .5f);
            typeof(FootballCourse).GetProperty("Points", F).SetValue(Get(failure, "football"), 100);
            Run(failure, "FinishShot");
            Check((string)Get(failure, "recordNotice") == "Couldn't save this result on your device.", "Local result hides save failure");
            Check(Records.Shared.Summary(StuntKind.Football) == "", "Failed first save fabricated a record");
            var popup = (LeaderboardPopup)Get(failure, "resultLeaderboard");
            Check(popup != null && !popup.LocalRecordSaved && !popup.SubmissionFailed, "Ranking popup confuses local save failure with upload failure");

            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                "Assets/CarController/Scene/GameScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
            await Task.Delay(100);
            var menu = UnityEngine.Object.FindAnyObjectByType<GameMenu.PauseMenu>(FindObjectsInactive.Include);
            Check(menu != null && SceneManager.GetActiveScene().buildIndex < 0, "Excluded demo fixture was not loaded");
            int oldMenu = menu.GetInstanceID();
            Time.timeScale = 0f;
            menu.Restart();
            await Task.Delay(100);
            var restarted = UnityEngine.Object.FindAnyObjectByType<GameMenu.PauseMenu>(FindObjectsInactive.Include);
            Check(restarted != null && restarted.GetInstanceID() != oldMenu && SceneManager.GetActiveScene().name == "GameScene" && Time.timeScale == 1f,
                "Demo restart did not reload its own excluded scene and resume time");
            SceneManager.LoadScene("MainMenu");
            await Task.Delay(100);
            Debug.Log("[Review fixes] PASS: Long Jump preserves motion beyond the former landing/flight cutoffs, save failure reaches both result views, demo restart works outside release build settings.");
            return "PASS: motion-preserving round completion, local-save reporting, and excluded-demo restart regressions";
        }
        finally
        {
            recordsField.SetValue(null, oldRecords);
            onlineField.SetValue(null, oldOnline);
            Time.timeScale = 1f;
            Directory.Delete(folder, true);
        }
    }
}
