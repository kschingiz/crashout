using System.Linq;
using UnityEngine;

public sealed class StuntBowling : StuntEvent
{
    [SerializeField] Rigidbody[] pins;
    Pose?[] remainingRack;
    bool[] knockedDown, pinsInRound;
    int pinsDown, pinsAtRoundStart;
    int PointsPerPin => 25 * (StuntManager.RoundsPerMatch - Game.Round + 1);
    int RoundPoints => pinsDown * PointsPerPin;
    public override StuntKind Kind => StuntKind.Bowling;
    internal override float ResultDelay => 0f;
    internal override bool SmoothFlightCamera => true;
    internal override float GravityScale => .38f;
    internal override bool HasSettled => Game.BodiesSettled(pins, true);

    protected override void Initialize()
    {
        knockedDown = new bool[pins.Length];
        pinsInRound = pins.Select(p => p.gameObject.activeInHierarchy).ToArray();
        pinsAtRoundStart = pins.Length;
    }
    internal override void RestoreRound(object state)
    {
        if (state is not Pose?[] rack) return;
        for (int i = 0; i < pins.Length; i++)
        {
            if (rack[i] is Pose pose) { pins[i].position = pose.position; pins[i].rotation = pose.rotation; }
            else { pins[i].gameObject.SetActive(false); pinsAtRoundStart--; }
        }
        pinsInRound = pins.Select(p => p.gameObject.activeInHierarchy).ToArray();
    }
    internal override object CaptureCarry() => pinsDown == pinsAtRoundStart ? null : remainingRack;
    internal override bool IgnoreForSettling(Rigidbody body) => PinOutOfPlay(body);
    internal override Vector3 LaunchVelocity(Vector3 origin, float force) => CalculateLaunch(force, Game.CarBody.linearVelocity, Game.Car.forward);
    public static Vector3 CalculateLaunch(float force, Vector3 velocity, Vector3 forward) => velocity +
        Vector3.ProjectOnPlane(forward, Vector3.up).normalized * Mathf.Lerp(2f, 6f, force) + Vector3.up * Mathf.Lerp(1.5f, 4.25f, force);

    internal override void OnLaunched(Vector3 origin)
    {
        foreach (var pin in pins)
        {
            if (!pin.gameObject.activeInHierarchy) continue;
            var contact = pin.gameObject.AddComponent<BowlingLandingDetector>();
            contact.Bodies = Game.Driver.Bodies;
            contact.OnImpact = Game.Sound.PinHit;
        }
    }
    internal override void StepFlight(Vector3 from, Vector3 to) => UpdateFallenPins();
    void UpdateFallenPins()
    {
        for (int i = 0; i < pins.Length; i++)
        {
            Rigidbody pin = pins[i];
            if (!pinsInRound[i]) continue;
            if (PinIsDown(pin)) knockedDown[i] = true;
            Vector3 up = pin.rotation * Vector3.up;
            if (!pin.gameObject.activeInHierarchy || pin.isKinematic || !knockedDown[i] || up.y <= .10f) continue;
            Vector3 tipAxis = Vector3.Cross(Vector3.up, up).normalized;
            float tippingSpeed = Vector3.Dot(pin.angularVelocity, tipAxis);
            if (tippingSpeed < 1.5f) pin.angularVelocity += tipAxis * (1.5f - tippingSpeed);
        }
    }
    bool PinIsDown(Rigidbody pin) => (pin.rotation * Vector3.up).y < .65f || PinOutOfPlay(pin);
    bool PinOutOfPlay(Rigidbody pin)
    {
        Vector3 p = pin.position;
        Bounds bounds = Game.RunwayBounds;
        return !pin.gameObject.activeInHierarchy || p.y < bounds.max.y - .4f ||
            p.x < bounds.min.x - .6f || p.x > bounds.max.x + .6f || p.z < bounds.min.z - .6f || p.z > bounds.max.z + .6f;
    }
    internal override float FinishRound()
    {
        UpdateFallenPins();
        remainingRack = new Pose?[pins.Length];
        pinsDown = 0;
        for (int i = 0; i < pins.Length; i++)
        {
            Rigidbody pin = pins[i];
            if (!pinsInRound[i]) continue;
            if (knockedDown[i]) pinsDown++;
            else remainingRack[i] = new Pose(pin.position, pin.rotation);
            if (!pin.gameObject.activeInHierarchy || pin.isKinematic) continue;
            pin.linearVelocity = pin.angularVelocity = Vector3.zero;
            pin.collisionDetectionMode = CollisionDetectionMode.Discrete;
            pin.isKinematic = true;
        }
        return RoundPoints;
    }
    internal override void FillHud(ref StuntHudState state)
    {
        state.RoundHits = knockedDown == null ? 0 : knockedDown.Count(down => down);
        state.PinCount = state.Playing ? pinsAtRoundStart : pins.Length;
    }
    internal override StuntResultView BuildResult(float total, float best, bool lastRound) =>
        new("PINS KNOCKED DOWN", $"{pinsDown} / {pinsAtRoundStart}", $"{pinsDown} × {PointsPerPin} points  =  +{RoundPoints}",
            $"{(lastRound ? "Final score" : "Total score")}  {Mathf.RoundToInt(total):N0}", true);
}
