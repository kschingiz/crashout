using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class StuntRecords
{
    [Flags]
    public enum Change { None = 0, Measurement = 1, RoundScore = 2, MatchScore = 4 }

    [Serializable]
    public struct Entry
    {
        public string stunt;
        public bool hasRound, hasMatch;
        public float bestMeasurement, bestRoundScore, bestMatchScore;
    }

    [Serializable]
    sealed class SaveData
    {
        public int version;
        public List<Entry> entries;
    }

    static StuntRecords shared;
    public static StuntRecords Shared => shared ??= new StuntRecords(Path.Combine(Application.persistentDataPath, "stunt-records.json"));
    readonly string path;
    readonly SaveData data;
    bool primaryValid, backupValid;

    public StuntRecords(string path)
    {
        this.path = path;
        data = Read(path);
        primaryValid = data != null;
        if (!primaryValid)
        {
            data = Read(path + ".bak");
            backupValid = data != null;
        }
        data ??= new SaveData { version = 1, entries = new List<Entry>() };
    }

    public static bool MeasuresJump(StuntMenu.Stunt stunt) => stunt is StuntMenu.Stunt.HighJump or StuntMenu.Stunt.LongJump;

    public Entry Get(StuntMenu.Stunt stunt) => data.entries.Find(entry => entry.stunt == stunt.ToString());

    public (Change changes, bool saved) RecordRound(StuntMenu.Stunt stunt, float measurement, float roundScore, float? matchScore = null)
    {
        if (!Enum.IsDefined(typeof(StuntMenu.Stunt), stunt) || !Valid(measurement) || !Valid(roundScore) ||
            (matchScore.HasValue && !Valid(matchScore.Value)))
            throw new ArgumentOutOfRangeException(nameof(roundScore), "Record values must be finite and non-negative.");

        int index = data.entries.FindIndex(entry => entry.stunt == stunt.ToString());
        Entry previous = index < 0 ? default : data.entries[index];
        Entry entry = previous;
        entry.stunt = stunt.ToString();
        Change changes = Change.None;
        if (MeasuresJump(stunt) && measurement > entry.bestMeasurement)
        {
            entry.bestMeasurement = measurement;
            changes |= Change.Measurement;
        }
        if (roundScore > entry.bestRoundScore)
        {
            entry.bestRoundScore = roundScore;
            changes |= Change.RoundScore;
        }
        if (matchScore.HasValue && matchScore.Value > entry.bestMatchScore)
        {
            entry.bestMatchScore = matchScore.Value;
            changes |= Change.MatchScore;
        }
        entry.hasRound = true;
        entry.hasMatch |= matchScore.HasValue;
        if (index >= 0 && entry.Equals(previous)) return (Change.None, true);
        if (index < 0) data.entries.Add(entry); else data.entries[index] = entry;
        if (Save()) return (changes, true);
        if (index < 0) data.entries.RemoveAt(data.entries.Count - 1); else data.entries[index] = previous;
        return (Change.None, false);
    }

    static bool Valid(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;

    static SaveData Read(string file)
    {
        if (!File.Exists(file)) return null;
        try
        {
            var saved = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
            if (saved == null || saved.version != 1 || saved.entries == null) throw new FormatException("Invalid records format.");
            var stunts = new HashSet<string>();
            foreach (var entry in saved.entries)
                if (!Enum.TryParse<StuntMenu.Stunt>(entry.stunt, out var stunt) || !Enum.IsDefined(typeof(StuntMenu.Stunt), stunt) ||
                    !stunts.Add(entry.stunt) || !Valid(entry.bestMeasurement) || !Valid(entry.bestRoundScore) || !Valid(entry.bestMatchScore))
                    throw new FormatException("Invalid record entry.");
            return saved;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or FormatException)
        {
            Debug.LogWarning($"Could not load stunt records from {file}: {error.Message}");
            return null;
        }
    }

    bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
            if (!primaryValid && !backupValid) File.Copy(temporary, path + ".bak", true);
            if (File.Exists(path))
                File.Replace(temporary, path, primaryValid ? path + ".bak" : null);
            else
                File.Move(temporary, path);
            primaryValid = true;
            backupValid = true;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Debug.LogWarning($"Could not save stunt records: {error.Message}");
            return false;
        }
    }

    public string Summary(StuntMenu.Stunt stunt)
    {
        Entry entry = Get(stunt);
        if (!entry.hasRound) return "";
        string single = MeasuresJump(stunt)
            ? $"{(stunt == StuntMenu.Stunt.HighJump ? "HEIGHT" : "DISTANCE")}  {entry.bestMeasurement:0.0} m"
            : $"BEST ROUND  {entry.bestRoundScore:0.#}";
        return single + (entry.hasMatch ? $"\nBEST 3-ROUND SCORE  {entry.bestMatchScore:0.#}" : "");
    }
}
