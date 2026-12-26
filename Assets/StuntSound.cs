using UnityEngine;

internal sealed class StuntSound
{
    readonly AudioSource idle, drive, effects, voice, bones;
    readonly AudioClip[] boneBreaks;
    static int lastBoneBreak = -1;
    readonly StuntMusic music;
    readonly AudioClip eject, pins, ring, ground, flightVoice, landingVoice, net, steel, splash;
    float nextPinSound, nextStructureSound, lastImpactVoice = float.NegativeInfinity;
    bool heardNet;

    public StuntSound(GameObject host, bool woman)
    {
        idle = Loop(host, "EngineIdle");
        drive = Loop(host, "EngineDrive");
        effects = host.AddComponent<AudioSource>();
        voice = host.AddComponent<AudioSource>();
        bones = host.AddComponent<AudioSource>();
        bones.playOnAwake = false;
        bones.volume = .8f;
        boneBreaks = new[] { Clip("BoneBreak1"), Clip("BoneBreak2") };
        music = StuntMusic.Play(.23f);
        net = Clip("NetImpact");
        steel = Clip("SteelImpact");
        eject = Clip("Eject");
        pins = Clip("Pins");
        ring = Clip("FireRing");
        ground = Clip("Ground");
        splash = Clip("WaterSplash");
        flightVoice = Clip(woman ? "WomanFlight" : "ManFlight");
        landingVoice = Clip(woman ? "WomanLand" : "ManLand");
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
        OneShot(voice, flightVoice, .48f);
    }

    public void PinHit(float speed)
    {
        if (speed < 1.5f || Time.time < nextPinSound) return;
        nextPinSound = Time.time + .35f;
        music.Duck(.48f);
        OneShot(effects, pins, Mathf.Lerp(.32f, .75f, Mathf.InverseLerp(2f, 20f, speed)));
        ReactToImpact(speed);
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

    public void NetImpact(float speed)
    {
        if (heardNet || speed < 1.5f) return;
        heardNet = true;
        music.Duck(.55f);
        OneShot(effects, net, Mathf.Lerp(.50f, .90f, Mathf.InverseLerp(2f, 20f, speed)));
        ReactToImpact(speed);
    }

    public void StructureImpact(float speed, bool metal)
    {
        if (speed < 2.5f || Time.time < nextStructureSound) return;
        nextStructureSound = Time.time + .25f;
        music.Duck(.28f);
        OneShot(effects, metal ? steel : ground, Mathf.Lerp(.30f, .72f, Mathf.InverseLerp(3f, 18f, speed)));
        ReactToImpact(speed);
    }

    void ReactToImpact(float speed, bool landing = false)
    {
        if (Time.time - lastImpactVoice < (landing ? .16f : .4f)) return;
        lastImpactVoice = Time.time;
        voice.Stop();
        voice.pitch = landing ? 1f : Mathf.Lerp(1.02f, 1.15f, Mathf.InverseLerp(3f, 20f, speed));
        OneShot(voice, landingVoice, Mathf.Lerp(.47f, .72f, Mathf.InverseLerp(2f, 19f, speed)));
    }

    public void Land(float speed)
    {
        music.Duck(.65f);
        OneShot(effects, ground, Mathf.Lerp(.43f, .8f, Mathf.InverseLerp(2f, 18f, speed)));
        ReactToImpact(speed, true);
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
