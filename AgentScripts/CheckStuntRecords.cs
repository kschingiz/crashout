using System;
using System.IO;
using UnityEngine;

public static class CheckStuntRecords
{
    public static string Main()
    {
        string directory = Path.Combine(Path.GetTempPath(), "crashout-records-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "records.json");
        void Check(bool condition, string label) { if (!condition) throw new Exception(label); }
        try
        {
            var records = new StuntRecords(path);
            Check(!records.Get(StuntKind.LongJump).hasRound, "Fresh install has a record");
            Check(records.Summary(StuntKind.LongJump) == "", "Empty record placeholder is visible");
            var changed = records.RecordRound(StuntKind.LongJump, 52.3f, 72.3f);
            Check(changed.saved && changed.changes == (StuntRecords.Change.Measurement | StuntRecords.Change.RoundScore), "Single-jump notification incorrect");
            Check(!records.Get(StuntKind.LongJump).hasMatch, "Incomplete match saved as a match record");
            Check(!records.Summary(StuntKind.LongJump).Contains("3-ROUND"), "Missing match record is visible");
            records.RecordRound(StuntKind.LongJump, 43.2f, 63.2f);
            changed = records.RecordRound(StuntKind.LongJump, 48.1f, 68.1f, 203.6f);
            Check(changed.saved && changed.changes == StuntRecords.Change.MatchScore, "Final round incorrectly replaces best jump");
            var entry = new StuntRecords(path).Get(StuntKind.LongJump);
            Check(entry.hasRound && entry.hasMatch && entry.bestMeasurement == 52.3f && entry.bestRoundScore == 72.3f && entry.bestMatchScore == 203.6f,
                "Distance, bonus-inclusive score or completed match did not persist");
            Check(records.RecordRound(StuntKind.LongJump, 52.3f, 72.3f, 203.6f) == (StuntRecords.Change.None, true), "Tie announced as new best");
            Check(records.RecordRound(StuntKind.LongJump, 1f, 2f, 3f) == (StuntRecords.Change.None, true), "Lower result replaced a record");
            foreach (StuntKind stunt in Enum.GetValues(typeof(StuntKind)))
            {
                if (stunt == StuntKind.LongJump) continue;
                records.RecordRound(stunt, 12.5f, 100f, 250f);
                entry = new StuntRecords(path).Get(stunt);
                Check(entry.bestRoundScore == 100f && entry.bestMatchScore == 250f && entry.hasMatch, "Event did not persist: " + stunt);
                Check(entry.bestMeasurement == (stunt == StuntKind.HighJump ? 12.5f : 0f), "Score event stored a jump measurement: " + stunt);
            }
            entry = new StuntRecords(path).Get(StuntKind.LongJump);
            Check(entry.bestMeasurement == 52.3f && entry.bestMatchScore == 203.6f, "Another event overwrote long jump");
            foreach (float invalid in new[] { -1f, float.NaN, float.PositiveInfinity })
            {
                bool rejected = false;
                try { records.RecordRound(StuntKind.LongJump, invalid, 999f); }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                Check(rejected, "Invalid measurement accepted");
                rejected = false;
                try { records.RecordRound(StuntKind.LongJump, 99f, invalid); }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                Check(rejected, "Invalid round score accepted");
                rejected = false;
                try { records.RecordRound(StuntKind.LongJump, 99f, 999f, invalid); }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                Check(rejected, "Invalid match score accepted");
            }
            records.RecordRound(StuntKind.LongJump, 60f, 80f, 230f);
            File.WriteAllText(path, "{broken-json");
            records = new StuntRecords(path);
            Check(records.Get(StuntKind.LongJump).bestMeasurement == 52.3f, "Backup not recovered");
            records.RecordRound(StuntKind.LongJump, 61f, 81f, 231f);
            Check(new StuntRecords(path).Get(StuntKind.LongJump).bestMatchScore == 231f, "Recovered save cannot update");
            Check(new StuntRecords(path + ".bak").Get(StuntKind.LongJump).bestMeasurement == 52.3f, "Corrupted primary replaced the good backup");
            File.WriteAllText(path, "{broken-json");
            File.WriteAllText(path + ".bak", "{broken-json");
            records = new StuntRecords(path);
            Check(!records.Get(StuntKind.LongJump).hasRound, "Corruption without backup did not recover to empty records");
            records.RecordRound(StuntKind.Football, 0f, 0f, 0f);
            entry = new StuntRecords(path).Get(StuntKind.Football);
            Check(entry.hasRound && entry.hasMatch && entry.bestMatchScore == 0f, "Completed zero-score match not persisted");
            Check(new StuntRecords(path + ".bak").Get(StuntKind.Football).hasMatch, "Invalid backup was not repaired after a fresh save");
            string blocker = Path.Combine(directory, "not-a-directory");
            File.WriteAllText(blocker, "existing file");
            records = new StuntRecords(Path.Combine(blocker, "records.json"));
            Check(records.RecordRound(StuntKind.LongJump, 20f, 20f) == (StuntRecords.Change.None, false) && !records.Get(StuntKind.LongJump).hasRound,
                "Failed write reported a saved personal best");
            return "PASS: all six events, independent distance/points, final-match-only totals, reload persistence, ties/lower scores, invalid values, backup recovery, zero scores, and failed-write rollback";
        }
        finally { Directory.Delete(directory, true); }
    }
}
