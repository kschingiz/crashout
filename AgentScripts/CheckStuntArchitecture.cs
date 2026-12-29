using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

public static class CheckStuntArchitecture
{
    public static string Main()
    {
        void Check(bool value, string message) { if (!value) throw new Exception(message); }
        void Close(Vector3 actual, Vector3 expected, string name) => Check(Vector3.Distance(actual, expected) < .001f, name + ": " + actual);
        string[] menu = { "Football", "HighJump", "LongJump", "Bowling", "Darts", "RingOfFire", "FreeFall" };
        string[] builds = { "MainMenu", "Bowling", "HighJump", "LongJump", "RingOfFire", "Darts", "Football", "FreeFall" };
        Check(StuntCatalog.MenuOrder.Select(k => k.ToString()).SequenceEqual(menu), "Catalog changed menu order");
        Check(StuntCatalog.ReleaseScenes.Select(System.IO.Path.GetFileNameWithoutExtension).SequenceEqual(builds), "Catalog changed release build indices");
        foreach (StuntKind kind in Enum.GetValues(typeof(StuntKind)))
        {
            var entry = StuntCatalog.Get(kind);
            Check(entry.Kind == kind && entry.SceneName == kind.ToString(), "Catalog/save identity mismatch");
            Check(entry.HasMeasurement == (kind == StuntKind.HighJump || kind == StuntKind.LongJump), "Measurement policy changed");
            Check(entry.Released, "A menu stunt is excluded from release builds");
            Check(entry.HasLeaderboard == (kind != StuntKind.FreeFall), "Online eligibility changed");
        }
        Vector3 origin = new(0, 2, 0), velocity = new(4, 2, 30), target = new(0, 10, 200);
        Vector3 Launch(StuntKind kind, float charge, Vector3 speed) => kind switch
        {
            StuntKind.Bowling => StuntBowling.CalculateLaunch(charge, speed, Vector3.forward),
            StuntKind.HighJump => StuntHighJump.CalculateLaunch(charge, speed),
            StuntKind.LongJump => StuntLongJump.CalculateLaunch(charge, speed),
            StuntKind.RingOfFire => StuntRingOfFire.CalculateLaunch(charge, Vector3.forward),
            StuntKind.Football => StuntFootball.CalculateLaunch(charge, speed, Vector3.forward),
            StuntKind.Darts => StuntDarts.CalculateLaunch(origin, charge, speed, Vector3.forward, Physics.gravity, target),
            StuntKind.FreeFall => StuntFreeFall.CalculateLaunch(charge, Vector3.forward),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        Close(Launch(StuntKind.Bowling, 1, velocity), new Vector3(4, 6.25f, 36), "Bowling momentum");
        Close(Launch(StuntKind.Football, 1, velocity), new Vector3(0, 19, 42), "Football charge");
        Close(Launch(StuntKind.LongJump, 1, velocity), new Vector3(2, 8, 49), "Long Jump carry");
        Close(Launch(StuntKind.HighJump, 1, velocity), new Vector3(1, 23, 20.4f), "High Jump carry");
        Close(Launch(StuntKind.RingOfFire, 1, Vector3.forward * 50), new Vector3(0, 46f, 32f), "Ring full-speed arc");
        Close(Launch(StuntKind.RingOfFire, 0, Vector3.zero), new Vector3(0, 36f, 24f), "Stopped ring fence clearance");
        Close(Launch(StuntKind.FreeFall, 0, Vector3.zero), new Vector3(0, 36, 24), "Free Fall uncharged ramp launch");
        Close(Launch(StuntKind.Darts, 0, velocity), new Vector3(0, 4.5f, 31.5f), "Darts weak charge");
        var chargedDart = Launch(StuntKind.Darts, 1, velocity);
        Check(float.IsFinite(chargedDart.y) && chargedDart.y > 4.5f && chargedDart.z == 37.5f, "Charged dart arc changed");
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Check(StuntCatalog.FormatScore(123.5, true) == "123.5", "Leaderboard formats depend on the UI locale");
        }
        finally { CultureInfo.CurrentCulture = previousCulture; }
        Debug.Log("[Architecture checks] PASS: catalog order, stable build/save IDs, release exclusions, shared metrics, eight launch-policy baselines, locale-independent scores.");
        return "PASS: stable catalog and seven event-owned launch policies";
    }
}
