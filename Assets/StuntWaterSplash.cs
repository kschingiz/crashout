using System.Collections.Generic;
using UnityEngine;

public sealed class StuntWaterSplash : MonoBehaviour
{
    const float Duration = 3.2f;
    IReadOnlyList<Rigidbody> bodies;
    readonly LineRenderer[] ripples = new LineRenderer[3];
    Material foam;
    float surface, startedAt;
    public bool Finished => Time.time - startedAt >= Duration;

    internal static Renderer PrepareSurface(bool skydiving)
    {
        var harborWater = GameObject.Find("Harbor basin").GetComponent<Renderer>();
        Vector3 waterScale = harborWater.transform.localScale;
        float waterSize = skydiving ? 12000f : 4000f;
        harborWater.transform.localScale = new Vector3(waterScale.x * waterSize / harborWater.bounds.size.x,
            waterScale.y, waterScale.z * waterSize / harborWater.bounds.size.z);
        var skybox = RenderSettings.skybox;
        if (skybox && skybox.HasProperty("_Tex") && skybox.GetTexture("_Tex") is Cubemap panorama)
        {
            var ocean = new MaterialPropertyBlock();
            harborWater.GetPropertyBlock(ocean);
            ocean.SetTexture("_Tex", panorama);
            ocean.SetColor("_Tint", skybox.GetColor("_Tint"));
            ocean.SetFloat("_Exposure", skybox.GetFloat("_Exposure"));
            ocean.SetFloat("_Rotation", skybox.GetFloat("_Rotation"));
            harborWater.SetPropertyBlock(ocean);
        }
        return harborWater;
    }

    public static StuntWaterSplash Create(IReadOnlyList<Rigidbody> bodies, Vector3 point, float surface, Material particles)
    {
        var splash = new GameObject("Ragdoll water splash").AddComponent<StuntWaterSplash>();
        splash.transform.position = new Vector3(point.x, surface + .12f, point.z);
        splash.bodies = bodies;
        splash.surface = surface;
        splash.startedAt = Time.time;
        splash.foam = new Material(particles);
        splash.foam.mainTexture = Texture2D.whiteTexture;
        if (splash.foam.HasProperty("_TintColor")) splash.foam.SetColor("_TintColor", Color.white);
        if (splash.foam.HasProperty("_Color")) splash.foam.color = Color.white;
        splash.Spray("Splash crown", 48, .7f, new Vector2(4f, 10f), new Vector2(.07f, .16f));
        splash.Spray("Bubbles", 12, .8f, new Vector2(.1f, .45f), new Vector2(.06f, .14f));
        for (int i = 0; i < splash.ripples.Length; i++)
        {
            var line = new GameObject("Expanding foam ripple").AddComponent<LineRenderer>();
            line.transform.SetParent(splash.transform, false);
            line.sharedMaterial = splash.foam;
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 64;
            line.widthMultiplier = .09f;
            for (int j = 0; j < 64; j++)
            {
                float angle = j * Mathf.PI * 2f / 64;
                line.SetPosition(j, new Vector3(Mathf.Cos(angle), i * .005f, Mathf.Sin(angle)));
            }
            splash.ripples[i] = line;
        }
        return splash;
    }

    void Spray(string name, int count, float duration, Vector2 speed, Vector2 size)
    {
        var spray = new GameObject(name).AddComponent<ParticleSystem>();
        spray.transform.SetParent(transform, false);
        spray.transform.localRotation = Quaternion.Euler(-90, 0, 0);
        spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = spray.main;
        main.loop = false;
        main.duration = duration;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, duration);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(.6f, .86f, 1f, .85f), Color.white);
        main.gravityModifier = name == "Bubbles" ? 0f : 1f;
        main.maxParticles = 140;
        var emission = spray.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
        var shape = spray.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = name == "Bubbles" ? 85f : 32f;
        shape.radius = .65f;
        var fade = spray.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        var shrink = spray.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
        var renderer = spray.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("StuntVfx/Droplet");
        if (name != "Bubbles")
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2f;
            renderer.velocityScale = .035f;
        }
        spray.Play();
    }

    void FixedUpdate()
    {
        if (Finished) return;
        float age = Time.time - startedAt;
        for (int i = 0; i < bodies.Count; i++)
        {
            var body = bodies[i];
            if (body.isKinematic) continue;
            float depth = surface + .55f - body.worldCenterOfMass.y;
            Vector3 acceleration = Physics.gravity;
            if (depth > 0)
            {
                float submerged = Mathf.Clamp01(depth * 6f);
                acceleration += (Vector3.up * (Mathf.Min(depth, 1.6f) * 42f) - body.linearVelocity * 4.5f) * submerged;
                // Limbs paddle at different times while the buoyant body bobs back up.
                body.AddTorque(new Vector3(Mathf.Sin(age * 9f + i), 0, Mathf.Cos(age * 7f + i)) * (2f * submerged), ForceMode.Acceleration);
            }
            body.AddForce(acceleration, ForceMode.Acceleration);
        }
    }

    void Update()
    {
        float age = Time.time - startedAt;
        for (int i = 0; i < ripples.Length; i++)
        {
            float t = Mathf.Max(0, age - i * .18f);
            ripples[i].enabled = age >= i * .18f && t < Duration;
            ripples[i].transform.localScale = Vector3.one * (.6f + t * (1.5f + i * .2f));
            var color = new Color(.78f, .94f, 1f, .8f * Mathf.Clamp01(1f - t / Duration));
            ripples[i].startColor = ripples[i].endColor = color;
        }
    }

    void OnDestroy() { if (foam) Destroy(foam); }
}
