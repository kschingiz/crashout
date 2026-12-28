using System.Collections.Generic;
using CarContollingScripts;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class StuntManager : MonoBehaviour
{
    StuntEvent stunt;
    public StuntEvent Event => stunt ? stunt : GetComponent<StuntEvent>();
    StuntDefinition Definition => StuntCatalog.Get(Event.Kind);
    string onlineRoundPlayer, onlineMatchPlayer;
    int onlineIdentityVersion;
    StuntLeaderboardPopup resultLeaderboard;
    StuntPhase phase;
    bool menuOpen;
    float menuOpenedAt;
    bool tookOff, ejected;
    Renderer harborWater;
    internal float WaterLevel => harborWater.transform.TransformPoint(Vector3.up * .5f).y;
    StuntWaterSplash waterSplash;
    float bestJump, showResultAt;
    string recordNotice;
    StuntResultView resultView;
    StuntKind RecordStunt => Event.Kind;
    Vector3 previousChest;
    float RampEjectZ => Event.RampLipZ + 3f;
    [SerializeField] Transform car, seat, glass, fence, rack, backLimit;
    [SerializeField] Transform[] driverModels;
    [SerializeField] Rigidbody carBody;
    [SerializeField] BoxCollider carCollider;
    [SerializeField] CarController carController;
    [SerializeField] Rigidbody[] glassChips;
    [SerializeField] BoxCollider[] breakableCrates;
    [SerializeField] Transform[] crateSkins;
    [SerializeField] ParticleSystem wheelDustPrefab;
    [SerializeField] Material smokeMaterial, flameMaterial;
    StuntVehicleEffects vehicleEffects;
    [SerializeField] Camera cam;
    [SerializeField] LineRenderer arc;
    [SerializeField] BoxCollider runwayFloor;

    StuntCamera stuntCamera;
    Vector3 flightHeading;
    float carSpeed, aimStartedAt, flightTime, fixedStep;
    static (int scene, int round, float total, float bestJump, object eventState, string onlinePlayer)? nextRound;
    RigidbodyConstraints drivingConstraints;
    bool MatchFinished => round >= RoundsPerMatch;
    int selectedDriver;
    BowlingDriverRig[] rigs;
    BowlingDriverRig driver;
    float throttle, steering;
    StuntInput controls;
    bool NitroActive => (phase is StuntPhase.Driving or StuntPhase.Aiming) && throttle > 0f && stick.y >= 0f;
    Vector2 stick;
    int round = 1;
    float totalScore;
    float goAt, launchForce, settledTime;
    BowlingLandingDetector landingDetector;
    StuntSound stuntSound;
    readonly StuntBoneDamage boneDamage = new();
    Bounds runwayBounds;
    public const int RoundsPerMatch = 3;
    const float CountdownSeconds = 3f;
    const float RoadHalfWidth = 8f;
    const float AimTimeScale = .35f, FullHoldSeconds = 1f;
    bool CanAim => phase is StuntPhase.Ready or StuntPhase.Driving;
    float AimCharge => Mathf.Clamp01((Time.unscaledTime - aimStartedAt) / FullHoldSeconds);
    Vector3 LaunchOrigin => driver.LaunchOrigin;
    internal Vector3 FlightGravity => Physics.gravity * Event.GravityScale;
    internal BowlingDriverRig Driver => driver;
    internal StuntSound Sound => stuntSound;
    internal Transform Car => car;
    internal Transform Fence => fence;
    internal Rigidbody CarBody => carBody;
    internal CarController CarController => carController;
    internal Camera Camera => cam;
    internal BoxCollider Floor => runwayFloor;
    internal Bounds RunwayBounds => runwayBounds;
    internal int Round => round;
    internal bool IsFlying => phase == StuntPhase.Flying;
    internal bool HasSplash => waterSplash;
    internal bool HasLanded => landingDetector != null && !float.IsPositiveInfinity(landingDetector.LandedAt);
    internal float LandedAt => landingDetector?.LandedAt ?? float.PositiveInfinity;
    internal Vector3 LandingPoint => landingDetector.LandingPoint;
    internal bool HasBonePresentation => boneDamage.HasPresentation;
    internal Vector2 Stick => stick;
    internal void BeginCountdown() { goAt = Time.unscaledTime + CountdownSeconds; phase = StuntPhase.Countdown; }

    void Start()
    {
        stunt = GetComponent<StuntEvent>();
        if (!stunt) throw new System.InvalidOperationException("The scene needs one StuntEvent component.");
        controls = new StuntInput(Aim, ReleaseAim, CancelAim);
        selectedDriver = PlayerPrefs.GetInt(StuntLoadout.DriverKey, 0);
        var model = StuntLoadout.Load().Apply(carController, carCollider, PlayerPrefs.GetInt(StuntLoadout.CarKey, 0));
        if (model)
        {
            glass.GetComponent<Renderer>().enabled = false;
            glass = model.Find("Windshield");
            seat.localPosition = glass.localPosition + model.localPosition + new Vector3(0, -.58f, -.48f);
        }
        stunt.PositionVehicle(car);
        arc.enabled = false;
        harborWater = StuntWaterSplash.PrepareSurface(!stunt.UsesCar);
        rigs = new BowlingDriverRig[driverModels.Length];
        SelectDriver();
        stuntSound = new StuntSound(gameObject, selectedDriver == 1);
        drivingConstraints = carBody.constraints;
        carBody.constraints = RigidbodyConstraints.FreezeAll;
        runwayBounds = runwayFloor.bounds;
        fixedStep = Time.fixedDeltaTime;
        stuntCamera = new StuntCamera(cam);
        stunt.Bind(this);
        onlineIdentityVersion = StuntOnline.Shared.IdentityVersion;
        onlineRoundPlayer = StuntOnline.Shared.PlayerId;
        onlineMatchPlayer = onlineRoundPlayer;
        if (nextRound is { } carry && carry.scene == gameObject.scene.buildIndex)
        {
            onlineMatchPlayer = carry.onlinePlayer == onlineRoundPlayer ? onlineRoundPlayer : null;
            round = carry.round; totalScore = carry.total; bestJump = carry.bestJump;
            stunt.RestoreRound(carry.eventState);
            nextRound = null;
        }
        BeginCountdown();
        stunt.StartRound();
        if (stunt.UsesCar) vehicleEffects = new StuntVehicleEffects(carController, carBody, model, wheelDustPrefab, smokeMaterial, flameMaterial);
        Follow(true);
    }

    void SelectDriver()
    {
        selectedDriver = Mathf.Clamp(selectedDriver, 0, driverModels.Length - 1);
        for (int i = 0; i < driverModels.Length; i++)
            driverModels[i].gameObject.SetActive(i == selectedDriver);
        driver = rigs[selectedDriver] ??= new BowlingDriverRig(driverModels[selectedDriver], seat);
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
        controls?.Reset();
        stick = Vector2.zero;
        throttle = steering = 0f;
    }

    void CancelAim()
    {
        if (phase != StuntPhase.Aiming) return;
        phase = StuntPhase.Driving;
        if (controls != null) controls.aimFinger = -1;
        arc.enabled = false;
        Clock(1);
    }

    void Aim(int finger = -1)
    {
        aimStartedAt = Time.unscaledTime;
        controls.aimFinger = finger;
        phase = StuntPhase.Aiming;
        if (!Event.UsesRamp || tookOff) Clock(AimTimeScale);
    }

    Vector3 LaunchVelocity(Vector3 origin, float force) => Event.LaunchVelocity(origin, force);

    void ReleaseAim() => Launch(AimCharge);

    internal void Launch(float force)
    {
        launchForce = force;
        Vector3 origin = LaunchOrigin;
        Vector3 velocity = LaunchVelocity(origin, launchForce);
        flightHeading = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
        phase = StuntPhase.Flying;
        Clock(1);
        arc.enabled = false;
        if (controls != null) controls.aimFinger = -1;
        ResetControls();
        ejected = true;
        driver.Launch(velocity, carBody, !Event.UsesCar);
        foreach (var body in driver.Bodies)
        {
            if (float.IsFinite(Event.MaxRagdollSpeed))
            {
                body.maxDepenetrationVelocity = 3f;
                body.maxLinearVelocity = Event.MaxRagdollSpeed;
                if (body.TryGetComponent<ConfigurableJoint>(out var joint)) joint.enablePreprocessing = false;
            }
            var contact = body.gameObject.AddComponent<StuntBoneContact>();
            contact.Hit = BoneHit;
            contact.Stabilize = Event.StabilizeImpact;
            if (body == driver.ChestBody) contact.TorsoFront = body.transform.InverseTransformDirection(driver.Front);
        }
        previousChest = driver.ChestBody.position;
        landingDetector = runwayFloor.gameObject.AddComponent<BowlingLandingDetector>();
        landingDetector.Bodies = driver.Bodies;
        landingDetector.OnImpact = stuntSound.Land;
        Event.OnLaunched(origin);
        stuntSound.Launch();
        StuntVehicleEffects.BreakGlass(glass, car, glassChips);
    }

    void BoneHit(string bone, float speed, float impulse, Vector3 point)
    {
        if (phase == StuntPhase.Flying && !waterSplash)
            boneDamage.Record(bone, speed, impulse, point);
    }

    internal bool ScoreDartTile(DartTile tile, Rigidbody hitter, int points, float speed)
    {
        if (phase != StuntPhase.Flying || !hitter || speed < 1f) return false;
        foreach (var body in driver.Bodies)
            if (hitter == body) return Event.ScoreTile(tile, points, speed);
        return false;
    }

    int airSteer;
    bool CanNudge => !waterSplash && phase == StuntPhase.Flying &&
        float.IsPositiveInfinity(landingDetector.LandedAt) && Event.AllowsNudge;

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
        if (Event.UsesCar)
        {
            bool boost = NitroActive;
            carController.DriveBowling(boost ? 1f : throttle, steering, Mathf.Max(0f, -stick.y), boost);
            ApplyRoadMotion();
            KeepCarOnRunway();
            StuntVehicleEffects.HitCrates(carCollider, carBody, breakableCrates, crateSkins);
            vehicleEffects.UpdateWheelDust();
            vehicleEffects.UpdateExhaust(phase is StuntPhase.Driving or StuntPhase.Aiming,
                phase is StuntPhase.Countdown or StuntPhase.Ready or StuntPhase.Driving or StuntPhase.Aiming, boost, throttle, carSpeed);
        }
        if (phase != StuntPhase.Flying) return;
        if (waterSplash) { UpdateShot(); return; }
        if (Event.UsesCar)
        {
            if (CanNudge && airSteer != 0)
            {
                Vector3 side = Vector3.Cross(Vector3.up, flightHeading);
                driver.ChestBody.AddForce(side * (airSteer * Event.NudgeAcceleration * driver.TotalMass), ForceMode.Force);
            }
            foreach (Rigidbody body in driver.Bodies)
                if (!body.IsSleeping()) body.AddForce(FlightGravity, ForceMode.Acceleration);
        }
        UpdateShot();
    }

    void UpdateShot()
    {
        flightTime += Time.fixedDeltaTime;
        if (waterSplash)
        {
            if (waterSplash.Finished) FinishShot();
            return;
        }
        Vector3 chest = driver.ChestBody.position;
        Event.StepFlight(previousChest, chest);
        previousChest = driver.ChestBody.position;
        if (Event.TryEnterWater(out Vector3 waterPoint))
        {
            waterSplash = StuntWaterSplash.Create(driver.Bodies, waterPoint, WaterLevel, smokeMaterial);
            stuntSound.Splash();
            return;
        }
        settledTime = BodiesSettled(driver.Bodies) && Event.HasSettled ? settledTime + Time.fixedDeltaTime : 0f;
        if (Event.ReadyToFinish(settledTime, flightTime)) FinishShot();
    }

    void FinishShot()
    {
        if (phase == StuntPhase.Result || boneDamage.HasPresentation) return;
        boneDamage.EndPresentation();
        Clock(1f);
        if (ejected) StopDriver();
        float roundScore = Mathf.Round(Event.FinishRound() * 10f) / 10f;
        float measurement = Event.Measurement;
        totalScore = Mathf.Round((totalScore + roundScore) * 10f) / 10f;
        bestJump = Mathf.Max(bestJump, measurement);
        showResultAt = Time.time + Event.ResultDelay;
        resultView = Event.BuildResult(totalScore, bestJump, MatchFinished);
        phase = StuntPhase.Result;
        var (changes, saved) = StuntRecords.Shared.RecordRound(RecordStunt, measurement, roundScore, MatchFinished ? totalScore : null);
        // Initial guest setup can complete during the round, without changing who is playing.
        if (onlineRoundPlayer == null && onlineIdentityVersion == StuntOnline.Shared.IdentityVersion)
        {
            onlineRoundPlayer = StuntOnline.Shared.PlayerId;
            if (round == 1) onlineMatchPlayer = onlineRoundPlayer;
        }
        var submission = StuntOnline.Shared.SubmitRoundAsync(RecordStunt, roundScore,
            measurement, MatchFinished ? totalScore : null, onlineRoundPlayer, onlineMatchPlayer);
        if (Definition.Released && onlineRoundPlayer != null && onlineRoundPlayer == StuntOnline.Shared.PlayerId)
            resultLeaderboard = new StuntLeaderboardPopup(StuntOnline.Shared, RecordStunt, onlineRoundPlayer, MatchFinished, submission, saved);
        recordNotice = !saved ? "Couldn't save this result on your device." : changes == StuntRecords.Change.None ? null :
            (changes.HasFlag(StuntRecords.Change.Measurement) ? "NEW JUMP BEST!  " : "") +
            (changes.HasFlag(StuntRecords.Change.RoundScore) ? "NEW ROUND BEST!  " : "") +
            (changes.HasFlag(StuntRecords.Change.MatchScore) ? "NEW MATCH BEST!" : "");
    }

    internal bool BodiesSettled(IReadOnlyList<Rigidbody> bodies, bool ignoreLostPins = false)
    {
        for (int i = 0; i < bodies.Count; i++)
        {
            Rigidbody body = bodies[i];
            if (ignoreLostPins && Event.IgnoreForSettling(body)) continue;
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

    void ApplyRoadMotion()
    {
        if (phase != StuntPhase.Driving && phase != StuntPhase.Aiming) return;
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
        bool ejectAtFence = !Event.UsesRamp;
        float stopZ = ejectAtFence ? fence.position.z - .1f - front :
            runwayBounds.max.z - front;
        bool pastLip = position.z >= Event.RampLipZ;
        if (Event.UsesRamp && (phase is StuntPhase.Ready or StuntPhase.Driving or StuntPhase.Aiming) && pastLip)
        {
            // Cross a non-solid plane after takeoff, without putting a fence on the ramp.
            if (position.z >= RampEjectZ)
            {
                Launch(phase == StuntPhase.Aiming ? AimCharge : 0f);
                return;
            }
            bool grounded = false;
            foreach (var wheel in carController.wheels) grounded |= wheel.wheelCollider.isGrounded;
            if (!tookOff && position.y > 3f)
            {
                tookOff = !grounded;
                if (tookOff && phase == StuntPhase.Aiming)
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
        if (ejectAtFence && (phase is StuntPhase.Ready or StuntPhase.Driving or StuntPhase.Aiming) && position.z >= stopZ - .04f)
            Launch(phase == StuntPhase.Aiming ? AimCharge : Event.AutoEjectForce);

        if (x == position.x && z == position.z) return;

        if (x != position.x && velocity.x * position.x > 0f) velocity.x = 0f;
        if ((position.z > stopZ && velocity.z > 0f) ||
            (position.z < backLimit.position.z && velocity.z < 0f)) velocity.z = 0f;
        carBody.position = new Vector3(x, position.y, z);
        carBody.linearVelocity = velocity;
    }

    void ToggleMenu()
    {
        if (menuOpen)
        {
            goAt += Time.unscaledTime - menuOpenedAt;
            menuOpen = false;
            Clock(phase == StuntPhase.Flying && boneDamage.Remaining > 0f ? .18f : phase == StuntPhase.Aiming ? AimTimeScale : 1f);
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
            if (phase == StuntPhase.Result && resultLeaderboard != null && resultLeaderboard.Visible) resultLeaderboard.Visible = false;
            else ToggleMenu();
            return;
        }
        if (menuOpen) return;
        if (phase == StuntPhase.Flying)
        {
            if (boneDamage.Tick(Time.unscaledDeltaTime)) stuntSound.BoneBreak();
            Clock(boneDamage.Remaining > 0f ? .18f : 1f);
        }
        if (!Event.UsesCar)
        {
            if (phase == StuntPhase.Countdown && Time.unscaledTime >= goAt)
            {
                phase = StuntPhase.Flying;
                Event.CountdownCompleted();
            }
            controls.ReadFreeFallInput(phase == StuntPhase.Flying && Event.AllowsAirInput);
            stick = controls.stick;
            return;
        }
        stuntSound.UpdateEngine(carBody.linearVelocity.magnitude, NitroActive ? 1f : throttle, ejected);
        ReadNudge();
        carSpeed = Vector3.Dot(carBody.linearVelocity, car.forward);
        if (phase == StuntPhase.Countdown)
        {
            if (Time.unscaledTime < goAt) return;
            carBody.constraints = drivingConstraints;
            phase = StuntPhase.Ready;
        }
        if (Application.isMobilePlatform && (phase == StuntPhase.Ready || phase == StuntPhase.Driving || phase == StuntPhase.Aiming))
        {
            controls.ReadTouchControls(CanAim);
            stick = controls.stick;
        }
        if (!Application.isMobilePlatform && (phase is StuntPhase.Ready or StuntPhase.Driving or StuntPhase.Aiming))
            controls.ReadDesktopActions(CanAim, phase == StuntPhase.Aiming);
        if (CanAim && Input.GetKeyDown(KeyCode.Space)) Aim();
        else if (phase == StuntPhase.Aiming && controls.aimFinger == -1 && Input.GetKeyUp(KeyCode.Space)) ReleaseAim();

        float drive = Input.GetKey(KeyCode.S) ? -1f : Input.GetKey(KeyCode.W) ? 1f : Mathf.Max(0f, stick.y);
        float turn = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        UpdateDriveInput(drive, turn);
    }

    void UpdateDriveInput(float drive, float keyboardSteer)
    {
        if (phase == StuntPhase.Ready && drive != 0f) phase = StuntPhase.Driving;
        if (phase is not (StuntPhase.Driving or StuntPhase.Aiming)) return;
        throttle = drive;
        steering = Mathf.Clamp(stick.x + keyboardSteer, -1f, 1f);
    }
    void LateUpdate()
    {
        if (menuOpen) return;
        if (ejected) driver.ApplyPhysicsPose();
        Follow(false);
    }
    void Follow(bool snap)
    {
        stuntCamera.Follow(new StuntCamera.Frame
        {
            Flying = ejected, FreeFall = !Event.UsesCar, JumpEvent = !Event.SmoothFlightCamera, DistanceCourse = Event.DistanceCamera, TookOff = tookOff,
            CarSpeed = carSpeed, Focus = ejected ? driver.Chest.position : car.position + Vector3.up,
            Heading = ejected ? flightHeading : Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized,
            RigRoot = ejected ? driver.ChestBody.transform.parent : car,
            Goal = ejected ? Event.CameraGoal : null
        }, snap);
    }

    float GuiScale => StuntScreen.Scale;
    void TouchControlRects(out Rect left, out Rect right, out Rect aim) => StuntScreen.ControlRects(out left, out right, out aim);

    void AdvanceRound()
    {
        int sceneIndex = gameObject.scene.buildIndex;
        nextRound = MatchFinished ? null : (sceneIndex, round + 1, totalScore, bestJump, Event.CaptureCarry(), onlineMatchPlayer);
        SceneManager.LoadScene(sceneIndex);
    }

    void ReturnToMainMenu()
    {
        nextRound = null;
        SceneManager.LoadScene("MainMenu");
    }

    internal StuntHudState CaptureHud(bool playing)
    {
        var state = new StuntHudState
        {
            Kind = Event.Kind, Phase = phase, Playing = playing, MenuOpen = menuOpen, Ejected = ejected,
            Splash = waterSplash, CanDrive = Event.UsesCar && (phase is StuntPhase.Ready or StuntPhase.Driving or StuntPhase.Aiming),
            CanAim = CanAim, CanNudge = playing && CanNudge, MatchFinished = MatchFinished,
            Round = round, Rounds = RoundsPerMatch, Score = totalScore,
            Force = playing && phase == StuntPhase.Aiming ? AimCharge : launchForce, BestJump = bestJump,
            AirSpeed = ejected && driver != null ? driver.ChestBody.linearVelocity.magnitude * 3.6f : 0f,
            CarKmh = playing ? new Vector2(carBody.linearVelocity.x, carBody.linearVelocity.z).magnitude * 3.6f : 0f,
            Altitude = driver == null ? 0f : Mathf.Max(0f, driver.Chest.position.y - runwayBounds.max.y),
            GoAt = goAt, ShowResultAt = showResultAt, FlightTime = flightTime,
            DriveFinger = controls?.driveFinger ?? -1, Stick = stick, StickOrigin = controls?.stickOrigin ?? Vector2.zero, AirSteer = airSteer,
            Records = phase == StuntPhase.Result ? StuntRecords.Shared.Summary(RecordStunt) : null, RecordNotice = recordNotice,
            BoneScreenPoint = boneDamage.Remaining > 0f ? cam.WorldToScreenPoint(boneDamage.ImpactPoint) : Vector3.zero, Damage = boneDamage,
            Leaderboard = resultLeaderboard, Result = resultView
        };
        Event.FillHud(ref state);
        return state;
    }

    internal void HandleHudAction(StuntHudAction action)
    {
        switch (action)
        {
            case StuntHudAction.TogglePause: ToggleMenu(); break;
            case StuntHudAction.Restart: nextRound = null; SceneManager.LoadScene(gameObject.scene.buildIndex); break;
            case StuntHudAction.MainMenu: ReturnToMainMenu(); break;
            case StuntHudAction.AdvanceRound when phase == StuntPhase.Result: AdvanceRound(); break;
            case StuntHudAction.OpenRankings: resultLeaderboard.Visible = true; break;
        }
    }
}
