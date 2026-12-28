using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckResultNavigation
{
    public static async Task<string> Main()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(StuntManager);
        var shared = typeof(Records).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var previous = shared.GetValue(null);
        string path = Path.Combine(Path.GetTempPath(), "crashout-navigation-" + Guid.NewGuid().ToString("N"), "records.json");
        shared.SetValue(null, new Records(path));
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        async Task Load(string name)
        {
            var operation = SceneManager.LoadSceneAsync(name);
            while (!operation.isDone) await Task.Delay(20);
            await Task.Delay(100);
        }
        try
        {
            foreach (int round in new[] { 2, 3 })
            {
                await Load("LongJump");
                var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
                TestAccess.Set(game, "round", round);
                TestAccess.Set(game, "jumpMetres", 386.6f);
                TestAccess.Set(game, "totalScore", 668.7f);
                var phase = type.GetField("phase", flags);
                phase.SetValue(game, Enum.Parse(phase.FieldType, "Flying"));
                type.GetMethod("FinishShot", flags).Invoke(game, null);
                await Task.Delay(100);
                var hud = UnityEngine.Object.FindAnyObjectByType<GameHud>();
                var message = (GUIStyle)typeof(GameHud).GetField("message", flags).GetValue(hud);
                Check(!message.wordWrap && message.padding.vertical == 0, "Result labels can still wrap or clip vertically");
                Check(message.CalcHeight(new GUIContent("Score  1055.3"), 230f) <= 26f, "Four-digit score cannot fit its row");
                type.GetMethod("HandleHudAction", flags).Invoke(game, new object[] { HudAction.MainMenu });
                await Task.Delay(150);
                Check(SceneManager.GetActiveScene().name == "MainMenu", "Main Menu action did not navigate");
                Check(typeof(StuntManager).GetField("nextRound", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) == null,
                    "Return to menu retained round carry");
                var labels = UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None);
                Check(labels.All(label => !label.text.Contains("NO RECORDS") && !label.text.Contains("—")), "Empty-record text still appears in menu");
                Check(Time.timeScale == 1f, "Main menu inherited a paused clock");
                await Load("LongJump");
                game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
                Check((int)TestAccess.Get(game, "round") == 1 && (float)TestAccess.Get(game, "totalScore") == 0f,
                    "Starting again from menu carried an old round or score");
                Check(new Records(path).Get(StuntKind.LongJump).bestMeasurement == 386.6f, "Returning to menu lost the record");
                TestAccess.Set(game, "round", round);
                phase.SetValue(game, Enum.Parse(phase.FieldType, "Result"));
                type.GetMethod("HandleHudAction", flags).Invoke(game, new object[] { HudAction.None });
                Check((int)TestAccess.Get(game, "round") == round, "No button press advanced the round");
                type.GetMethod("HandleHudAction", flags).Invoke(game, new object[] { HudAction.AdvanceRound });
                await Task.Delay(200);
                game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
                Check((int)TestAccess.Get(game, "round") == (round == 3 ? 1 : 3), "Ranking play action did not advance/restart correctly");
            }
            return "PASS: rankings Main Menu, Next Round and Play Again; no action without a click; clean new matches, saved records retained, result labels fit";
        }
        finally
        {
            shared.SetValue(null, previous);
            string directory = Path.GetDirectoryName(path);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
