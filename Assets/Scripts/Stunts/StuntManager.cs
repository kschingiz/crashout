using System.Collections.Generic;
using CarContollingScripts;
using UnityEngine;
using UnityEngine.SceneManagement;

internal enum RoundPhase { Countdown, Ready, Driving, Aiming, Flying, Result }

[DisallowMultipleComponent]
public sealed class StuntManager : MonoBehaviour
{
    StuntEvent stunt;
    public StuntEvent Event => stunt ? stunt : GetComponent<StuntEvent>();
    StuntDefinition Definition => StuntCatalog.Get(Event.Kind);
    string onlineRoundPlayer, onlineMatchPlayer;
    int onlineIdentityVersion;
    LeaderboardPopup resultLeaderboard;
    RoundPhase phase;
    bool menuOpen;
    float menuOpenedAt;
    bool tookOff, ejected;
    Renderer harborWater;
    internal float WaterLevel => harborWater.transform.TransformPoint(Vector3.up * .5f).y;
    WaterSplash waterSplash;
    float bestJump, showResultAt;
    string recordNotice;
    ResultView resultView;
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
    VehicleEffects vehicleEffects;
    [SerializeField] Camera cam;
    [SerializeField] LineRenderer arc;
    [SerializeField] BoxCollider runwayFloor;

    GameplayCamera gameplayCamera;
    Vector3 flightHeading;
    float carSpeed, aimStartedAt, flightTime, fixedStep;
    static (int scene, int round, float total, float bestJump, object eventState, string onlinePlayer)? nextRound;
    RigidbodyConstraints drivingConstraints;
    bool MatchFinished => round >= RoundsPerMatch;
    int selectedDriver;
    DriverRig[] rigs;
    DriverRig driver;
    float throttle, steering;
    GameplayInput controls;
    bool NitroActive => (phase is RoundPhase.Driving or RoundPhase.Aiming) && throttle > 0f && stick.y >= 0f;
    Vector2 stick;
    int round = 1;
    float totalScore;
    float goAt, launchForce, settledTime;
    LandingDetector landingDetector;
    GameAudio gameAudio;
    readonly BoneDamage boneDamage = new();
    Bounds runwayBounds;
    public const int RoundsPerMatch = 3;
    const float CountdownSeconds = 3f;
    const float AimTimeScale = .35f, FullHoldSeconds = 1f;
    bool CanAim => phase is RoundPhase.Ready or RoundPhase.Driving;
    float AimCharge => Mathf.Clamp01((Time.unscaledTime - aimStartedAt) / FullHoldSeconds);
    Vector3 LaunchOrigin => driver.LaunchOrigin;
    internal Vector3 FlightGravity => Physics.gravity * Event.GravityScale;
    internal DriverRig Driver => driver;
    internal GameAudio Sound => gameAudio;
    internal Transform Car => car;
    internal Transform Fence => fence;
    internal Rigidbody CarBody => carBody;
    internal CarController CarController => carController;
    internal Camera Camera => cam;
    internal BoxCollider Floor => runwayFloor;
    internal Bounds RunwayBounds => runwayBounds;
    internal int Round => round;
    internal bool IsFlying => phase == RoundPhase.Flying;
    internal bool HasSplash => waterSplash;
    internal bool HasLanded => landingDetector != null && !float.IsPositiveInfinity(landingDetector.LandedAt);
    internal float LandedAt => landingDetector?.LandedAt ?? float.PositiveInfinity;
    internal Vector3 LandingPoint => landingDetector.LandingPoint;
    internal bool HasBonePresentation => boneDamage.HasPresentation;
    internal Vector2 Stick => stick;
    internal void BeginCountdown() { goAt = Time.unscaledTime + CountdownSeconds; phase = RoundPhase.Countdown; }

    void Start()
    {
        stunt = GetComponent<StuntEvent>();
        if (!stunt) throw new System.InvalidOperationException("The scene needs one StuntEvent component.");
        controls = new GameplayInput(Aim, ReleaseAim, CancelAim);
        selectedDriver = PlayerPrefs.GetInt(VehicleLoadout.DriverKey, 0);
        var model = VehicleLoadout.Load().Apply(carController, carCollider, PlayerPrefs.GetInt(VehicleLoadout.CarKey, 0));
        if (model)
        {
            glass.GetComponent<Renderer>().enabled = false;
            glass = model.Find("Windshield");
            seat.localPosition = glass.localPosition + model.localPosition + new Vector3(0, -.58f, -.48f);
        }
        stunt.PositionVehicle(car);
        arc.enabled = false;
        harborWater = WaterSplash.PrepareSurface(!stunt.UsesCar);
        rigs = new DriverRig[driverModels.Length];
        SelectDriver();
        gameAudio = new GameAudio(gameObject, selectedDriver == 1);
        drivingConstraints = carBody.constraints;
        carBody.constraints = RigidbodyConstraints.FreezeAll;
        runwayBounds = runwayFloor.bounds;
        fixedStep = Time.fixedDeltaTime;
        gameplayCamera = new GameplayCamera(cam);
        stunt.Bind(this);
        onlineIdentityVersion = OnlineService.Shared.IdentityVersion;
        onlineRoundPlayer = OnlineService.Shared.PlayerId;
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
        if (stunt.UsesCar) vehicleEffects = new VehicleEffects(carController, carBody, model, wheelDustPrefab, smokeMaterial, flameMaterial);
        Follow(true);
    }

