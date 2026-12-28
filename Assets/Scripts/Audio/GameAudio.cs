using UnityEngine;

internal sealed class GameAudio
{
    readonly AudioSource idle, drive, effects, voice, bones;
    readonly AudioClip[] boneBreaks, reactionVoices;
    int lastReaction = -1;
    static int lastBoneBreak = -1;
    readonly MusicPlayer music;
    readonly AudioClip eject, ejectionVoice, pins, ring, ground, net, steel, splash;
    const float ImpactVoiceCooldown = 2f, MinimumVoiceImpactSpeed = 4f;
    float nextImpactSound, lastImpactVoice = float.NegativeInfinity;

    public GameAudio(GameObject host, bool woman)
    {
        idle = Loop(host, "EngineIdle");
        drive = Loop(host, "EngineDrive");
        effects = host.AddComponent<AudioSource>();
        voice = host.AddComponent<AudioSource>();
        bones = host.AddComponent<AudioSource>();
        bones.playOnAwake = false;
        bones.volume = .8f;
        boneBreaks = new[] { Clip("BoneBreak1"), Clip("BoneBreak2") };
        music = MusicPlayer.Play(.23f);
        net = Clip("NetImpact");
        steel = Clip("SteelImpact");
        eject = Clip("Eject");
        pins = Clip("Pins");
        ring = Clip("FireRing");
        ground = Clip("Ground");
        splash = Clip("WaterSplash");
        string character = woman ? "Woman" : "Man";
        ejectionVoice = Clip(character + "Flight");
        reactionVoices = new[] { Clip("Voices/" + character + "1"), Clip("Voices/" + character + "2"), Clip("Voices/" + character + "3") };
    }

    static AudioClip Clip(string name) => Resources.Load<AudioClip>("StuntAudio/" + name);

    static AudioSource Loop(GameObject host, string cue)
    {
        var source = host.AddComponent<AudioSource>();
        source.clip = Clip(cue);
        source.loop = true;
        source.volume = 0f;
        if (source.clip) source.Play();
        return source;
    }

    public void UpdateEngine(float speed, float throttle, bool ejected)
    {
        music.SetVolume(ejected ? .17f : .23f);
        float revs = Mathf.Clamp01(speed / 43f + Mathf.Abs(throttle) * .17f);
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.06f, .85f, revs));
        float fade = Mathf.Min(1f, Time.unscaledDeltaTime * 8f);
        idle.pitch = Mathf.Lerp(.9f, 1.65f, revs);
        drive.pitch = Mathf.Lerp(.78f, 1.48f, revs);
        idle.volume = Mathf.Lerp(idle.volume, ejected ? 0f : .48f * (1f - blend), fade);
        drive.volume = Mathf.Lerp(drive.volume, ejected ? 0f : .66f * blend, fade);
    }

    static void OneShot(AudioSource source, AudioClip clip, float volume)
    {
        if (clip) source.PlayOneShot(clip, volume);
    }

    public void Launch()
    {
        music.Duck(.8f);
        OneShot(effects, eject, .77f);
        voice.Stop();
        voice.pitch = 1f;
        OneShot(voice, ejectionVoice, .65f);
    }

    public void BoneBreak()
    {
        int choice = lastBoneBreak < 0 ? Random.Range(0, boneBreaks.Length) :
            (lastBoneBreak + 1 + Random.Range(0, boneBreaks.Length - 1)) % boneBreaks.Length;
        lastBoneBreak = choice;
        music.Duck(.55f);
        bones.clip = boneBreaks[choice];
        bones.Play();
    }

    public void RingPassed()
    {
        music.Duck(.3f);
        OneShot(effects, ring, .54f);
    }

    internal AudioClip ClipForSurface(ImpactMaterial material) => material switch
    {
        ImpactMaterial.Metal => steel,
        ImpactMaterial.Net => net,
        ImpactMaterial.Pins => pins,
        // Wood and glass use the existing generic impact until dedicated clips are authored.
        _ => ground
    };

    public void Impact(ImpactMaterial material, float speed)
    {
        if (speed < 1.5f || Time.time < nextImpactSound) return;
        nextImpactSound = Time.time + .25f;
        music.Duck(.4f);
        OneShot(effects, ClipForSurface(material), Mathf.Lerp(.3f, .8f, Mathf.InverseLerp(2f, 20f, speed)));
        ReactToImpact(speed);
    }

    void ReactToImpact(float speed)
    {
        if (speed < MinimumVoiceImpactSpeed || voice.isPlaying ||
            Time.unscaledTime - lastImpactVoice < ImpactVoiceCooldown) return;
        lastImpactVoice = Time.unscaledTime;
        voice.pitch = 1f;
        OneShot(voice, NextReaction(), Mathf.Lerp(.47f, .72f, Mathf.InverseLerp(2f, 19f, speed)));
    }

    AudioClip NextReaction()
    {
        lastReaction = lastReaction < 0 ? Random.Range(0, reactionVoices.Length) :
            (lastReaction + Random.Range(1, reactionVoices.Length)) % reactionVoices.Length;
        return reactionVoices[lastReaction];
    }

    public void Splash()
    {
        music.Duck(.8f);
        voice.Stop();
        OneShot(effects, splash, .95f);
    }

    public void Pause(bool paused)
    {
        if (paused) { idle.Pause(); drive.Pause(); effects.Pause(); voice.Pause(); bones.Pause(); }
        else { idle.UnPause(); drive.UnPause(); effects.UnPause(); voice.UnPause(); bones.UnPause(); }
    }
}
