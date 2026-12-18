using System.Collections.Generic;
using CarContollingScripts;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class StuntBowling : MonoBehaviour
{
    enum Phase { Countdown, Ready, Driving, Aiming, Flying, Result }
    Phase phase;
    [SerializeField] HighJumpCourse jumpCourse;
    bool tookOff, ejected;
    float jumpMetres, bestJump, showResultAt;
    bool LongJump => HighJump && StuntMenu.SelectedStunt == StuntMenu.Stunt.LongJump;
    bool HighJump => jumpCourse != null;
    [SerializeField] Transform car, seat, glass, fence, rack, backLimit, launchZone;
    [SerializeField] Transform[] driverModels;
    [SerializeField] Rigidbody carBody;
    [SerializeField] BoxCollider carCollider;
    [SerializeField] CarController carController;
    [SerializeField] Rigidbody[] pins, glassChips;
    [SerializeField] BoxCollider[] breakableCrates;
    [SerializeField] Transform[] crateSkins;
    [SerializeField] ParticleSystem wheelDustPrefab;
    [SerializeField] Material smokeMaterial, flameMaterial;
    readonly ParticleSystem[] exhaustSmoke = new ParticleSystem[2], exhaustFlame = new ParticleSystem[2];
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
    static (int scene, int round, float total, float bestJump, Pose?[] rack)? nextRound;
    Pose?[] remainingRack;
    bool[] knockedDown;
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
    int driveFinger = -1, nitroFinger = -1;
    bool desktopNitroHeld, mouseCharging;
    const float NitroAfterRelease = 3f;
    float nitroUntil;
    bool NitroActive => desktopNitroHeld || nitroFinger >= 0 || Time.unscaledTime < nitroUntil;
    Vector2 stickOrigin, stick;
    const float StickTravel = 42f;
    int round = 1, pinsDown;
    float totalScore;
    float goAt, launchForce, settledTime;
    BowlingLandingDetector landingDetector;
    Bounds runwayBounds;
    const int RoundsPerMatch = 5;
    const float CountdownSeconds = 3f, ShowGoSeconds = .7f;
    const float MaxCarSpeed = 50f, MinAimSpeed = 3f, RoadHalfWidth = 8f;
    const float AimTimeScale = .35f, FullHoldSeconds = 1f;
    const float RagdollGravityScale = .38f;
    const float SettleSeconds = .7f, MaxLandingWait = 5f, ShotTimeoutSeconds = 15f;
    const float FullAimYaw = 8f, RackAimHalfWidth = 4.35f;
    bool FacingRack => car.forward.z >= .5f;
    bool CanAim => phase == Phase.Driving && (HighJump ? (tookOff || carSpeed >= MinAimSpeed) :
        FacingRack && carSpeed >= MinAimSpeed && car.position.z >= launchZone.position.z);
    float AimCharge => Mathf.Clamp01((Time.unscaledTime - aimStartedAt) / FullHoldSeconds);
    Vector3 LaunchOrigin => driver.LaunchOrigin;
    Vector3 FlightGravity => Physics.gravity * (HighJump ? 1f : RagdollGravityScale);

    void Start()
    {
        selectedDriver = PlayerPrefs.GetInt(StuntLoadout.DriverKey, 0);
        StuntLoadout.Load().Apply(car.gameObject, carController, PlayerPrefs.GetInt(StuntLoadout.CarKey, 0));
        if (LongJump) jumpCourse.SetDistanceMode(runwayFloor);
        else if (HighJump) jumpCourse.EnableCatchSurface();
        rigs = new BowlingDriverRig[driverModels.Length];
        SelectDriver();

        knockedDown = new bool[pins.Length];
        drivingConstraints = carBody.constraints;
        carBody.constraints = RigidbodyConstraints.FreezeAll;
        pinsAtRoundStart = pins.Length;
        if (nextRound is { } carry && carry.scene == gameObject.scene.buildIndex)
        {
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
        goAt = Time.unscaledTime + CountdownSeconds;
        fixedStep = Time.fixedDeltaTime;
        baseFieldOfView = cam.fieldOfView;
        SetUpWheelDust();
        SetUpExhaust();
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

    void SetUpExhaust()
    {
        // Outlet centres on the racing coupe's rear bumper, in model metres.
        for (int i = 0; i < exhaustSmoke.Length; i++)
        {
            Vector3 outlet = new(i == 0 ? -.61f : .61f, .39f, -2.29f);
            exhaustSmoke[i] = TailpipeEmitter(outlet, false);
            exhaustFlame[i] = TailpipeEmitter(outlet, true);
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
        main.startColor = flame ? new Color(.15f, .56f, 1f, .98f) : new Color(.35f, .33f, .31f, .58f);
        main.gravityModifier = flame ? 0f : -.22f;
        main.maxParticles = flame ? 20 : 24;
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
        bool pop = driving && !boosting && throttle > .8f && carSpeed > 9f && Time.time >= nextBackfire;
        if (pop) nextBackfire = Time.time + Random.Range(.85f, 1.7f);
        for (int i = 0; i < exhaustSmoke.Length; i++)
        {
            var smoke = exhaustSmoke[i].emission;
            smoke.rateOverTime = running && !boosting ? Mathf.Lerp(5f, 16f, throttle) : 0f;
            var jet = exhaustFlame[i];
            var fire = jet.emission;
            fire.rateOverTime = boosting ? 95f : 0f;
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
        nitroFinger = -1;
        nitroUntil = 0f;
        desktopNitroHeld = mouseCharging = false;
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
        if (!HighJump || tookOff) Clock(AimTimeScale);
        arc.enabled = !HighJump;
    }

    Vector3 LaunchVelocity(Vector3 origin, float force)
    {
        if (HighJump)
        {
            Vector3 v = carBody.linearVelocity;
            if (LongJump)
                return new Vector3(Mathf.Clamp(v.x, -2f, 2f), Mathf.Clamp(v.y, 0f, 16f) + 6f,
                    Mathf.Max(12f, v.z) + Mathf.Lerp(3f, 19f, force));
            return new Vector3(Mathf.Clamp(v.x, -1f, 1f),
                Mathf.Clamp(v.y, -8f, 24f) + Mathf.Lerp(8f, 21f, force),
                Mathf.Clamp(v.z * .68f, 9f, 23f));
        }
        // Map steering across the front of the rack, even when the car is off-center.
        Vector3 heading = car.forward;
        float yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
        float aim = Mathf.Clamp(yaw / FullAimYaw, -1f, 1f);
        Vector3 target = rack.position + new Vector3(aim * RackAimHalfWidth, 1.35f, 1.3f);
        float speedFraction = Mathf.InverseLerp(MinAimSpeed, MaxCarSpeed, carSpeed);
        // Above half charge, shorten the flight to hit the rack harder on a flatter arc.
        float referenceTime = Mathf.Lerp(4.15f, 3.85f, speedFraction);
        float speedScale = Mathf.Lerp(.78f, 1.22f, force);
        float timeToRack = referenceTime / Mathf.Max(1f, speedScale);
        Vector3 velocityToRack = (target - origin) / timeToRack - .5f * FlightGravity * timeToRack;
        return velocityToRack * Mathf.Min(1f, speedScale);
    }
    void ReleaseAim()
    {
        if (!HighJump && !FacingRack)
        {
            CancelAim();
            return;
        }

        Launch(AimCharge);
    }

    void Launch(float force)
    {
        launchForce = force;
        Vector3 velocity = LaunchVelocity(LaunchOrigin, launchForce);
        flightHeading = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
        phase = Phase.Flying;
        Clock(1);
        arc.enabled = false;
        aimFinger = -1;
        ResetControls();
        ejected = true;
        driver.Launch(velocity, carBody);
        landingDetector = runwayFloor.gameObject.AddComponent<BowlingLandingDetector>();
        landingDetector.Bodies = driver.Bodies;
        BreakGlass();
    }

    // One sideways hit per launch, available on the approach to the rack.
    int queuedNudge;
    bool nudgeUsed;
    bool CanNudge => !HighJump && phase == Phase.Flying && !nudgeUsed && flightTime < 3f &&
        driver.ChestBody.position.z < rack.position.z && driver.ChestBody.position.y > runwayBounds.max.y + .6f;

    void ReadNudge()
    {
        if (!CanNudge || queuedNudge != 0) return;
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) queuedNudge = -1;
        else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) queuedNudge = 1;
        if (!Application.isMobilePlatform) return;
        TouchControlRects(out Rect left, out Rect right, out _);
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase != TouchPhase.Began) continue;
            Vector2 point = new Vector2(touch.position.x, Screen.height - touch.position.y) / GuiScale;
            if (left.Contains(point)) queuedNudge = -1;
            else if (right.Contains(point)) queuedNudge = 1;
            if (queuedNudge != 0) break;
        }
    }

    void FixedUpdate()
    {
        bool boost = NitroActive && (phase is Phase.Driving or Phase.Aiming) && throttle >= 0f && stick.y >= 0f;
        carController.DriveBowling(boost ? 1f : throttle, steering, Mathf.Max(0f, -stick.y), boost);
        ApplyRoadMotion();
        KeepCarOnRunway();
        HitCrates();
        UpdateWheelDust();
        UpdateExhaust(boost);

        if (!HighJump && (phase is Phase.Flying or Phase.Result)) UpdateFallenPins();
        if (phase != Phase.Flying) return;
        if (queuedNudge != 0 && CanNudge)
        {
            Vector3 side = Vector3.Cross(Vector3.up, flightHeading) * queuedNudge;
            driver.ApplySideHit(side);
            nudgeUsed = true;
        }
        queuedNudge = 0;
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
            if (!pin.gameObject.activeSelf) continue;
            Vector3 up = pin.rotation * Vector3.up;
            if (phase == Phase.Flying && up.y < .65f) knockedDown[i] = true;
            if (!knockedDown[i] || up.y <= .10f) continue;

            // Let a fallen pin slide and spin, but prevent its rounded belly from rocking it upright.
            Vector3 tipAxis = Vector3.Cross(Vector3.up, up).normalized;
            float tippingSpeed = Vector3.Dot(pin.angularVelocity, tipAxis);
            if (tippingSpeed < 1.5f)
                pin.angularVelocity += tipAxis * (1.5f - tippingSpeed);
        }
    }

    void UpdateShot()
    {
        flightTime += Time.fixedDeltaTime;
        if (HighJump)
        {
            Vector3 chest = driver.ChestBody.position;
            if (LongJump)
            {
                jumpMetres = Mathf.Clamp(chest.z, jumpCourse.LipZ, runwayBounds.max.z) - jumpCourse.LipZ;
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
            // Long Jump can arc beyond a side wall. Recover only after falling below the course.
            bool outsideLane =
                position.x < runwayBounds.min.x || position.x > runwayBounds.max.x ||
                position.z < runwayBounds.min.z || position.z > runwayBounds.max.z;
            if (position.y < runwayBounds.min.y - 1f || (!LongJump && outsideLane))
            {
                Vector3 chest = driver.ChestBody.position;
                Vector3 landing = new(
                    Mathf.Clamp(chest.x, runwayBounds.min.x + 3f, runwayBounds.max.x - 3f),
                    runwayBounds.max.y + 1f,
                    Mathf.Clamp(chest.z, runwayBounds.min.z + 3f, runwayBounds.max.z - 3f));
                if (LongJump)
                {
                    // Recover inside the lane, then let the driver land and settle normally.
                    Vector3 offset = landing - chest;
                    foreach (var part in driver.Bodies)
                    {
                        part.position += offset;
                        part.linearVelocity = Vector3.zero;
                        part.angularVelocity = Vector3.zero;
                    }
                    settledTime = 0f;
                    return;
                }
                FinishShot(landing - chest);
                return;
            }
        }

        if (LongJump)
        {
            settledTime = BodiesSettled(driver.Bodies) ? settledTime + Time.fixedDeltaTime : 0f;
            if (settledTime >= SettleSeconds) FinishShot(Vector3.zero);
            return;
        }

        settledTime = BodiesSettled(driver.Bodies) && BodiesSettled(pins) ? settledTime + Time.fixedDeltaTime : 0f;
        if (settledTime >= SettleSeconds || Time.fixedTime >= landingDetector.LandedAt + MaxLandingWait ||
            flightTime >= ShotTimeoutSeconds)
            FinishShot(Vector3.zero);
    }

    void FinishShot(Vector3 recoveryOffset)
    {
        if (ejected) StopDriver(recoveryOffset);
        if (HighJump)
        {
            jumpMetres = Mathf.Round(jumpMetres * 10f) / 10f;
            bestJump = Mathf.Max(bestJump, jumpMetres);
            totalScore = Mathf.Round((totalScore + jumpMetres) * 10f) / 10f;
            showResultAt = Time.time + .9f;
            phase = Phase.Result;
            return;
        }
        remainingRack = new Pose?[pins.Length];
        for (int i = 0; i < pins.Length; i++)
        {
            Rigidbody pin = pins[i];
            if (!pin.gameObject.activeSelf) continue;
            if (knockedDown[i])
                pinsDown++;
            else
                remainingRack[i] = new Pose(pin.position, pin.rotation);
        }
        totalScore += RoundPoints;
        phase = Phase.Result;
    }

    static bool BodiesSettled(IReadOnlyList<Rigidbody> bodies)
    {
        for (int i = 0; i < bodies.Count; i++)
        {
            Rigidbody body = bodies[i];
            if (body.gameObject.activeInHierarchy && !body.IsSleeping() &&
                (body.linearVelocity.sqrMagnitude > .09f || body.angularVelocity.sqrMagnitude > 1f))
                return false;
        }
        return true;
    }

    void StopDriver(Vector3 recoveryOffset)
    {
        foreach (Rigidbody body in driver.Bodies)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            if (recoveryOffset != Vector3.zero) body.position += recoveryOffset;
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
        float stopZ = HighJump ? runwayBounds.max.z - front : fence.position.z - .1f - front;
        if (HighJump && (phase is Phase.Driving or Phase.Aiming) && jumpCourse.PastLip(position))
        {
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
                FinishShot(Vector3.zero);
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
        if (!HighJump && (phase is Phase.Ready or Phase.Driving or Phase.Aiming) && position.z >= stopZ - .04f)
            Launch(phase == Phase.Aiming ? AimCharge : .5f);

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

    void DrawTrajectory()
    {
        Vector3 origin = LaunchOrigin;
        Vector3 velocity = LaunchVelocity(origin, AimCharge);
        Vector3 acceleration = FlightGravity;
        float gravity = -acceleration.y;
        float duration = (velocity.y + Mathf.Sqrt(velocity.y * velocity.y + 2f * gravity * origin.y)) / gravity;
        arc.positionCount = 48;
        for (int i = 0; i < arc.positionCount; i++)
        {
            float t = duration * i / (arc.positionCount - 1);
            arc.SetPosition(i, origin + velocity * t + .5f * acceleration * t * t);
        }
    }

    void Update()
    {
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
        if (phase == Phase.Ready && (gas || stick.y > 0f || NitroActive)) phase = Phase.Driving;
        if (phase == Phase.Driving || phase == Phase.Aiming)
        {
            throttle = Input.GetKey(KeyCode.S) ? -1f : gas ? 1f : Mathf.Max(0f, stick.y);
            float keyboardSteer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            steering = Mathf.Clamp(stick.x + keyboardSteer, -1f, 1f);
        }
        if (phase == Phase.Aiming)
        {
            arc.enabled = !HighJump && FacingRack;
            if (arc.enabled) DrawTrajectory();
        }

    }
    void LateUpdate()
    {
        if (ejected) driver.ApplyPhysicsPose();
        Follow(false);
    }
    void Follow(bool snap)
    {
        bool flying = ejected;
        // LateUpdate can read the interpolated render pose instead of the last physics step.
        Vector3 focus = flying ? driver.Chest.position : car.position + Vector3.up;
        Vector3 heading = flying ? flightHeading : Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
        Vector2 framing = flying ? new Vector2(4.8f, 2f) : new Vector2(4.7f, 1.55f);
        if (HighJump && !LongJump && tookOff)
        {
            heading = new Vector3(-.84f, 0f, .54f);
            framing = new Vector2(6.8f, 2.5f);
        }
        float focusBlend = snap ? 1f : 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime);
        float framingBlend = snap ? 1f : 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
        cameraFocus = flying && HighJump ? focus : Vector3.Lerp(cameraFocus, focus, focusBlend);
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
        left = new Rect(start, bottom - 64, 68, 64);
        right = new Rect(left.xMax + 8, left.y, 68, 64);
        aim = new Rect(end - 116, bottom - BowlingHud.SpeedometerSize - 52f, 116, 44);
    }

    static Rect NitroRect(Rect charge) =>
        new Rect(charge.x, charge.y - charge.height - 8f, charge.width, charge.height);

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
        bool held = Input.GetKey(KeyCode.LeftShift) ||
            (Input.GetMouseButton(0) && NitroRect(charge).Contains(point) && !mouseCharging);
        if (desktopNitroHeld && !held) nitroUntil = Time.unscaledTime + NitroAfterRelease;
        desktopNitroHeld = held;
    }

    void ReadTouchControls()
    {
        TouchControlRects(out _, out _, out Rect aim);
        bool drivingTouchFound = false, aimFingerFound = false, nitroTouchFound = false;
        Rect nitro = NitroRect(aim);
        Rect safe = Screen.safeArea;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            bool ended = touch.phase is TouchPhase.Ended or TouchPhase.Canceled;
            if (touch.fingerId == nitroFinger)
            {
                nitroTouchFound = true;
                if (ended)
                {
                    nitroFinger = -1;
                    nitroUntil = touch.phase == TouchPhase.Ended ? Time.unscaledTime + NitroAfterRelease : 0f;
                }
                continue;
            }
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
                else if (nitro.Contains(point) && nitroFinger == -1)
                {
                    nitroFinger = touch.fingerId;
                    nitroTouchFound = true;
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
        if (nitroFinger != -1 && !nitroTouchFound)
        {
            nitroFinger = -1;
            nitroUntil = 0f;
        }
        if (!drivingTouchFound)
        {
            driveFinger = -1;
            stick = Vector2.zero;
        }
        if (aimFinger != -1 && !aimFingerFound) CancelAim();
    }

    void AdvanceRound()
    {
        int sceneIndex = gameObject.scene.buildIndex;
        // A cleared rack is reset for the next round.
        var rackToCarry = pinsDown == pinsAtRoundStart ? null : remainingRack;
        nextRound = MatchFinished ? null : (sceneIndex, round + 1, totalScore, bestJump, rackToCarry);
        SceneManager.LoadScene(sceneIndex);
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

        int roundHits = 0;
        if (!HighJump && knockedDown != null)
            foreach (bool hit in knockedDown)
                if (hit) roundHits++;
        hud.DrawScore(leftEdge, top, round, RoundsPerMatch, totalScore,
            HighJump ? "MAX JUMP" : "PINS DOWN", HighJump ? $"{bestJump:0.#} m" : $"{roundHits}/{(playing ? pinsAtRoundStart : pins.Length)}");
        hud.DrawInstruments(rightEdge, bottom,
            playing ? new Vector2(carBody.linearVelocity.x, carBody.linearVelocity.z).magnitude * 3.6f : 0f,
            force);
        if (!playing)
        {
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
            nextRound = null;
            SceneManager.LoadScene("MainMenu");
        }
        if (HighJump && ejected && phase == Phase.Flying)
            hud.DrawPrompt(new Rect(center.x - 54f, top, 108f, 30f), $"{jumpMetres:F1} m");
        if (canDrive)
        {
            string prompt = null;
            if (HighJump)
            {
                if (phase == Phase.Aiming) prompt = "Release to eject";
                else if (CanAim) prompt = mobile ? null : "Hold Space to charge force";
                else prompt = "Accelerate to charge";
            }
            else if (phase == Phase.Aiming)
                prompt = FacingRack ? "Release to launch" : "Steer toward the pins";
            else if (CanAim)
                prompt = mobile ? null : "Hold Space to charge force";
            else if (car.position.z >= launchZone.position.z)
                prompt = "Build forward speed to aim";
            if (prompt != null)
                hud.DrawPrompt(new Rect(center.x - 118f, top, 236f, 30f), prompt);

            {
                TouchControlRects(out _, out _, out Rect aim);
                Vector2 origin = driveFinger >= 0 ? stickOrigin : new Vector2(leftEdge + 58f, bottom - 58f);
                if (mobile) hud.DrawDrivePad(origin, stick, StickTravel);
                float remaining = nitroUntil - Time.unscaledTime;
                string nitroLabel = nitroFinger < 0 && !desktopNitroHeld && remaining > 0f ? $"NITRO  {Mathf.CeilToInt(remaining)}s" : "NITRO";
                hud.DrawAction(NitroRect(aim), nitroLabel, false, NitroActive);
                GUI.enabled = CanAim || phase == Phase.Aiming;
                hud.DrawAction(aim, phase == Phase.Aiming ? "RELEASE" : "CHARGE", true);
                GUI.enabled = true;
            }
        }

        if (CanNudge)
        {
            if (mobile)
            {
                TouchControlRects(out Rect left, out Rect right, out _);
                hud.DrawPrompt(left, "◀ NUDGE");
                hud.DrawPrompt(right, "NUDGE ▶");
            }
            else hud.DrawPrompt(new Rect(center.x - 90f, top, 180f, 30f), "A / D   Nudge once");
        }

        float untilGo = goAt - Time.unscaledTime;
        if (phase == Phase.Countdown || (canDrive && untilGo > -ShowGoSeconds))
            hud.DrawCountdown(center, untilGo);
        else if (phase == Phase.Result && Time.time >= showResultAt &&
                 (HighJump ? hud.DrawJumpResult(center, jumpMetres, bestJump, totalScore, MatchFinished, LongJump) :
                 hud.DrawResult(center, pinsDown, pinsAtRoundStart, PointsPerPin, MatchFinished, Mathf.RoundToInt(totalScore))))
            AdvanceRound();

        GUI.matrix = matrix;
    }
}