    void SelectDriver()
    {
        selectedDriver = Mathf.Clamp(selectedDriver, 0, driverModels.Length - 1);
        for (int i = 0; i < driverModels.Length; i++)
            driverModels[i].gameObject.SetActive(i == selectedDriver);
        driver = rigs[selectedDriver] ??= new DriverRig(driverModels[selectedDriver], seat);
    }

    void Clock(float rate){Time.timeScale=rate; Time.fixedDeltaTime=fixedStep*rate;}
    void OnDisable()
    {
        ResetControls();
        gameAudio?.Pause(true);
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
        if (phase != RoundPhase.Aiming) return;
        phase = RoundPhase.Driving;
        if (controls != null) controls.aimFinger = -1;
        arc.enabled = false;
        Clock(1);
    }

    void Aim(int finger = -1)
    {
        aimStartedAt = Time.unscaledTime;
        controls.aimFinger = finger;
        phase = RoundPhase.Aiming;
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
        phase = RoundPhase.Flying;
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
            var contact = body.gameObject.AddComponent<BoneContact>();
            contact.Hit = BoneHit;
            contact.Stabilize = Event.StabilizeImpact;
            if (body == driver.ChestBody) contact.TorsoFront = body.transform.InverseTransformDirection(driver.Front);
        }
        previousChest = driver.ChestBody.position;
        landingDetector = Event.LandingSurface.gameObject.AddComponent<LandingDetector>();
        landingDetector.Bodies = driver.Bodies;
        Event.OnLaunched(origin);
        gameAudio.Launch();
        VehicleEffects.BreakGlass(glass, car, glassChips);
    }

    void BoneHit(string bone, float speed, float impulse, Vector3 point)
    {
        if (phase == RoundPhase.Flying && !waterSplash)
            boneDamage.Record(bone, speed, impulse, point);
    }

    internal bool ScoreDartTile(DartTile tile, Rigidbody hitter, int points, float speed)
    {
        if (phase != RoundPhase.Flying || !hitter || speed < 1f) return false;
        foreach (var body in driver.Bodies)
            if (hitter == body) return Event.ScoreTile(tile, points, speed);
        return false;
    }

    int airSteer;
    bool CanNudge => !waterSplash && phase == RoundPhase.Flying &&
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
            VehicleEffects.HitCrates(carCollider, carBody, breakableCrates, crateSkins);
            vehicleEffects.UpdateWheelDust();
            vehicleEffects.UpdateExhaust(phase is RoundPhase.Driving or RoundPhase.Aiming,
                phase is RoundPhase.Countdown or RoundPhase.Ready or RoundPhase.Driving or RoundPhase.Aiming, boost, throttle, carSpeed);
        }
        if (phase != RoundPhase.Flying) return;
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
            waterSplash = WaterSplash.Create(driver.Bodies, waterPoint, WaterLevel, smokeMaterial);
            gameAudio.Splash();
            return;
        }
        settledTime = BodiesSettled(driver.TorsoBodies) && Event.HasSettled ? settledTime + Time.fixedDeltaTime : 0f;
        if (Event.ReadyToFinish(settledTime, flightTime)) FinishShot();
    }

    void FinishShot()
    {
        if (phase == RoundPhase.Result || boneDamage.HasPresentation) return;
        boneDamage.EndPresentation();
        Clock(1f);
        if (ejected) StopDriver();
        float roundScore = Mathf.Round(Event.FinishRound() * 10f) / 10f;
        float measurement = Event.Measurement;
        totalScore = Mathf.Round((totalScore + roundScore) * 10f) / 10f;
        bestJump = Mathf.Max(bestJump, measurement);
        showResultAt = Time.time + Event.ResultDelay;
        resultView = Event.BuildResult(totalScore, bestJump, MatchFinished);
        phase = RoundPhase.Result;
        var (changes, saved) = Records.Shared.RecordRound(RecordStunt, measurement, roundScore, MatchFinished ? totalScore : null);
        // Initial guest setup can complete during the round, without changing who is playing.
        if (onlineRoundPlayer == null && onlineIdentityVersion == OnlineService.Shared.IdentityVersion)
        {
            onlineRoundPlayer = OnlineService.Shared.PlayerId;
            if (round == 1) onlineMatchPlayer = onlineRoundPlayer;
        }
        var submission = OnlineService.Shared.SubmitRoundAsync(RecordStunt, roundScore,
            measurement, MatchFinished ? totalScore : null, onlineRoundPlayer, onlineMatchPlayer);
        if (Definition.Released && onlineRoundPlayer != null && onlineRoundPlayer == OnlineService.Shared.PlayerId)
            resultLeaderboard = new LeaderboardPopup(OnlineService.Shared, RecordStunt, onlineRoundPlayer, MatchFinished, submission, saved);
        recordNotice = !saved ? "Couldn't save this result on your device." : changes == Records.Change.None ? null :
            (changes.HasFlag(Records.Change.Measurement) ? "NEW JUMP BEST!  " : "") +
            (changes.HasFlag(Records.Change.RoundScore) ? "NEW ROUND BEST!  " : "") +
            (changes.HasFlag(Records.Change.MatchScore) ? "NEW MATCH BEST!" : "");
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
        if (phase != RoundPhase.Driving && phase != RoundPhase.Aiming) return;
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
        if (Event.UsesRamp && (phase is RoundPhase.Ready or RoundPhase.Driving or RoundPhase.Aiming) && pastLip)
        {
            // Cross a non-solid plane after takeoff, without putting a fence on the ramp.
            if (position.z >= RampEjectZ)
            {
                Launch(phase == RoundPhase.Aiming ? AimCharge : 0f);
                return;
            }
            bool grounded = false;
            foreach (var wheel in carController.wheels) grounded |= wheel.wheelCollider.isGrounded;
            if (!tookOff && position.y > 3f)
            {
                tookOff = !grounded;
                if (tookOff && phase == RoundPhase.Aiming)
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
        float z = Mathf.Min(position.z, stopZ);
        if (position.y < runwayBounds.min.y - 1f)
        {
            CancelAim();
            carBody.linearVelocity = Vector3.zero;
            carBody.angularVelocity = Vector3.zero;
            carBody.rotation = Quaternion.identity;
            float x = Mathf.Clamp(position.x, runwayBounds.min.x + 2f, runwayBounds.max.x - 2f);
            z = Mathf.Max(z, backLimit.position.z);
            Vector3 aboveRoad = new(x, runwayBounds.max.y + 25f, z);
            float surface = Physics.Raycast(aboveRoad, Vector3.down, out RaycastHit hit, 32f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : runwayBounds.max.y;
            carBody.position = new Vector3(x, surface + 1f, z);
            return;
        }
        // Include the contact margin: physics can stop the bumper just shy of the clamp.
        if (ejectAtFence && (phase is RoundPhase.Ready or RoundPhase.Driving or RoundPhase.Aiming) && position.z >= stopZ - .04f)
            Launch(phase == RoundPhase.Aiming ? AimCharge : Event.AutoEjectForce);

        if (z == position.z) return;

        if (position.z > stopZ && velocity.z > 0f) velocity.z = 0f;
        carBody.position = new Vector3(position.x, position.y, z);
        carBody.linearVelocity = velocity;
    }

    void ToggleMenu()
    {
        if (menuOpen)
        {
            goAt += Time.unscaledTime - menuOpenedAt;
            menuOpen = false;
            Clock(phase == RoundPhase.Flying && boneDamage.Remaining > 0f ? .18f : phase == RoundPhase.Aiming ? AimTimeScale : 1f);
        }
        else
        {
            ResetControls();
            airSteer = 0;
            menuOpenedAt = Time.unscaledTime;
            menuOpen = true;
            Time.timeScale = 0f;
        }
        gameAudio.Pause(menuOpen);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (phase == RoundPhase.Result && resultLeaderboard != null && resultLeaderboard.Visible) resultLeaderboard.Visible = false;
            else ToggleMenu();
            return;
        }
        if (menuOpen) return;
        if (phase == RoundPhase.Flying)
        {
            if (boneDamage.Tick(Time.unscaledDeltaTime)) gameAudio.BoneBreak();
            Clock(boneDamage.Remaining > 0f ? .18f : 1f);
        }
        if (!Event.UsesCar)
        {
            if (phase == RoundPhase.Countdown && Time.unscaledTime >= goAt)
            {
                phase = RoundPhase.Flying;
                Event.CountdownCompleted();
            }
            controls.ReadAirInput(phase == RoundPhase.Flying && Event.AllowsAirInput);
            stick = controls.stick;
            return;
        }
        gameAudio.UpdateEngine(carBody.linearVelocity.magnitude, NitroActive ? 1f : throttle, ejected);
        if (phase == RoundPhase.Flying && Event.AllowsAirInput)
        {
            controls.ReadAirInput(true);
            stick = controls.stick;
        }
        ReadNudge();
        carSpeed = Vector3.Dot(carBody.linearVelocity, car.forward);
        if (phase == RoundPhase.Countdown)
        {
            if (Time.unscaledTime < goAt) return;
            carBody.constraints = drivingConstraints;
            phase = RoundPhase.Ready;
        }
        if (Application.isMobilePlatform && (phase == RoundPhase.Ready || phase == RoundPhase.Driving || phase == RoundPhase.Aiming))
        {
            controls.ReadTouchControls(CanAim);
            stick = controls.stick;
        }
        if (!Application.isMobilePlatform && (phase is RoundPhase.Ready or RoundPhase.Driving or RoundPhase.Aiming))
            controls.ReadDesktopActions(CanAim, phase == RoundPhase.Aiming);
        if (CanAim && Input.GetKeyDown(KeyCode.Space)) Aim();
        else if (phase == RoundPhase.Aiming && controls.aimFinger == -1 && Input.GetKeyUp(KeyCode.Space)) ReleaseAim();

        float drive = Input.GetKey(KeyCode.S) ? -1f : Input.GetKey(KeyCode.W) ? 1f : Mathf.Max(0f, stick.y);
        float turn = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        UpdateDriveInput(drive, turn);
    }

    void UpdateDriveInput(float drive, float keyboardSteer)
    {
        if (phase == RoundPhase.Ready && drive != 0f) phase = RoundPhase.Driving;
        if (phase is not (RoundPhase.Driving or RoundPhase.Aiming)) return;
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
        gameplayCamera.Follow(new GameplayCamera.Frame
        {
            Flying = ejected, FreeFall = !Event.UsesCar, JumpEvent = !Event.SmoothFlightCamera, DistanceCourse = Event.DistanceCamera, TookOff = tookOff,
            CarSpeed = carSpeed, Focus = ejected ? driver.Chest.position : car.position + Vector3.up,
            FlightPath = Event.FlightPathCamera,
            Heading = ejected ? (Event.FlightPathCamera ? driver.ChestBody.linearVelocity.normalized : flightHeading) : Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized,
            RigRoot = ejected ? driver.ChestBody.transform.parent : car,
            Goal = ejected ? Event.CameraGoal : null
        }, snap);
    }

    float GuiScale => HudLayout.Scale;
    void TouchControlRects(out Rect left, out Rect right, out Rect aim) => HudLayout.ControlRects(out left, out right, out aim);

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

    internal HudState CaptureHud(bool playing)
    {
        var state = new HudState
        {
            Kind = Event.Kind, Phase = phase, Playing = playing, MenuOpen = menuOpen, Ejected = ejected,
            Splash = waterSplash, CanDrive = Event.UsesCar && (phase is RoundPhase.Ready or RoundPhase.Driving or RoundPhase.Aiming),
            CanAim = CanAim, CanAirSteer = playing && phase == RoundPhase.Flying && Event.AllowsAirInput, CanNudge = playing && CanNudge, MatchFinished = MatchFinished,
            Round = round, Rounds = RoundsPerMatch, Score = totalScore,
            Force = playing && phase == RoundPhase.Aiming ? AimCharge : launchForce, BestJump = bestJump,
            AirSpeed = ejected && driver != null ? driver.ChestBody.linearVelocity.magnitude * 3.6f : 0f,
            CarKmh = playing ? new Vector2(carBody.linearVelocity.x, carBody.linearVelocity.z).magnitude * 3.6f : 0f,
            Altitude = driver == null ? 0f : Mathf.Max(0f, driver.Chest.position.y - runwayBounds.max.y),
            GoAt = goAt, ShowResultAt = showResultAt, FlightTime = flightTime,
            DriveFinger = controls?.driveFinger ?? -1, Stick = stick, StickOrigin = controls?.stickOrigin ?? Vector2.zero, AirSteer = airSteer,
            Records = phase == RoundPhase.Result ? Records.Shared.Summary(RecordStunt) : null, RecordNotice = recordNotice,
            BoneScreenPoint = boneDamage.Remaining > 0f ? cam.WorldToScreenPoint(boneDamage.ImpactPoint) : Vector3.zero, Damage = boneDamage,
            Leaderboard = resultLeaderboard, Result = resultView
        };
        Event.FillHud(ref state);
        return state;
    }

    internal void HandleHudAction(HudAction action)
    {
        switch (action)
        {
            case HudAction.TogglePause: ToggleMenu(); break;
            case HudAction.Restart: nextRound = null; SceneManager.LoadScene(gameObject.scene.buildIndex); break;
            case HudAction.MainMenu: ReturnToMainMenu(); break;
            case HudAction.AdvanceRound when phase == RoundPhase.Result: AdvanceRound(); break;
            case HudAction.OpenRankings: resultLeaderboard.Visible = true; break;
        }
    }
}
