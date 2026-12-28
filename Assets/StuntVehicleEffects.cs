using System.Collections.Generic;
using CarContollingScripts;
using UnityEngine;

internal sealed class StuntVehicleEffects
{
    readonly Transform car;
    readonly Rigidbody carBody;
    readonly CarController carController;
    readonly ParticleSystem wheelDustPrefab;
    readonly Material smokeMaterial, flameMaterial;
    ParticleSystem[] exhaustSmoke, exhaustFlame;
    float nextBackfire, nextDirtSpray;
    ParticleSystem looseGrit;
    readonly List<(WheelCollider wheel, ParticleSystem dust)> dustEmitters = new();

    public StuntVehicleEffects(CarController controller, Rigidbody body, Transform model,
        ParticleSystem dustPrefab, Material smoke, Material flame)
    {
        carController = controller; carBody = body; car = controller.transform;
        wheelDustPrefab = dustPrefab; smokeMaterial = smoke; flameMaterial = flame;
        SetUpWheelDust();
        SetUpExhaust(model);
    }

    void SetUpWheelDust()
    {
        if (!wheelDustPrefab) return;
        // One world-space system for the short ballistic spray from all four contact patches.
        var gritObject = new GameObject("Loose wheel grit");
        gritObject.transform.SetParent(car, false);
        looseGrit = gritObject.AddComponent<ParticleSystem>();
        looseGrit.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var grit = looseGrit.main;
        grit.simulationSpace = ParticleSystemSimulationSpace.World;
        grit.gravityModifier = 1f;
        grit.startSize = new ParticleSystem.MinMaxCurve(.035f, .075f);
        grit.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .36f);
        grit.startColor = new Color(.27f, .21f, .14f);
        grit.maxParticles = 48;
        var gritEmission = looseGrit.emission;
        gritEmission.enabled = false;
        var gritRenderer = looseGrit.GetComponent<ParticleSystemRenderer>();
        gritRenderer.sharedMaterial = smokeMaterial;
        gritRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        gritRenderer.receiveShadows = false;
        looseGrit.Play();
        Gradient fade = new();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(.7f, 0f), new GradientAlphaKey(.95f, .12f), new GradientAlphaKey(0f, 1f) });
        foreach (var wheel in carController.wheels)
        {
            if (!wheel.wheelCollider) continue;
            ParticleSystem dust = Object.Instantiate(wheelDustPrefab, car);
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            dust.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
            var main = dust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = false;
            main.startDelay = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.48f, .9f);
            main.startSize = new ParticleSystem.MinMaxCurve(.24f, .68f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.55f, 1.35f);
            main.startColor = new Color(.63f, .52f, .38f, .86f);
            main.maxParticles = 40;
            var color = dust.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
            var shape = dust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = .065f;
            shape.position = Vector3.zero;
            shape.rotation = Vector3.zero;
            var emission = dust.emission;
            emission.enabled = false;
            emission.rateOverDistance = 0f;
            emission.burstCount = 0;
            dust.Play();
            dustEmitters.Add((wheel.wheelCollider, dust));
        }
    }

    void SetUpExhaust(Transform model)
    {
        Vector3[] outlets = model
            ? new[] { car.InverseTransformPoint(model.Find("Exhaust").position) }
            : new Vector3[] { new(-.61f, .39f, -2.29f), new(.61f, .39f, -2.29f) };
        exhaustSmoke = new ParticleSystem[outlets.Length];
        exhaustFlame = new ParticleSystem[outlets.Length];
        for (int i = 0; i < outlets.Length; i++)
        {
            exhaustSmoke[i] = TailpipeEmitter(outlets[i], false);
            exhaustFlame[i] = TailpipeEmitter(outlets[i], true);
        }
    }

    ParticleSystem TailpipeEmitter(Vector3 outlet, bool flame)
    {
        var nozzle = new GameObject(flame ? "Exhaust flame" : "Exhaust smoke");
        nozzle.transform.SetParent(car, false);
        nozzle.transform.SetLocalPositionAndRotation(outlet, Quaternion.Euler(flame ? 0f : -9f, 180f, 0f));
        var ps = nozzle.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = flame ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        main.startLifetime = flame ? .16f : .62f;
        main.startSpeed = flame ? 5.2f : 1.1f;
        main.startSize = flame ? .24f : .22f;
        main.startColor = flame ? new Color(.24f, .66f, 1f, .98f) : new Color(.35f, .33f, .31f, .58f);
        main.gravityModifier = flame ? 0f : -.22f;
        main.maxParticles = flame ? 36 : 24;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = .038f;
        shape.angle = flame ? 6f : 15f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, flame ? .16f : 2.6f));
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        fade.color = gradient;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = flame ? flameMaterial : smokeMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        ps.Play();
        return ps;
    }

    public void UpdateExhaust(bool driving, bool running, bool boosting, float throttle, float carSpeed)
    {
        float accelerationFlame = driving ? Mathf.InverseLerp(.15f, 1f, throttle) : 0f;
        bool nitroFlame = driving && boosting;
        bool pop = driving && !boosting && throttle > .8f && carSpeed > 9f && Time.time >= nextBackfire;
        if (pop) nextBackfire = Time.time + Random.Range(.85f, 1.7f);
        for (int i = 0; i < exhaustSmoke.Length; i++)
        {
            var smoke = exhaustSmoke[i].emission;
            smoke.rateOverTime = running && !boosting ? Mathf.Lerp(5f, 16f, throttle) : 0f;
            var jet = exhaustFlame[i];
            var fire = jet.emission;
            fire.rateOverTime = nitroFlame ? 110f : 56f * accelerationFlame;
            var flame = jet.main;
            flame.startSize = nitroFlame ? .57f : Mathf.Lerp(.23f, .43f, accelerationFlame);
            flame.startLifetime = nitroFlame ? .27f : .20f;
            flame.startSpeed = nitroFlame ? 7.4f : 4.8f;
            if (pop)
            {
                var ember = new ParticleSystem.EmitParams {
                    startColor = new Color(1f, .39f, .06f), startLifetime = .10f, startSize = .22f
                };
                jet.Emit(ember, 5);
            }
        }
    }

    public void UpdateWheelDust()
    {
        float speed = carBody.linearVelocity.magnitude;
        bool scatter = speed > 2f && Time.fixedTime >= nextDirtSpray;
        if (scatter) nextDirtSpray = Time.fixedTime + Mathf.Lerp(.16f, .07f, speed / 35f);
        foreach (var (wheel, dust) in dustEmitters)
        {
            var emission = dust.emission;
            if (speed < .45f || !wheel.GetGroundHit(out WheelHit contact))
            {
                emission.enabled = false;
                continue;
            }
            Vector3 travel = Vector3.ProjectOnPlane(carBody.GetPointVelocity(contact.point), contact.normal);
            Vector3 spray = contact.normal * .65f - travel.normalized;
            dust.transform.SetPositionAndRotation(contact.point + contact.normal * .075f,
                Quaternion.FromToRotation(Vector3.forward, spray.normalized));
            float slip = Mathf.Clamp01(Mathf.Abs(contact.sidewaysSlip) + Mathf.Abs(contact.forwardSlip));
            if (scatter)
            {
                var grit = new ParticleSystem.EmitParams {
                    position = contact.point + contact.normal * .045f,
                    velocity = contact.normal * Random.Range(1f, 2.6f)
                        - travel.normalized * Random.Range(1f, 3f) + wheel.transform.right * Random.Range(-1f, 1f)
                };
                looseGrit.Emit(grit, 1);
            }
            if (!emission.enabled) dust.Emit(2);
            emission.rateOverTime = Mathf.Lerp(7f, 26f, Mathf.InverseLerp(.45f, 35f, speed)) + 20f * slip;
            emission.enabled = true;
        }
    }

    public static void BreakGlass(Transform glass, Transform car, Rigidbody[] glassChips)
    {
        glass.gameObject.SetActive(false);
        foreach (Rigidbody chip in glassChips)
        {
            Vector3 offset = glass.right * Random.Range(-.6f, .6f) + glass.up * Random.Range(-.4f, .4f);
            chip.transform.SetPositionAndRotation(glass.position + offset, Random.rotation);
            chip.gameObject.SetActive(true);
            chip.linearVelocity = car.forward * 6f + Random.insideUnitSphere * 4f;
            Object.Destroy(chip.gameObject, 1.4f);
        }
    }

    public static void HitCrates(BoxCollider carCollider, Rigidbody carBody, BoxCollider[] breakableCrates, Transform[] crateSkins)
    {
        Bounds carBounds = carCollider.bounds;
        Transform bumper = carCollider.transform;
        for (int i = 0; i < breakableCrates.Length; i++)
        {
            BoxCollider crate = breakableCrates[i];
            if (!crate.enabled || !carBounds.Intersects(crate.bounds)) continue;
            if (!Physics.ComputePenetration(carCollider, bumper.position, bumper.rotation,
                crate, crate.transform.position, crate.transform.rotation, out _, out _)) continue;

            Vector3 center = crate.bounds.center;
            Vector3 kick = Vector3.ClampMagnitude(carBody.GetPointVelocity(center) * .35f, 12f);
            crate.enabled = false;
            if (i < crateSkins.Length && crateSkins[i]) crateSkins[i].gameObject.SetActive(false);
            foreach (Rigidbody piece in crate.GetComponentsInChildren<Rigidbody>())
            {
                piece.GetComponent<Renderer>().enabled = true;
                piece.detectCollisions = false;
                piece.isKinematic = false;
                Vector3 outward = Vector3.ProjectOnPlane(piece.worldCenterOfMass - center, Vector3.up);
                piece.linearVelocity = kick + outward.normalized * Random.Range(2f, 4f)
                    + Vector3.up * Random.Range(3f, 5f);
                piece.angularVelocity = Random.onUnitSphere * Random.Range(5f, 11f);
                Object.Destroy(piece.gameObject, 1.2f);
            }
        }
    }

}
