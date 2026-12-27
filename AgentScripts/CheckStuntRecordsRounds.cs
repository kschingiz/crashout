using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckStuntRecordsRounds
{
    public static async Task<string> Main()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var type = typeof(StuntBowling);
        var shared = typeof(StuntRecords).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var previous = shared.GetValue(null);
        string directory = Path.Combine(Path.GetTempPath(), "crashout-record-rounds-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "records.json");
        var records = new StuntRecords(path);
        shared.SetValue(null, records);
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
        async Task<StuntBowling> Game(StuntBowling old = null)
        {
            for (int i = 0; i < 100; i++)
            {
                var game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
                if (game && game != old && (float)type.GetField("goAt", flags).GetValue(game) > 0f) return game;
                await Task.Delay(30);
            }
            throw new Exception("Stunt scene did not initialize");
        }
        try
        {
            foreach (StuntMenu.Stunt stunt in Enum.GetValues(typeof(StuntMenu.Stunt)))
            {
                if (stunt == StuntMenu.Stunt.FreeFall) continue; // Deferred prototype is excluded from release builds.
                var load = SceneManager.LoadSceneAsync(stunt.ToString());
                while (!load.isDone) await Task.Delay(20);
                var game = await Game();
                float expectedTotal = 0f;
                float expectedBestRound = 0f;
                for (int round = 1; round <= 3; round++)
                {
                    void Set(string name, object value) => type.GetField(name, flags).SetValue(game, value);
                    var phase = type.GetField("phase", flags);
                    phase.SetValue(game, Enum.Parse(phase.FieldType, "Flying"));
                    float points;
                    float metres = round * 10f + .1f;
                    if (stunt == StuntMenu.Stunt.Bowling)
                    {
                        var pins = (Rigidbody[])type.GetField("pins", flags).GetValue(game);
                        foreach (var pin in pins) pin.rotation = Quaternion.Euler(0f, 0f, 90f);
                        points = pins.Length * 25 * (4 - round);
                    }
                    else if (stunt == StuntMenu.Stunt.Football)
                    {
                        var football = (FootballCourse)type.GetField("football", flags).GetValue(game);
                        typeof(FootballCourse).GetProperty("Points", flags).SetValue(football, round * 100);
                        points = round * 100;
                    }
                    else if (stunt == StuntMenu.Stunt.FreeFall)
                    {
                        var course=(FreeFallCourse)type.GetField("freeFall",flags).GetValue(game);
                        typeof(FreeFallCourse).GetProperty("BonusScore",flags).SetValue(course,round*125);
                        var rig=type.GetField("driver",flags).GetValue(game);
                        foreach(Rigidbody body in (System.Collections.IEnumerable)rig.GetType().GetProperty("Bodies").GetValue(rig))body.isKinematic=false;
                        points=round*125;
                    }
                    else if (stunt == StuntMenu.Stunt.Darts)
                    {
                        Set("dartPoints", round * 50);
                        points = round * 50;
                    }
                    else
                    {
                        Set("jumpMetres", metres);
                        Set("targetBonus", stunt == StuntMenu.Stunt.RingOfFire ? 5 : 0);
                        points = metres + (stunt == StuntMenu.Stunt.RingOfFire ? 5 : 0);
                    }
                    expectedTotal = Mathf.Round((expectedTotal + points) * 10f) / 10f;
                    expectedBestRound = Mathf.Max(expectedBestRound, points);
                    type.GetMethod("FinishShot", flags).Invoke(game, null);
                    var entry = new StuntRecords(path).Get(stunt);
                    Check(entry.hasRound && Mathf.Abs(entry.bestRoundScore - expectedBestRound) < .01f, "Incorrect round record: " + stunt);
                    Check(entry.hasMatch == (round == 3), "Match record saved before third round: " + stunt);
                    if (StuntRecords.MeasuresJump(stunt)) Check(Mathf.Abs(entry.bestMeasurement - metres) < .01f, "Incorrect jump measurement: " + stunt);
                    if (round == 3) Check(Mathf.Abs(entry.bestMatchScore - expectedTotal) < .01f, "Incorrect three-round total: " + stunt);
                    string snapshot = File.ReadAllText(path);
                    type.GetMethod("FinishShot", flags).Invoke(game, null);
                    Check(File.ReadAllText(path) == snapshot, "Repeated result callback changed records: " + stunt);
                    if (round < 3)
                    {
                        var old = game;
                        type.GetMethod("AdvanceRound", flags).Invoke(game, null);
                        game = await Game(old);
                        Check((int)type.GetField("round", flags).GetValue(game) == round + 1, "Round carry failed");
                    }
                }
            }
            // Leave the final result visible long enough for presentation to finish.
            await Task.Delay(1200);
            return "PASS: real FinishShot and scene reloads across all 18 release rounds; exact single-round/match/measurement records; no early match writes or duplicate callbacks";
        }
        finally
        {
            shared.SetValue(null, previous);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
