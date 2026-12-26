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
        var type = typeof(StuntBowling);
        var shared = typeof(StuntRecords).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var previous = shared.GetValue(null);
        string path = Path.Combine(Path.GetTempPath(), "crashout-navigation-" + Guid.NewGuid().ToString("N"), "records.json");
        shared.SetValue(null, new StuntRecords(path));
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
                var game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
                type.GetField("round", flags).SetValue(game, round);
                type.GetField("jumpMetres", flags).SetValue(game, 386.6f);
                type.GetField("totalScore", flags).SetValue(game, 668.7f);
                var phase = type.GetField("phase", flags);
                phase.SetValue(game, Enum.Parse(phase.FieldType, "Flying"));
                type.GetMethod("FinishShot", flags).Invoke(game, null);
                await Task.Delay(100);
                var hud = UnityEngine.Object.FindAnyObjectByType<BowlingHud>();
                var message = (GUIStyle)typeof(BowlingHud).GetField("message", flags).GetValue(hud);
                Check(!message.wordWrap && message.padding.vertical == 0, "Result labels can still wrap or clip vertically");
                Check(message.CalcHeight(new GUIContent("Score  1055.3"), 230f) <= 26f, "Four-digit score cannot fit its row");
                type.GetMethod("ReturnToMainMenu", flags).Invoke(game, null);
                await Task.Delay(150);
                Check(SceneManager.GetActiveScene().name == "MainMenu", "Main Menu action did not navigate");
                Check(typeof(StuntBowling).GetField("nextRound", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) == null,
                    "Return to menu retained round carry");
                var labels = UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None);
                Check(labels.All(label => !label.text.Contains("NO RECORDS") && !label.text.Contains("—")), "Empty-record text still appears in menu");
                Check(Time.timeScale == 1f, "Main menu inherited a paused clock");
                await Load("LongJump");
                game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
                Check((int)type.GetField("round", flags).GetValue(game) == 1 && (float)type.GetField("totalScore", flags).GetValue(game) == 0f,
                    "Starting again from menu carried an old round or score");
                Check(new StuntRecords(path).Get(StuntMenu.Stunt.LongJump).bestMeasurement == 386.6f, "Returning to menu lost the record");
            }
            return "PASS: result label height and no wrapping, Main Menu from rounds 2 and 3, clean new matches, saved records retained, no empty-record menu text";
        }
        finally
        {
            shared.SetValue(null, previous);
            string directory = Path.GetDirectoryName(path);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
