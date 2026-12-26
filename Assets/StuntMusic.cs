using UnityEngine;

internal sealed class StuntMusic : MonoBehaviour
{
    static StuntMusic instance;
    AudioSource source;
    float baseVolume, duckUntil;

    public static StuntMusic Play(float volume)
    {
        if (!instance)
        {
            var host = new GameObject("Crashout soundtrack");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<StuntMusic>();
            var audio = host.AddComponent<AudioSource>();
            audio.clip = Resources.Load<AudioClip>("StuntAudio/Gearhead");
            audio.loop = true;
            audio.volume = 0f;
            instance.source = audio;
            if (audio.clip) audio.Play();
        }
        instance.SetVolume(volume);
        return instance;
    }

    public void SetVolume(float volume) => baseVolume = volume;

    public void Duck(float seconds) => duckUntil = Mathf.Max(duckUntil, Time.unscaledTime + seconds);

    void Update()
    {
        float target = Time.unscaledTime < duckUntil ? Mathf.Min(baseVolume, .1f) : baseVolume;
        source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * .8f);
    }
}
