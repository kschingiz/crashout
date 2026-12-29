using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckStuntMenuOrder
{
    public static async Task<string> Main()
    {
        OnlineService.Shared.PromptHandled = true;
        var selected = MainMenu.SelectedStunt;
        var load = SceneManager.LoadSceneAsync("MainMenu");
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(100);
        var expected = new[] { "FOOTBALL", "HIGH JUMP", "LONG JUMP", "BOWLING", "DARTS", "RING OF FIRE", "FREE FALL" };
        var stunts = new[] { StuntKind.Football, StuntKind.HighJump, StuntKind.LongJump, StuntKind.Bowling, StuntKind.Darts, StuntKind.RingOfFire, StuntKind.FreeFall };
        for (int i = 0; i < expected.Length; i++)
        {
            var cards = GameObject.Find("Stunt cards").transform;
            if (!cards.Cast<Transform>().Select(t => t.name).SequenceEqual(expected)) throw new Exception("Stunt card order is incorrect");
            cards.GetChild(i).GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
            if (MainMenu.SelectedStunt != stunts[i]) throw new Exception("Card selected the wrong event: " + expected[i]);
            await Task.Delay(30);
        }
        var restore = GameObject.Find("Stunt cards").transform.GetChild(Math.Max(0, Array.IndexOf(stunts, selected)));
        restore.GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
        return "PASS: Football, High Jump, Long Jump, Bowling, Darts, Ring of Fire, Free Fall; all seven card buttons select the original event IDs";
    }
}
