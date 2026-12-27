using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckStuntMenuOrder
{
    public static async Task<string> Main()
    {
        StuntOnline.Shared.PromptHandled = true;
        var selected = StuntMenu.SelectedStunt;
        var load = SceneManager.LoadSceneAsync("MainMenu");
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(100);
        var expected = new[] { "FOOTBALL", "HIGH JUMP", "LONG JUMP", "BOWLING", "DARTS", "RING OF FIRE" };
        var stunts = new[] { StuntMenu.Stunt.Football, StuntMenu.Stunt.HighJump, StuntMenu.Stunt.LongJump, StuntMenu.Stunt.Bowling, StuntMenu.Stunt.Darts, StuntMenu.Stunt.RingOfFire };
        for (int i = 0; i < expected.Length; i++)
        {
            var cards = GameObject.Find("Stunt cards").transform;
            if (!cards.Cast<Transform>().Select(t => t.name).SequenceEqual(expected)) throw new Exception("Stunt card order is incorrect");
            cards.GetChild(i).GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
            if (StuntMenu.SelectedStunt != stunts[i]) throw new Exception("Card selected the wrong event: " + expected[i]);
            await Task.Delay(30);
        }
        var restore = GameObject.Find("Stunt cards").transform.GetChild(Math.Max(0, Array.IndexOf(stunts, selected)));
        restore.GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
        return "PASS: Football, High Jump, Long Jump, Bowling, Darts, Ring of Fire; all six card buttons select the original event IDs";
    }
}
