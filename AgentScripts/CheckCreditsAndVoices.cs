using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckCreditsAndVoices
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    public static string Sources()
    {
        var credits = CreditsCatalog.Entries;
        Check(credits.Length >= 21, "Credits list is incomplete");
        foreach (var credit in credits)
        {
            Check(!string.IsNullOrEmpty(credit.creator) && !string.IsNullOrEmpty(credit.license), "Missing creator/license: " + credit.title);
            Check(Uri.TryCreate(credit.source, UriKind.Absolute, out var source) && source.Scheme == "https", "Invalid source link: " + credit.title);
            Check(Uri.TryCreate(credit.licenseUrl, UriKind.Absolute, out var license) && license.Scheme == "https", "Invalid license link: " + credit.title);
        }
        foreach (string folder in new[] { "RPG_FPS_game_assets_industrial", "Adventure_Character", "Bandit", "ARCADE - FREE Racing Car", "Hypercar Celestia", "RealisticMobileCars - Pro3DModels", "Sport Car", "CarController" })
            Check(credits.Any(c => c.assetPrefixes.Contains("Assets/" + folder + "/")), "Uncredited third-party asset folder: " + folder);
        foreach (string author in new[] { "K27K_Mike", "HeyHowAreYouMyFriend", "kreha", "Volonda", "Kevin MacLeod (incompetech.com)" })
            Check(credits.Any(c => c.creator == author), "Missing audio attribution: " + author);
        foreach (string character in new[] { "Man", "Woman" })
            for (int i = 1; i <= 3; i++)
            {
                var clip = Resources.Load<AudioClip>("StuntAudio/Voices/" + character + i);
                Check(clip && clip.channels == 1 && clip.frequency == 24000 && clip.length > .15f && clip.length < 1.5f, "Invalid short reaction: " + character + i);
            }
        Check(Resources.Load<TextAsset>("Credits/LiberationSans-OFL").text.Contains("SIL OPEN FONT LICENSE"), "Full font license was not bundled");
        Check(!Resources.Load<AudioClip>("StuntAudio/ManLand") && !Resources.Load<AudioClip>("StuntAudio/WomanLand"), "Old landing reactions still ship in Resources");
        return "PASS: complete vendor coverage, source/license links, required music attribution, bundled font notice and six short mono voice clips";
    }
    public static async Task<string> Main()
    {
        Sources();
        int previous = PlayerPrefs.GetInt(VehicleLoadout.DriverKey, -1);
        var random = UnityEngine.Random.state;
        try
        {
            foreach (int gender in new[] { 0, 1 })
            {
                PlayerPrefs.SetInt(VehicleLoadout.DriverKey, gender);
                await Load("Bowling");
                var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
                var audio = TestAccess.Get(game, "gameAudio");
                var type = audio.GetType();
                var pool = (AudioClip[])type.GetField("reactionVoices", F).GetValue(audio);
                Check(pool.Length == 3 && pool.All(c => c.name.StartsWith(gender == 0 ? "Man" : "Woman")), "Wrong character voice pool");
                AudioClip last = null; var used = new System.Collections.Generic.HashSet<AudioClip>();
                for (int i = 0; i < 40; i++)
                {
                    var clip = (AudioClip)type.GetMethod("NextReaction", F).Invoke(audio, null);
                    Check(clip != last, "Same reaction repeated back-to-back"); used.Add(clip); last = clip;
                }
                Check(used.Count == 3, "Not all reaction variations were selected");
                var scream = (AudioClip)type.GetField("ejectionVoice", F).GetValue(audio);
                Check(scream && scream.name == (gender == 0 ? "ManFlight" : "WomanFlight") && !pool.Contains(scream), "Ejection must have a separate character scream");
                int previousReaction = (int)type.GetField("lastReaction", F).GetValue(audio);
                type.GetMethod("Launch", F).Invoke(audio, null);
                Check(((AudioSource)type.GetField("voice", F).GetValue(audio)).isPlaying, "Ejection scream did not play");
                Check((int)type.GetField("lastReaction", F).GetValue(audio) == previousReaction, "Ejection still consumes an impact reaction");
            }
            await Load("MainMenu");
            var creditsButton = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Single(b => b.name == "CREDITS");
            creditsButton.onClick.Invoke(); await Task.Delay(80);
            Check(CreditsPopup.IsOpen && CreditsPopup.BlocksInput, "Main-menu credits button did not open a modal");
            var popup = UnityEngine.Object.FindAnyObjectByType<CreditsPopup>();
            var scroll = popup.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            Check(scroll.content.rect.height > scroll.viewport.rect.height, "Credits content cannot scroll");
            Check(popup.GetComponentsInChildren<UnityEngine.UI.Button>().Count(b => b.name == "SOURCE") == CreditsCatalog.Entries.Length, "A source button is missing");
            scroll.verticalNormalizedPosition = 0f; await Task.Delay(40);
            Check(scroll.content.anchoredPosition.y > 0f, "Credits scroll did not move to the notices");
            Check(popup.GetComponentsInChildren<TextMeshProUGUI>().Any(t => t.text.Contains("SIL OPEN FONT LICENSE")), "Offline font notice is not visible in credits content");
            CreditsPopup.Close(); await Task.Delay(40);
            Check(!CreditsPopup.BlocksInput, "Closing credits left menu input blocked");
            CreditsPopup.Open(); await Task.Delay(40);
            Check(UnityEngine.Object.FindObjectsByType<CreditsPopup>(FindObjectsSortMode.None).Length == 1, "Reopening credits duplicated the popup");
            CreditsPopup.Close(); await Load("RingOfFire");
            var stunt = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
            TestAccess.Run(stunt, "ToggleMenu");
            Check(!CreditsPopup.IsOpen && (bool)TestAccess.Get(stunt, "menuOpen") && Time.timeScale == 0f, "Pause menu did not pause without opening credits");
            TestAccess.Run(stunt, "ToggleMenu");
            Check(Time.timeScale == 1f, "Cannot resume from the pause menu");
            Debug.Log("[Credits and voices] PASS: both character voice pools, no repeats, vendor/source/license coverage, main-menu credits and stunt pause, scrolling, reopen and resume.");
            return "PASS: all six replacement voices and variation rules; complete credits; modal scrolling, close/reopen and pause/resume";
        }
        finally
        {
            CreditsPopup.Close(); Time.timeScale = 1f;
            if (previous < 0) PlayerPrefs.DeleteKey(VehicleLoadout.DriverKey); else PlayerPrefs.SetInt(VehicleLoadout.DriverKey, previous);
            UnityEngine.Random.state = random;
            SceneManager.LoadScene("MainMenu");
        }
    }
    static async Task Load(string scene)
    {
        var load = SceneManager.LoadSceneAsync(scene);
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(120);
    }
}
