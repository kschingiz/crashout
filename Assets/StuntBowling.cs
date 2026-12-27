using System.Collections.Generic;
using CarContollingScripts;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class StuntBowling : MonoBehaviour
{
    [SerializeField] FreeFallCourse freeFall;
    bool FreeFall => freeFall != null;
    Vector3[] freeFallSpin;
    string onlineRoundPlayer, onlineMatchPlayer;
    int onlineIdentityVersion;
    StuntLeaderboardPopup resultLeaderboard;
    enum Phase { Countdown, Ready, Driving, Aiming, Flying, Result }
    Phase phase;
    [SerializeField] HighJumpCourse jumpCourse;
    [SerializeField] Transform distanceOrigin;
    [SerializeField] LineRenderer[] ringRims;
    [SerializeField] Transform landingTarget;
    [SerializeField] Transform dartboard;
    [SerializeField] FootballCourse football;
    bool Football => football != null;
    int dartPoints, dartTilesHit;
    bool menuOpen;
    float menuOpenedAt;
    bool tookOff, ejected;
    Renderer harborWater;
    float WaterLevel => harborWater.transform.TransformPoint(Vector3.up * .5f).y;
    StuntWaterSplash waterSplash;
    float jumpMetres, bestJump, showResultAt;
    string recordNotice;
    StuntMenu.Stunt RecordStunt => FreeFall ? StuntMenu.Stunt.FreeFall : Football ? StuntMenu.Stunt.Football : Darts ? StuntMenu.Stunt.Darts :
        RingOfFire ? StuntMenu.Stunt.RingOfFire : LongJump ? StuntMenu.Stunt.LongJump :
        JumpEvent ? StuntMenu.Stunt.HighJump : StuntMenu.Stunt.Bowling;
    bool Darts => dartboard != null;
    bool LongJump => distanceOrigin != null;
    bool RingOfFire => ringRims != null && ringRims.Length > 0;
    FireRingCourse fireRings;
    Vector3 previousChest;
    float launchDistanceOrigin;
    float bonusUntil;
    int targetBonus;
    bool landingJudged;
    int RingBonus => (fireRings?.Hits ?? 0) * FireRingCourse.BonusPerRing;
    bool JumpEvent => jumpCourse != null || LongJump || FreeFall;
    bool RampJump => JumpEvent && !FreeFall && !Football && !RingOfFire && !Darts;
    float RampEjectZ => (LongJump ? distanceOrigin.position.z : jumpCourse.LipZ) + 3f;
    [SerializeField] Transform car, seat, glass, fence, rack, backLimit;
    [SerializeField] Transform[] driverModels;
    [SerializeField] Rigidbody carBody;
    [SerializeField] BoxCollider carCollider;
    [SerializeField] CarController carController;
    [SerializeField] Rigidbody[] pins, glassChips;
    [SerializeField] BoxCollider[] breakableCrates;
    [SerializeField] Transform[] crateSkins;
    [SerializeField] ParticleSystem wheelDustPrefab;
    [SerializeField] Material smokeMaterial, flameMaterial;
    ParticleSystem[] exhaustSmoke, exhaustFlame;
    float nextBackfire, nextDirtSpray;
    ParticleSystem looseGrit;
    readonly List<(WheelCollider wheel, ParticleSystem dust)> dustEmitters = new();
    [SerializeField] Camera cam;
    [SerializeField] LineRenderer arc;
    [SerializeField] BoxCollider runwayFloor;

    Vector3 cameraFocus, cameraHeading, flightHeading;
    Vector2 cameraFraming;
    readonly RaycastHit[] cameraHits = new RaycastHit[64];
    float cameraLead, baseFieldOfView;
    float carSpeed, aimStartedAt, flightTime, fixedStep;
    static (int scene, int round, float total, float bestJump, Pose?[] rack, string onlinePlayer)? nextRound;
    Pose?[] remainingRack;
    bool[] knockedDown, pinsInRound;
    RigidbodyConstraints drivingConstraints;
    int pinsAtRoundStart;
    bool MatchFinished => round >= RoundsPerMatch;
    int PointsPerPin => 25 * (RoundsPerMatch - round + 1);
    int RoundPoints => pinsDown * PointsPerPin;
    int selectedDriver;
    BowlingDriverRig[] rigs;
    BowlingDriverRig driver;
    float throttle, steering;
    int aimFinger = -1;
    int driveFinger = -1;
    bool mouseCharging;
    bool NitroActive => (phase is Phase.Driving or Phase.Aiming) && throttle > 0f && stick.y >= 0f;
    Vector2 stickOrigin, stick;
    const float StickTravel = 42f;
    int round = 1, pinsDown;
    float totalScore;
    float goAt, launchForce, settledTime;
    BowlingLandingDetector landingDetector;
    StuntSound stuntSound;
    readonly StuntBoneDamage boneDamage = new();
    Bounds runwayBounds;
    public const int RoundsPerMatch = 3;
    const float CountdownSeconds = 3f, ShowGoSeconds = .7f;
    const float MaxCarSpeed = 50f, RoadHalfWidth = 8f;
    const float AimTimeScale = .35f, FullHoldSeconds = 1f;
    const float RagdollGravityScale = .38f;
    const float MaxRingRagdollSpeed = 75f;
    const float SettleSeconds = .7f, MaxLandingWait = 5f, ShotTimeoutSeconds = 15f;
    const float FullAimYaw = 8f;
    bool CanAim => phase is Phase.Ready or Phase.Driving;
    float AimCharge => Mathf.Clamp01((Time.unscaledTime - aimStartedAt) / FullHoldSeconds);
    Vector3 LaunchOrigin => driver.LaunchOrigin;
    Vector3 FlightGravity => Physics.gravity * (JumpEvent ? 1f : RagdollGravityScale);

    void Start()
    {
        selectedDriver = PlayerPrefs.GetInt(StuntLoadout.DriverKey, 0);
        var model = StuntLoadout.Load().Apply(carController, carCollider, PlayerPrefs.GetInt(StuntLoadout.CarKey, 0));
        if (model)
        {
            glass.GetComponent<Renderer>().enabled = false;
            glass = model.Find("Windshield");
            seat.localPosition = glass.localPosition + model.localPosition + new Vector3(0, -.58f, -.48f);
        }
        if (FreeFall) car.position = freeFall.SpawnPoint;
        arc.enabled = false;
        harborWater = GameObject.Find("Harbor basin").GetComponent<Renderer>();
        Vector3 waterScale = harborWater.transform.localScale;
        float waterSize = FreeFall ? 12000f : 4000f;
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
        if (RingOfFire)
        {
            fireRings = new FireRingCourse(ringRims);
            carController.maxAcceleration *= 1.35f;
        }
        if (jumpCourse) jumpCourse.EnableCatchSurface();
        if (Darts)
            foreach (var tile in dartboard.GetComponentsInChildren<DartTile>()) tile.Bind(this);
        rigs = new BowlingDriverRig[driverModels.Length];
        SelectDriver();
        stuntSound = new StuntSound(gameObject, selectedDriver == 1);

        knockedDown = new bool[pins.Length];
        drivingConstraints = carBody.constraints;
        carBody.constraints = RigidbodyConstraints.FreezeAll;
        pinsAtRoundStart = pins.Length;
        onlineIdentityVersion = StuntOnline.Shared.IdentityVersion;
        onlineRoundPlayer = StuntOnline.Shared.PlayerId;
        onlineMatchPlayer = onlineRoundPlayer;
        if (nextRound is { } carry && carry.scene == gameObject.scene.buildIndex)
        {
            onlineMatchPlayer = carry.onlinePlayer == onlineRoundPlayer ? onlineRoundPlayer : null;
            round = carry.round;
            totalScore = carry.total;
            bestJump = carry.bestJump;
            for (int i = 0; carry.rack != null && i < pins.Length; i++)
            {
                if (carry.rack[i] is Pose pose)
                {
                    pins[i].position = pose.position;
                    pins[i].rotation = pose.rotation;
                }
                else
                {
                    pins[i].gameObject.SetActive(false);
                    pinsAtRoundStart--;
                }
            }
            nextRound = null;
        }
        runwayBounds = runwayFloor.bounds;
        pinsInRound = new bool[pins.Length];
        for (int i = 0; i < pins.Length; i++) pinsInRound[i] = pins[i].gameObject.activeInHierarchy;
        goAt = Time.unscaledTime + CountdownSeconds;
        fixedStep = Time.fixedDeltaTime;
        baseFieldOfView = cam.fieldOfView;
        if (FreeFall)
        {
            Launch(0f);
            freeFall.Prepare(this, driver.Bodies, driver.ChestBody, driver.IgnoreCollisionWith, (_, _) => stuntSound.RingPassed(), stuntSound.Land);
            freeFallSpin = new Vector3[driver.Bodies.Count];
            for (int i = 0; i < driver.Bodies.Count; i++) { freeFallSpin[i] = driver.Bodies[i].angularVelocity; driver.Bodies[i].isKinematic = true; }
            goAt = Time.unscaledTime + CountdownSeconds;
            phase = Phase.Countdown;
            car.gameObject.SetActive(false);
            cam.farClipPlane = 5000f;
            RenderSettings.fogStartDistance = 600f; RenderSettings.fogEndDistance = 4000f;
            cam.nearClipPlane = .12f;
        }
        else { SetUpWheelDust(); SetUpExhaust(model); }
        Follow(true);
    }

    void SelectDriver()
    {
        selectedDriver = Mathf.Clamp(selectedDriver, 0, driverModels.Length - 1);
        for (int i = 0; i < driverModels.Length; i++)
            driverModels[i].gameObject.SetActive(i == selectedDriver);
        driver = rigs[selectedDriver] ??= new BowlingDriverRig(driverModels[selectedDriver], seat);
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
            ParticleSystem dust = Instantiate(wheelDustPrefab, car);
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

    void UpdateExhaust(bool boosting)
    {
        bool driving = phase is Phase.Driving or Phase.Aiming;
        bool running = driving || phase == Phase.Ready || phase == Phase.Countdown;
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

    void UpdateWheelDust()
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

    void Clock(float rate){Time.timeScale=rate; Time.fixedDeltaTime=fixedStep*rate;}
    void OnDisable()
    {
        ResetControls();
        stuntSound?.Pause(true);
        Time.timeScale = 1;
        if (fixedStep > 0) Time.fixedDeltaTime = fixedStep;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) ResetControls();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) ResetControls();
    }

    void ResetControls()
    {
        CancelAim();
        mouseCharging = false;
        driveFinger = -1;
        stick = Vector2.zero;
        throttle = steering = 0f;
    }

    void CancelAim()
    {
        if (phase != Phase.Aiming) return;
        phase = Phase.Driving;
        aimFinger = -1;
        arc.enabled = false;
        Clock(1);
    }

    void Aim(int finger = -1)
    {
        aimStartedAt = Time.unscaledTime;
        aimFinger = finger;
        phase = Phase.Aiming;
        if (Football || !JumpEvent || tookOff || RingOfFire || Darts) Clock(AimTimeScale);
    }

    Vector3 LaunchVelocity(Vector3 origin, float force)
    {
        if (FreeFall) return Vector3.down * FreeFallCourse.FallSpeed;
        if (Football)
        {
            float charge = Mathf.Clamp01(force);
            Vector3 footballHeading = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
            float speed = Mathf.Max(0, Vector3.Dot(carBody.linearVelocity, footballHeading));
            // Carry approach speed into a physical arc instead of solving a guaranteed goal hit.
            return footballHeading * (speed + Mathf.Lerp(4f, 12f, charge)) + Vector3.up * Mathf.Lerp(4f, 19f, charge);
        }
        if (JumpEvent)
        {
            Vector3 v = carBody.linearVelocity;
            if (Darts)
            {
                float forward = Mathf.Clamp(v.z * .55f + 15f + force * 6f, 19f, 38f);
                float time = Mathf.Max((dartboard.position.z - origin.z) / forward, .25f);
                float dartYaw = Mathf.Atan2(car.forward.x, car.forward.z) * Mathf.Rad2Deg;
                Vector3 targetPoint = dartboard.position + new Vector3(Mathf.Clamp(dartYaw / FullAimYaw, -1f, 1f) * 10f,
                    (force - .55f) * 18f, 0f);
                Vector3 velocity = (targetPoint - origin) / time - .5f * FlightGravity * time;
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.15f, .6f, force));
                return new Vector3(velocity.x * lift, Mathf.Lerp(4.5f, Mathf.Min(velocity.y, 34f), lift), forward);
            }
            if (RingOfFire)
            {
                float charge = Mathf.Clamp01(force);
                Vector3 ringHeading = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
                Vector3 carry = Vector3.ProjectOnPlane(v, Vector3.up) * .65f;
                float kick = Mathf.Max(Mathf.Lerp(1f, 16f, charge), 12f - Vector3.Dot(carry, ringHeading));
                // Speed and charge create the arc; there is no correction toward a ring or target.
                // A minimum kick clears the fence even after the car has stopped against it.
                return carry + ringHeading * kick
                    + Vector3.up * (Mathf.Clamp(v.y, 0f, 4f) * .25f + Mathf.Lerp(9f, 14.5f, charge));
            }
            if (LongJump)
                return new Vector3(Mathf.Clamp(v.x, -2f, 2f), Mathf.Clamp(v.y, 0f, 16f) + 6f,
                    Mathf.Max(12f, v.z) + Mathf.Lerp(3f, 19f, force));
            return new Vector3(Mathf.Clamp(v.x, -1f, 1f),
                Mathf.Clamp(v.y, -8f, 24f) + Mathf.Lerp(8f, 21f, force),
                Mathf.Clamp(v.z * .68f, 9f, 23f));
        }
        Vector3 heading = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
        // Ejection adds a small impulse to the actual car momentum; it never aims at the rack.
        return carBody.linearVelocity + heading * Mathf.Lerp(2f, 6f, force)
            + Vector3.up * Mathf.Lerp(1.5f, 4.25f, force);
    }
    void ReleaseAim() => Launch(AimCharge);

    void Launch(float force)
    {
        launchForce = force;
        Vector3 origin = LaunchOrigin;
        if (RingOfFire) launchDistanceOrigin = origin.z;
        Vector3 velocity = LaunchVelocity(origin, launchForce);
        flightHeading = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
        phase = Phase.Flying;
        Clock(1);
        arc.enabled = false;
        aimFinger = -1;
        ResetControls();
        ejected = true;
        driver.Launch(velocity, carBody, FreeFall);
        if (RingOfFire && origin.z >= fence.position.z - 4f)
        {
            // A tumbling pose can start with its legs inside the fence at impact.
            var rails = fence.GetComponentsInChildren<Collider>();
            foreach (var part in driver.Bodies)
                foreach (var shape in part.GetComponentsInChildren<Collider>())
                    foreach (var rail in rails) Physics.IgnoreCollision(shape, rail);
        }
        foreach (var body in driver.Bodies)
        {
            if (RingOfFire || FreeFall)
            {
                // Recover a caught limb gradually instead of catapulting the jointed body out of the rim.
                body.maxDepenetrationVelocity = 3f;
                body.maxLinearVelocity = MaxRingRagdollSpeed;
                if (body.TryGetComponent<ConfigurableJoint>(out var joint)) joint.enablePreprocessing = false;
            }
            var contact = body.gameObject.AddComponent<StuntBoneContact>();
            contact.Hit = BoneHit;
            if (RingOfFire) contact.Stabilize = StabilizeRingImpact;
            if (body == driver.ChestBody)
                contact.TorsoFront = body.transform.InverseTransformDirection(driver.Front);
        }
        previousChest = driver.ChestBody.position;
        landingDetector = runwayFloor.gameObject.AddComponent<BowlingLandingDetector>();
        landingDetector.Bodies = driver.Bodies;
        landingDetector.OnImpact = stuntSound.Land;
        if (!JumpEvent)
        {
            foreach (var pin in pins)
            {
                if (!pin.gameObject.activeInHierarchy) continue;
                var contact = pin.gameObject.AddComponent<BowlingLandingDetector>();
                contact.Bodies = driver.Bodies;
                contact.OnImpact = stuntSound.PinHit;
            }
        }
        if (jumpCourse)
        {
            foreach (var body in driver.Bodies)
                body.gameObject.AddComponent<HighJumpImpactAudio>().Contact = HighJumpContact;
        }
        stuntSound.Launch();
        BreakGlass();
    }

    void StabilizeRingImpact()
    {
        // The solver can exceed its pre-step speed cap while resolving a trapped limb.
        if (phase != Phase.Flying) return;
        foreach (var body in driver.Bodies)
            body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity, MaxRingRagdollSpeed);
    }

    void BoneHit(string bone, float speed, float impulse, Vector3 point)
    {
        if (phase == Phase.Flying && !waterSplash)
            boneDamage.Record(bone, speed, impulse, point);
    }

    void HighJumpContact(Collision collision)
    {
        if (phase != Phase.Flying || collision.collider == runwayFloor) return;
        var surface = collision.collider;
        float speed = collision.relativeVelocity.magnitude;
        if (surface == jumpCourse.CatchCollider)
            stuntSound.NetImpact(speed);
        else
            stuntSound.StructureImpact(speed, jumpCourse.IsMetal(surface));
    }

    internal bool ScoreDartTile(DartTile tile, Rigidbody hitter, int points, float speed)
    {
        if ((!Darts && !FreeFall) || phase != Phase.Flying || !hitter || speed < 1f) return false;
        foreach (var body in driver.Bodies)
        {
            if (hitter != body) continue;
            if (FreeFall) return freeFall.DartHit(tile, points);
            // A broken panel must not trap another limb or kick the ragdoll back into the board.
            foreach (Collider collider in tile.GetComponentsInChildren<Collider>())
                driver.IgnoreCollisionWith(collider);
            dartPoints += points;
            dartTilesHit++;
            bonusUntil = Time.time + 1f;
            stuntSound.StructureImpact(speed, false);
            return true;
        }
        return false;
    }

    int airSteer;
    bool CanNudge => !waterSplash && phase == Phase.Flying &&
        float.IsPositiveInfinity(landingDetector.LandedAt) && (!Football || !football.Judged);

    void ReadNudge()
    {
        airSteer = 0;
        if (!CanNudge) return;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) airSteer--;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) airSteer++;
        TouchControlRects(out Rect left, out Rect right, out _);
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase is TouchPhase.Ended or TouchPhase.Canceled) continue;
            Vector2 point = new Vector2(touch.position.x, Screen.height - touch.position.y) / GuiScale;
            if (left.Contains(point)) airSteer--;
            if (right.Contains(point)) airSteer++;
        }
        airSteer = Mathf.Clamp(airSteer, -1, 1);
    }

    void FixedUpdate()
    {
        if (FreeFall)
        {
            if (phase != Phase.Flying) return;
            freeFall.Step(previousChest, driver.ChestBody.position, driver.Bodies, stick, !freeFall.Landed && !waterSplash);
            previousChest = driver.ChestBody.position;
            if (freeFall.Landed)
                foreach (var body in driver.Bodies) if (!body.isKinematic) body.AddForce(Physics.gravity, ForceMode.Acceleration);
            UpdateShot();
            return;
        }
        bool boost = NitroActive;
        carController.DriveBowling(boost ? 1f : throttle, steering, Mathf.Max(0f, -stick.y), boost);
        ApplyRoadMotion();
        KeepCarOnRunway();
        HitCrates();
        UpdateWheelDust();
        UpdateExhaust(boost);

        if (!JumpEvent && phase == Phase.Flying) UpdateFallenPins();
        if (phase != Phase.Flying) return;
        if (waterSplash) { UpdateShot(); return; }
        if (CanNudge && airSteer != 0)
        {
            Vector3 side = Vector3.Cross(Vector3.up, flightHeading);
            float steerAcceleration = RingOfFire ? 9f : 4.5f;
            // Pull the torso; the joints carry the limbs instead of moving every part together.
            driver.ChestBody.AddForce(side * (airSteer * steerAcceleration * driver.TotalMass), ForceMode.Force);
        }
        foreach (Rigidbody body in driver.Bodies)
        {
            if (!body.IsSleeping()) body.AddForce(FlightGravity, ForceMode.Acceleration);
        }
        UpdateShot();
    }

    void UpdateFallenPins()
    {
        for (int i = 0; i < pins.Length; i++)
        {
            Rigidbody pin = pins[i];
            if (!pinsInRound[i]) continue;
            if (PinIsDown(pin)) knockedDown[i] = true;
            Vector3 up = pin.rotation * Vector3.up;
            if (!pin.gameObject.activeInHierarchy || pin.isKinematic || !knockedDown[i] || up.y <= .10f) continue;

            // Let a fallen pin slide and spin, but prevent its rounded belly from rocking it upright.
            Vector3 tipAxis = Vector3.Cross(Vector3.up, up).normalized;
            float tippingSpeed = Vector3.Dot(pin.angularVelocity, tipAxis);
            if (tippingSpeed < 1.5f)
                pin.angularVelocity += tipAxis * (1.5f - tippingSpeed);
        }
    }

    bool PinIsDown(Rigidbody pin) => (pin.rotation * Vector3.up).y < .65f || PinOutOfPlay(pin);

    bool PinOutOfPlay(Rigidbody pin)
    {
        Vector3 position = pin.position;
        return !pin.gameObject.activeInHierarchy ||
            position.y < runwayBounds.max.y - .4f ||
            position.x < runwayBounds.min.x - .6f || position.x > runwayBounds.max.x + .6f ||
            position.z < runwayBounds.min.z - .6f || position.z > runwayBounds.max.z + .6f;
    }

    void UpdateShot()
    {
        flightTime += Time.fixedDeltaTime;
        if (waterSplash)
        {
            if (waterSplash.Finished) FinishShot();
            return;
        }
        if (FreeFall)
        {
            if (!float.IsPositiveInfinity(landingDetector.LandedAt)) freeFall.Land(landingDetector.LandingPoint);
            else if (driver.ChestBody.position.y <= WaterLevel)
            {
                waterSplash = StuntWaterSplash.Create(driver.Bodies, driver.ChestBody.position, WaterLevel, smokeMaterial);
                stuntSound.Splash();
            }
            if ((freeFall.Landed && Time.fixedTime - freeFall.LandedAt > 1.3f && !boneDamage.HasPresentation) || flightTime > FreeFallCourse.RoundSeconds + 30f)
                FinishShot();
            return;
        }
        if (Football)
        {
            Vector3 chest = driver.ChestBody.position;
            if (football.CheckPassage(previousChest, chest))
            {
                bonusUntil = Time.time + 2f;
                stuntSound.RingPassed();
            }
            previousChest = chest;
        }
        if (JumpEvent && !Darts && !Football)
        {
            Vector3 chest = driver.ChestBody.position;
            if (fireRings != null && float.IsPositiveInfinity(landingDetector.LandedAt))
            {
                int before = fireRings.Hits;
                fireRings.CheckPassage(previousChest, chest);
                if (fireRings.Hits > before)
                {
                    bonusUntil = Time.time + .85f;
                    stuntSound.RingPassed();
                }
            }
            if (RingOfFire && landingTarget && !landingJudged &&
                !float.IsPositiveInfinity(landingDetector.LandedAt))
            {
                landingJudged = true;
                Vector3 offset = landingDetector.LandingPoint - landingTarget.position;
                float distance = new Vector2(offset.x, offset.z).magnitude;
                targetBonus = distance <= 3f ? 350 : distance <= 6f ? 200 : distance <= 10f ? 100 : 0;
                if (targetBonus > 0) bonusUntil = Time.time + 1.5f;
            }
            previousChest = chest;
            if (LongJump)
            {
                float start = RingOfFire ? launchDistanceOrigin : distanceOrigin.position.z;
                jumpMetres = Mathf.Max(0f, Mathf.Min(chest.z, runwayBounds.max.z) - start);
            }
            else
            {
                jumpMetres = Mathf.Max(jumpMetres, chest.y - runwayBounds.max.y);
                jumpCourse.MarkHeight(jumpMetres);
            }
        }
        foreach (Rigidbody body in driver.Bodies)
        {
            Vector3 position = body.position;
            // The ocean continues beyond the finite mesh used to render it.
            if (position.y <= WaterLevel)
            {
                waterSplash = StuntWaterSplash.Create(driver.Bodies, position, WaterLevel, smokeMaterial);
                landingJudged = true;
                stuntSound.Splash();
                return;
            }
        }

        if (LongJump)
        {
            settledTime = BodiesSettled(driver.Bodies) ? settledTime + Time.fixedDeltaTime : 0f;
            if (settledTime >= SettleSeconds || ((Football || RingOfFire || Darts) && flightTime >= ShotTimeoutSeconds))
                FinishShot();
            return;
        }

        bool pinsSettled = BodiesSettled(pins, !JumpEvent);
        settledTime = BodiesSettled(driver.Bodies) && pinsSettled ? settledTime + Time.fixedDeltaTime : 0f;
        if (settledTime >= SettleSeconds || (pinsSettled && Time.fixedTime >= landingDetector.LandedAt + MaxLandingWait) ||
            flightTime >= ShotTimeoutSeconds)
            FinishShot();
    }

    void FinishShot()
    {
        if (phase == Phase.Result || boneDamage.HasPresentation) return;
        boneDamage.EndPresentation();
        Clock(1f);
        if (ejected) StopDriver();
        float previousScore = totalScore;
        if (FreeFall)
        {
            totalScore += freeFall.Score;
            showResultAt = Time.time + .25f;
        }
        else if (Football)
        {
            totalScore += football.Points;
            showResultAt = Time.time + .9f;
        }
        else if (Darts)
        {
            totalScore += dartPoints;
            showResultAt = Time.time + .9f;
        }
        else if (JumpEvent)
        {
            jumpMetres = Mathf.Round(jumpMetres * 10f) / 10f;
            bestJump = Mathf.Max(bestJump, jumpMetres);
            totalScore = Mathf.Round((totalScore + jumpMetres + RingBonus + targetBonus) * 10f) / 10f;
            showResultAt = Time.time + .9f;
        }
        else
        {
            UpdateFallenPins();
            remainingRack = new Pose?[pins.Length];
            pinsDown = 0;
            for (int i = 0; i < pins.Length; i++)
            {
                Rigidbody pin = pins[i];
                if (!pinsInRound[i]) continue;
                if (knockedDown[i])
                    pinsDown++;
                else
                    remainingRack[i] = new Pose(pin.position, pin.rotation);
                if (!pin.gameObject.activeInHierarchy || pin.isKinematic) continue;
                // Freeze the scoring snapshot so a survivor cannot fall away behind the results panel.
                pin.linearVelocity = pin.angularVelocity = Vector3.zero;
                pin.collisionDetectionMode = CollisionDetectionMode.Discrete;
                pin.isKinematic = true;
            }
            totalScore += RoundPoints;
        }
        phase = Phase.Result;
        var changes = StuntRecords.Shared.RecordRound(RecordStunt, jumpMetres,
            Mathf.Round((totalScore - previousScore) * 10f) / 10f, MatchFinished ? totalScore : null);
        // Initial guest setup can complete during the round, without changing who is playing.
        if (onlineRoundPlayer == null && onlineIdentityVersion == StuntOnline.Shared.IdentityVersion)
        {
            onlineRoundPlayer = StuntOnline.Shared.PlayerId;
            if (round == 1) onlineMatchPlayer = onlineRoundPlayer;
        }
        var submission = StuntOnline.Shared.SubmitRoundAsync(RecordStunt, Mathf.Round((totalScore - previousScore) * 10f) / 10f,
            jumpMetres, MatchFinished ? totalScore : null, onlineRoundPlayer, onlineMatchPlayer);
        if (!FreeFall && onlineRoundPlayer != null && onlineRoundPlayer == StuntOnline.Shared.PlayerId)
            resultLeaderboard = new StuntLeaderboardPopup(StuntOnline.Shared, RecordStunt, onlineRoundPlayer, MatchFinished, submission);
        recordNotice = changes == StuntRecords.Change.None ? null :
            (changes.HasFlag(StuntRecords.Change.Measurement) ? "NEW JUMP BEST!  " : "") +
            (changes.HasFlag(StuntRecords.Change.RoundScore) ? "NEW ROUND BEST!  " : "") +
            (changes.HasFlag(StuntRecords.Change.MatchScore) ? "NEW MATCH BEST!" : "");
    }

    bool BodiesSettled(IReadOnlyList<Rigidbody> bodies, bool ignoreLostPins = false)
    {
        for (int i = 0; i < bodies.Count; i++)
        {
            Rigidbody body = bodies[i];
            if (ignoreLostPins && PinOutOfPlay(body)) continue;
            if (body.gameObject.activeInHierarchy && !body.IsSleeping() &&
                (body.linearVelocity.sqrMagnitude > .09f || body.angularVelocity.sqrMagnitude > 1f))
                return false;
        }
        return true;
    }

    void StopDriver()
    {
        foreach (Rigidbody body in driver.Bodies)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
        }
    }

    void BreakGlass()
    {
        glass.gameObject.SetActive(false);
        foreach (Rigidbody chip in glassChips)
        {
            Vector3 offset = glass.right * Random.Range(-.6f, .6f) + glass.up * Random.Range(-.4f, .4f);
            chip.transform.SetPositionAndRotation(glass.position + offset, Random.rotation);
            chip.gameObject.SetActive(true);
            chip.linearVelocity = car.forward * 6f + Random.insideUnitSphere * 4f;
            Destroy(chip.gameObject, 1.4f);
        }
    }

    void ApplyRoadMotion()
    {
        if (phase != Phase.Driving && phase != Phase.Aiming) return;
        float strength = Mathf.InverseLerp(1f, 18f, carBody.linearVelocity.magnitude);
        if (strength == 0f) return;
        foreach (var wheel in carController.wheels)
        {
            if (!wheel.wheelCollider.GetGroundHit(out WheelHit hit)) continue;
            // Sample a continuous road profile under each tire so the axles react in sequence.
            float ripple = Mathf.Sin(hit.point.z * 1.17f + hit.point.x * .7f)
                + .45f * Mathf.Sin(hit.point.z * 2.3f);
            carBody.AddForceAtPosition(hit.normal * (ripple * strength * .95f), hit.point, ForceMode.Acceleration);
        }
    }

    void KeepCarOnRunway()
    {
        Vector3 position = carBody.position;
        Vector3 velocity = carBody.linearVelocity;
        float front = carCollider.bounds.max.z - car.position.z;
        bool ejectAtFence = Football || !JumpEvent || Darts || RingOfFire;
        float stopZ = ejectAtFence ? fence.position.z - .1f - front :
            (RingOfFire ? distanceOrigin.position.z : runwayBounds.max.z) - front;
        bool pastLip = LongJump ? position.z >= distanceOrigin.position.z : jumpCourse && jumpCourse.PastLip(position);
        if (RampJump && (phase is Phase.Ready or Phase.Driving or Phase.Aiming) && pastLip)
        {
            // Cross a non-solid plane after takeoff, without putting a fence on the ramp.
            if (position.z >= RampEjectZ)
            {
                Launch(phase == Phase.Aiming ? AimCharge : 0f);
                return;
            }
            bool grounded = false;
            foreach (var wheel in carController.wheels) grounded |= wheel.wheelCollider.isGrounded;
            if (!tookOff && position.y > 3f)
            {
                tookOff = !grounded;
                if (tookOff && phase == Phase.Aiming)
                {
                    Clock(AimTimeScale);
                }
            }
            if ((grounded && position.y < 2f) || position.z >= stopZ - .2f)
            {
                CancelAim();
                ResetControls();
                FinishShot();
            }
        }
        float x = Mathf.Clamp(position.x, -RoadHalfWidth, RoadHalfWidth);
        float z = Mathf.Clamp(position.z, backLimit.position.z, stopZ);
        if (position.y < runwayBounds.min.y - 1f)
        {
            CancelAim();
            carBody.linearVelocity = Vector3.zero;
            carBody.angularVelocity = Vector3.zero;
            carBody.rotation = Quaternion.identity;
            Vector3 aboveRoad = new(x, runwayBounds.max.y + 25f, z);
            float surface = Physics.Raycast(aboveRoad, Vector3.down, out RaycastHit hit, 32f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : runwayBounds.max.y;
            carBody.position = new Vector3(x, surface + 1f, z);
            return;
        }
        // Include the contact margin: physics can stop the bumper just shy of the clamp.
        if (ejectAtFence && (phase is Phase.Ready or Phase.Driving or Phase.Aiming) && position.z >= stopZ - .04f)
            Launch(Darts ? 0f : phase == Phase.Aiming ? AimCharge : RingOfFire ? 0f : .5f);

        if (x == position.x && z == position.z) return;

        if (x != position.x && velocity.x * position.x > 0f) velocity.x = 0f;
        if ((position.z > stopZ && velocity.z > 0f) ||
            (position.z < backLimit.position.z && velocity.z < 0f)) velocity.z = 0f;
        carBody.position = new Vector3(x, position.y, z);
        carBody.linearVelocity = velocity;
    }

    void HitCrates()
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
                Destroy(piece.gameObject, 1.2f);
            }
        }
    }

    void ToggleMenu()
    {
        if (menuOpen)
        {
            goAt += Time.unscaledTime - menuOpenedAt;
            menuOpen = false;
            Clock(phase == Phase.Flying && boneDamage.Remaining > 0f ? .18f : phase == Phase.Aiming ? AimTimeScale : 1f);
        }
        else
        {
            ResetControls();
            airSteer = 0;
            menuOpenedAt = Time.unscaledTime;
            menuOpen = true;
            Time.timeScale = 0f;
        }
        stuntSound.Pause(menuOpen);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (phase == Phase.Result && resultLeaderboard != null && resultLeaderboard.Visible) resultLeaderboard.Visible = false;
            else ToggleMenu();
            return;
        }
        if (menuOpen) return;
        if (phase == Phase.Flying)
        {
            if (boneDamage.Tick(Time.unscaledDeltaTime)) stuntSound.BoneBreak();
            Clock(boneDamage.Remaining > 0f ? .18f : 1f);
        }
        if (FreeFall)
        {
            if (phase == Phase.Countdown && Time.unscaledTime >= goAt)
            {
                phase = Phase.Flying;
                for (int i = 0; i < driver.Bodies.Count; i++)
                {
                    var body = driver.Bodies[i]; body.isKinematic = false;
                    body.linearVelocity = Vector3.down * FreeFallCourse.FallSpeed; body.angularVelocity = freeFallSpin[i];
                }
            }
            ReadFreeFallInput();
            return;
        }
        stuntSound.UpdateEngine(carBody.linearVelocity.magnitude, NitroActive ? 1f : throttle, ejected);
        ReadNudge();
        carSpeed = Vector3.Dot(carBody.linearVelocity, car.forward);
        if (phase == Phase.Countdown)
        {
            if (Time.unscaledTime < goAt) return;
            carBody.constraints = drivingConstraints;
            phase = Phase.Ready;
        }
        if (Application.isMobilePlatform && (phase == Phase.Ready || phase == Phase.Driving || phase == Phase.Aiming))
            ReadTouchControls();
        if (!Application.isMobilePlatform && (phase is Phase.Ready or Phase.Driving or Phase.Aiming))
            ReadDesktopActions();
        if (CanAim && Input.GetKeyDown(KeyCode.Space)) Aim();
        else if (phase == Phase.Aiming && aimFinger == -1 && Input.GetKeyUp(KeyCode.Space)) ReleaseAim();

        bool gas = Input.GetKey(KeyCode.W);
        if (phase == Phase.Ready && (gas || stick.y > 0f)) phase = Phase.Driving;
        if (phase == Phase.Driving || phase == Phase.Aiming)
        {
            throttle = Input.GetKey(KeyCode.S) ? -1f : gas ? 1f : Mathf.Max(0f, stick.y);
            float keyboardSteer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            steering = Mathf.Clamp(stick.x + keyboardSteer, -1f, 1f);
        }

    }
    void LateUpdate()
    {
        if (menuOpen) return;
        if (ejected) driver.ApplyPhysicsPose();
        Follow(false);
    }
    void Follow(bool snap)
    {
        bool flying = ejected;
        if (FreeFall)
        {
            Vector3 fallFocus = driver.Chest.position;
            cam.transform.position = fallFocus + new Vector3(0f, 3.8f, -2.4f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -12f, 5f));
            cam.fieldOfView = 62f;
            return;
        }
        if (Football && flying && football.Points > 0 && !waterSplash)
        {
            float blend = snap ? 1f : 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime);
            cam.transform.position = Vector3.Lerp(cam.transform.position, football.transform.TransformPoint(new Vector3(-4f, 13f, -36f)), blend);
            Quaternion look = Quaternion.LookRotation(football.transform.TransformPoint(new Vector3(0f, 9f, 2f)) - cam.transform.position);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, look, blend);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 48f, blend);
            return;
        }
        // LateUpdate can read the interpolated render pose instead of the last physics step.
        Vector3 focus = flying ? driver.Chest.position : car.position + Vector3.up;
        Vector3 heading = flying ? flightHeading : Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
        Vector2 framing = flying ? new Vector2(4.8f, 2f) : new Vector2(4.7f, 1.55f);
        if (JumpEvent && !LongJump && tookOff)
        {
            heading = new Vector3(-.84f, 0f, .54f);
            framing = new Vector2(6.8f, 2.5f);
        }
        float focusBlend = snap ? 1f : 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime);
        float framingBlend = snap ? 1f : 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
        cameraFocus = flying && JumpEvent ? focus : Vector3.Lerp(cameraFocus, focus, focusBlend);
        cameraHeading = snap ? heading : Vector3.Slerp(cameraHeading, heading, framingBlend);
        cameraFraming = Vector2.Lerp(cameraFraming, framing, framingBlend);
        cameraLead = Mathf.Lerp(cameraLead, flying ? .4f : 4.2f, framingBlend);
        float fov = baseFieldOfView + (flying ? 0f : 6f * Mathf.Clamp01(carSpeed / MaxCarSpeed));
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, framingBlend);
        Vector3 eye = cameraFocus - cameraHeading * cameraFraming.x + Vector3.up * cameraFraming.y;
        Vector3 shoulder = Vector3.Cross(Vector3.up, cameraHeading) * .62f;
        if (!flying && !tookOff) eye += shoulder;
        eye.y = Mathf.Max(eye.y, 1.9f);
        if (LongJump)
        {
            // Clear the full near plane, including its outside corners on wide phones.
            float halfHeight = cam.nearClipPlane * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            float clearance = new Vector3(halfHeight * cam.aspect, halfHeight, cam.nearClipPlane).magnitude + .08f;
            Vector3 anchor = focus + Vector3.up * clearance;
            eye = ClearCameraPosition(anchor, eye, clearance);
            if ((eye - anchor).sqrMagnitude < 4f)
            {
                Vector3 raised = ClearCameraPosition(anchor, anchor + Vector3.up * 4f - cameraHeading, clearance);
                if ((raised - anchor).sqrMagnitude > (eye - anchor).sqrMagnitude) eye = raised;
            }
            // A sweep starting inside a ramp or parapet can miss it. Probe from above its top.
            Vector3 probe = eye + Vector3.up * 18f;
            int hits = Physics.RaycastNonAlloc(probe, Vector3.down, cameraHits, 18f + clearance * 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = cameraHits[i];
                if (hit.rigidbody || hit.normal.y < .35f) continue;
                eye.y = Mathf.Max(eye.y, hit.point.y + clearance / hit.normal.y);
            }
        }
        cam.transform.position = eye;
        cam.transform.LookAt(LongJump && flying ? focus : cameraFocus + cameraHeading * cameraLead + (!flying && !tookOff ? shoulder : Vector3.zero));
    }

    Vector3 ClearCameraPosition(Vector3 focus, Vector3 eye, float clearance)
    {
        Vector3 offset = eye - focus;
        float distance = offset.magnitude;
        Vector3 direction = offset.normalized;
        int count = Physics.SphereCastNonAlloc(focus, clearance, direction, cameraHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Transform rigRoot = ejected ? driver.ChestBody.transform.parent : car;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = cameraHits[i];
            if (hit.collider.transform.IsChildOf(rigRoot)) continue;
            distance = Mathf.Min(distance, Mathf.Max(.05f, hit.distance - .08f));
        }
        return focus + direction * distance;
    }

    float GuiScale => Mathf.Min(Screen.width / 800f, Screen.height / 450f);

    void TouchControlRects(out Rect left, out Rect right, out Rect aim)
    {
        Rect safe = Screen.safeArea;
        float start = safe.xMin / GuiScale + 16;
        float end = safe.xMax / GuiScale - 16;
        float bottom = (Screen.height - safe.yMin) / GuiScale - 16;
        left = new Rect(start, bottom - 92, 104, 92);
        right = new Rect(left.xMax + 12, left.y, 104, 92);
        aim = new Rect(end - 116, bottom - BowlingHud.SpeedometerSize - 52f, 116, 44);
    }

    static float StickAxis(float drag)
    {
        return Mathf.Sign(drag) * Mathf.InverseLerp(5f, StickTravel, Mathf.Abs(drag));
    }

    void ReadDesktopActions()
    {
        TouchControlRects(out _, out _, out Rect charge);
        Vector2 point = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / GuiScale;
        if (Input.GetMouseButtonDown(0) && charge.Contains(point) && CanAim)
        {
            Aim();
            mouseCharging = true;
        }
        if (mouseCharging && Input.GetMouseButtonUp(0))
        {
            mouseCharging = false;
            if (phase == Phase.Aiming) ReleaseAim();
        }
    }

    void ReadTouchControls()
    {
        TouchControlRects(out _, out _, out Rect aim);
        bool drivingTouchFound = false, aimFingerFound = false;
        Rect safe = Screen.safeArea;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            bool ended = touch.phase is TouchPhase.Ended or TouchPhase.Canceled;
            if (touch.fingerId == aimFinger)
            {
                aimFingerFound = true;
                if (touch.phase == TouchPhase.Ended)
                {
                    ReleaseAim();
                    if (phase == Phase.Flying) return;
                }
                else if (ended) CancelAim();
                continue;
            }
            Vector2 point = new Vector2(touch.position.x, Screen.height - touch.position.y) / GuiScale;
            if (touch.phase == TouchPhase.Began)
            {
                if (driveFinger == -1 && safe.Contains(touch.position) && touch.position.x < safe.center.x)
                {
                    driveFinger = touch.fingerId;
                    stickOrigin = point;
                }
                else if (aim.Contains(point) && CanAim)
                {
                    Aim(touch.fingerId);
                    aimFingerFound = true;
                }
            }
            if (touch.fingerId != driveFinger || ended) continue;
            drivingTouchFound = true;
            Vector2 delta = point - stickOrigin;
            stick = new Vector2(StickAxis(delta.x), StickAxis(-delta.y));
        }
        if (!drivingTouchFound)
        {
            driveFinger = -1;
            stick = Vector2.zero;
        }
        if (aimFinger != -1 && !aimFingerFound) CancelAim();
    }

    Vector2 FreeFallPad
    {
        get
        {
            Rect safe = Screen.safeArea;
            return new Vector2(safe.xMin / GuiScale + 70f, (Screen.height - safe.yMin) / GuiScale - 96f);
        }
    }
    void ReadFreeFallInput()
    {
        if (phase != Phase.Flying || freeFall.Landed || waterSplash) { stick = Vector2.zero; return; }
        Vector2 origin = FreeFallPad;
        bool found = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            Vector2 point = new Vector2(touch.position.x, Screen.height - touch.position.y) / GuiScale;
            if (touch.phase == TouchPhase.Began && driveFinger == -1 && Vector2.Distance(point, origin) < 65f) driveFinger = touch.fingerId;
            if (touch.fingerId != driveFinger) continue;
            found = touch.phase is not (TouchPhase.Ended or TouchPhase.Canceled);
            if (found) stick = Vector2.ClampMagnitude(new Vector2(point.x - origin.x, origin.y - point.y) / StickTravel, 1f);
        }
        if (driveFinger >= 0 && !found) { driveFinger = -1; stick = Vector2.zero; }
        if (Application.isMobilePlatform) return;
        Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / GuiScale;
        if (Input.GetMouseButtonDown(0) && Vector2.Distance(mouse, origin) < 65f) driveFinger = -2;
        if (driveFinger == -2)
        {
            if (Input.GetMouseButton(0)) stick = Vector2.ClampMagnitude(new Vector2(mouse.x - origin.x, origin.y - mouse.y) / StickTravel, 1f);
            else { driveFinger = -1; stick = Vector2.zero; }
        }
        else stick = Vector2.ClampMagnitude(new Vector2((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f),
            (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f)), 1f);
    }

    void AdvanceRound()
    {
        int sceneIndex = gameObject.scene.buildIndex;
        // A cleared rack is reset for the next round.
        var rackToCarry = pinsDown == pinsAtRoundStart ? null : remainingRack;
        nextRound = MatchFinished ? null : (sceneIndex, round + 1, totalScore, bestJump, rackToCarry, onlineMatchPlayer);
        SceneManager.LoadScene(sceneIndex);
    }

    void HandleRankingChoice(BowlingHud.RankingChoice choice)
    {
        if (phase != Phase.Result) return;
        if (choice == BowlingHud.RankingChoice.Play) AdvanceRound();
        else if (choice == BowlingHud.RankingChoice.MainMenu) ReturnToMainMenu();
    }

    void ReturnToMainMenu()
    {
        nextRound = null;
        SceneManager.LoadScene("MainMenu");
    }

    internal void DrawHud(BowlingHud hud, bool playing)
    {
        Matrix4x4 matrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(Vector3.one * GuiScale);
        Rect safe = Screen.safeArea;
        float leftEdge = safe.xMin / GuiScale + 16f;
        float rightEdge = safe.xMax / GuiScale - 16f;
        float top = (Screen.height - safe.yMax) / GuiScale + 16f;
        float bottom = (Screen.height - safe.yMin) / GuiScale - 16f;
        Vector2 center = new((leftEdge + rightEdge) * .5f, (top + bottom) * .5f);
        bool mobile = Application.isMobilePlatform;
        bool canDrive = phase is Phase.Ready or Phase.Driving or Phase.Aiming;
        float force = playing && phase == Phase.Aiming ? AimCharge : launchForce;

        if (playing && phase == Phase.Result && Time.time >= showResultAt && resultLeaderboard != null && resultLeaderboard.Visible)
        {
            float popupHeight = Mathf.Min(resultLeaderboard.PreferredHeight, bottom - top);
            var choice = hud.DrawLeaderboardPopup(resultLeaderboard, new Rect(center.x - Mathf.Min(500f, rightEdge - leftEdge) / 2f, center.y - popupHeight / 2f,
                Mathf.Min(500f, rightEdge - leftEdge), popupHeight));
            GUI.matrix = matrix;
            HandleRankingChoice(choice);
            return;
        }

        int roundHits = 0;
        if (!JumpEvent && knockedDown != null)
            foreach (bool hit in knockedDown)
                if (hit) roundHits++;
        if (FreeFall) hud.DrawFreeFallScore(leftEdge, top, phase == Phase.Result ? totalScore : totalScore + freeFall.Score,
            driver == null ? FreeFallCourse.SpawnHeight : Mathf.Max(0f, driver.Chest.position.y - runwayBounds.max.y), boneDamage.Count);
        else if (Football) hud.DrawScore(leftEdge, top, round, RoundsPerMatch, totalScore, "GOAL", football.Points.ToString());
        else if (Darts) hud.DrawScore(leftEdge, top, round, RoundsPerMatch, totalScore, "TILES", dartTilesHit.ToString());
        else
            hud.DrawScore(leftEdge, top, round, RoundsPerMatch, totalScore,
                RingOfFire ? "RINGS" : JumpEvent ? "MAX JUMP" : "PINS DOWN", fireRings != null ? $"{fireRings.Hits}/{fireRings.Count}" : JumpEvent ? $"{bestJump:0.#} m" : $"{roundHits}/{(playing ? pinsAtRoundStart : pins.Length)}");
        if (!FreeFall && phase != Phase.Result && boneDamage.Remaining <= 0f)
        {
            if (ejected)
            {
                if (!waterSplash) hud.DrawAirSpeed(rightEdge, bottom, driver.ChestBody.linearVelocity.magnitude * 3.6f);
            }
            else
                hud.DrawInstruments(rightEdge, bottom,
                    playing ? new Vector2(carBody.linearVelocity.x, carBody.linearVelocity.z).magnitude * 3.6f : 0f, force);
        }
        if (!playing)
        {
            GUI.matrix = matrix;
            return;
        }

        if (menuOpen)
        {
            hud.DrawPausePanel(center);
            if (hud.PauseChoice(center, 0, "RESUME")) ToggleMenu();
            if (hud.PauseChoice(center, 1, "STUNT SELECT"))
                ReturnToMainMenu();
            GUI.matrix = matrix;
            return;
        }
        if (hud.MenuButton(new Rect(rightEdge - 94f, top, 44f, 44f), true))
        {
            nextRound = null;
            SceneManager.LoadScene(gameObject.scene.buildIndex);
        }
        if (hud.MenuButton(new Rect(rightEdge - 44f, top, 44f, 44f), false))
        {
            ToggleMenu();
            GUI.matrix = matrix;
            return;
        }
        if (FreeFall)
        {
            hud.DrawPrompt(new Rect(center.x - 75f, top, 150f, 30f), $"FREE FALL · {round}/{RoundsPerMatch}");
            if (Time.time < freeFall.NoticeUntil) hud.DrawPrompt(new Rect(center.x - 100f, top + 36f, 200f, 30f), freeFall.Notice);
            if (phase == Phase.Flying && !freeFall.Landed && !waterSplash)
            {
                hud.DrawDrivePad(FreeFallPad, stick, StickTravel);
                hud.DrawPrompt(new Rect(FreeFallPad.x - 55f, FreeFallPad.y + 58f, 110f, 22f), "AIR STEER");
                int seconds = Mathf.CeilToInt(Mathf.Max(0f, FreeFallCourse.RoundSeconds - flightTime));
                hud.DrawPrompt(new Rect(rightEdge - 100f, bottom - 35f, 100f, 35f), $"TIME {seconds / 60}:{seconds % 60:00}");
            }
        }
        if (waterSplash && phase == Phase.Flying)
            hud.DrawPrompt(new Rect(center.x - 118f, top, 236f, 30f), "SPLASH! SWIM BREAK");
        else if (Football && phase == Phase.Flying && Time.time < bonusUntil)
            hud.DrawPrompt(new Rect(center.x - 118f, top, 236f, 30f), $"{football.Result} +{football.Points}");
        if (!waterSplash && Darts && phase == Phase.Flying && Time.time < bonusUntil)
            hud.DrawPrompt(new Rect(center.x - 64f, top, 128f, 30f), $"{dartPoints} POINTS");
        if (!FreeFall && !waterSplash && JumpEvent && !Darts && !Football && ejected && phase == Phase.Flying)
            hud.DrawPrompt(new Rect(center.x - 64f, top, 128f, 30f), Time.time < bonusUntil
                ? (targetBonus > 0 ? $"TARGET +{targetBonus}" : $"RING +{FireRingCourse.BonusPerRing}") : $"{jumpMetres:F1} m");
        if (canDrive)
        {
            string prompt = phase == Phase.Aiming ? "Release to eject" : mobile ? null : "Hold Space to charge force";
            if (prompt != null)
                hud.DrawPrompt(new Rect(center.x - 118f, top, 236f, 30f), prompt);

            {
                TouchControlRects(out _, out _, out Rect aim);
                Vector2 origin = driveFinger >= 0 ? stickOrigin : new Vector2(leftEdge + 58f, bottom - 58f);
                if (mobile) hud.DrawDrivePad(origin, stick, StickTravel);
                GUI.enabled = CanAim || phase == Phase.Aiming;
                hud.DrawChargeButton(aim, phase == Phase.Aiming ? "RELEASE" : "CHARGE");
                GUI.enabled = true;
            }
        }

        if (!FreeFall && CanNudge)
        {
            if (mobile)
            {
                TouchControlRects(out Rect left, out Rect right, out _);
                hud.DrawSteerButton(left, false, airSteer < 0);
                hud.DrawSteerButton(right, true, airSteer > 0);
            }
            else hud.DrawPrompt(new Rect(center.x - 90f, bottom - 30f, 180f, 30f), "Hold A / D to steer");
        }

        if (playing && !menuOpen && phase == Phase.Flying && boneDamage.Remaining > 0f)
        {
            Vector3 hit = cam.WorldToScreenPoint(boneDamage.ImpactPoint);
            Vector2 anchor = new(hit.x / GuiScale, (Screen.height - hit.y) / GuiScale);
            hud.DrawBoneBreak(new Vector2(rightEdge - 105f, center.y), boneDamage,
                hit.z > 0f ? anchor : new Vector2(rightEdge - 105f, center.y));
        }
        Vector2 resultCenter = center + Vector2.right * 137f;
        if (phase == Phase.Result && Time.time >= showResultAt)
        {
            hud.DrawBoneMap(new Rect(center.x - 264f, center.y - 146f, 254f, 326f), boneDamage);
            hud.DrawRecords(resultCenter, StuntRecords.Shared.Summary(RecordStunt), recordNotice);
            if (resultLeaderboard != null && hud.LeaderboardButton(new Rect(center.x - 90f, top + 4f, 180f, 30f)))
                resultLeaderboard.Visible = true;
        }
        float untilGo = goAt - Time.unscaledTime;
        if (phase == Phase.Countdown || (canDrive && untilGo > -ShowGoSeconds))
            hud.DrawCountdown(center, untilGo);
        else if (phase == Phase.Result && Time.time >= showResultAt &&
                 (FreeFall ? hud.DrawFreeFallResult(resultCenter, freeFall.BonusScore, freeFall.LandingScore, totalScore, MatchFinished) :
                  Football ? hud.DrawFootballResult(resultCenter, waterSplash ? "SPLASH!" : football.Result, football.Points, totalScore, MatchFinished) :
                  Darts ? hud.DrawDartsResult(resultCenter, dartPoints, totalScore, MatchFinished) :
                  JumpEvent ? hud.DrawJumpResult(resultCenter, jumpMetres, bestJump, totalScore, MatchFinished, LongJump, RingOfFire, RingBonus, targetBonus) :
                 hud.DrawResult(resultCenter, pinsDown, pinsAtRoundStart, PointsPerPin, MatchFinished, Mathf.RoundToInt(totalScore))))
            AdvanceRound();

        if (phase == Phase.Result && Time.time >= showResultAt && hud.ResultMenuButton(resultCenter))
            ReturnToMainMenu();

        GUI.matrix = matrix;
    }
}
