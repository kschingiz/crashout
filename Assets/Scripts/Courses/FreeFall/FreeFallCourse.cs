using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class FreeFallCourse : MonoBehaviour
{
    [SerializeField] GameObject ringPrefab, dartPrefab, cratePrefab;
    [SerializeField] Transform target, landingPlatform;
    [SerializeField] Collider[] launchSurfaces;
    [SerializeField] BoxCollider landingDeck;
    [SerializeField] FreeFallObstacle[] launchRings;
    readonly List<FreeFallObstacle> obstacles = new();
    readonly HashSet<Rigidbody> player = new();
    Action<Collider> ignore;
    Action<string, int> awarded;
    public const float RoundSeconds = 60f, FallSpeed = 38f;
    public const float SpawnHeight = RoundSeconds * FallSpeed;
    public const float ObjectHalfSize = 12f;
    public const int Layers = 18;
    float totalMass;
    bool landingRecovered, courseAligned;
    float recoveryUntil = -1f;
    Vector3 platformStartPosition;
    Quaternion platformStartRotation;
    public float GroundLevel { get; private set; }
    public bool LandingRecovered => landingRecovered;
    public Vector3 SpawnPoint => new Vector3(0f, SpawnHeight + .8f, -132f);
    public BoxCollider LandingDeck => landingDeck;
    public bool Descending { get; private set; }
    public float DescentTime { get; private set; }
    public IReadOnlyList<FreeFallObstacle> LaunchRings => launchRings;
    public int BonusScore { get; private set; }
    public int LandingScore { get; private set; }
    public int Score => BonusScore + LandingScore;
    public bool Landed { get; private set; }
    public float LandedAt { get; private set; }
    public Vector3 TargetPoint => target.position;
    public float LandingDistance { get; private set; }
    public string Notice { get; private set; }
    public float NoticeUntil { get; private set; }
    public IReadOnlyList<FreeFallObstacle> Obstacles => obstacles;

    void Awake()
    {
        platformStartPosition = landingPlatform.position;
        platformStartRotation = landingPlatform.rotation;
        GroundLevel = landingDeck.bounds.max.y;
    }

    internal void ResetRound()
    {
        landingPlatform.SetPositionAndRotation(platformStartPosition, platformStartRotation);
        foreach (var obstacle in obstacles)
        {
            obstacle.gameObject.SetActive(false);
            Destroy(obstacle.gameObject);
        }
        obstacles.Clear(); player.Clear(); totalMass = 0f;
        Descending = Landed = landingRecovered = courseAligned = false;
        recoveryUntil = -1f;
        DescentTime = LandedAt = LandingDistance = NoticeUntil = 0f;
        BonusScore = LandingScore = 0;
        Notice = null; ignore = null; awarded = null;
        foreach (var ring in launchRings) ring.ResetRound();
        Physics.SyncTransforms();
    }

    internal void ObstacleImpact() => recoveryUntil = DescentTime + 2f;

    internal void Prepare(StuntManager game, IReadOnlyList<Rigidbody> bodies, Action<Collider> ignoreCollision, Action<string, int> onAward)
    {
        foreach (var body in bodies) { player.Add(body); totalMass += body.mass; }
        ignore = ignoreCollision; awarded = onAward;
        foreach (var shape in launchSurfaces) ignore(shape);
        Bounds landingArea = landingDeck.bounds;
        landingArea.Expand(new Vector3(4f, 12f, 4f));
        foreach (var shape in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (shape.attachedRigidbody || !shape.enabled || shape.bounds.max.y > landingDeck.bounds.max.y + 5f || !shape.bounds.Intersects(landingArea)) continue;
            var detector = shape.GetComponent<LandingDetector>() ?? shape.gameObject.AddComponent<LandingDetector>();
            detector.Bodies = bodies;
            detector.OnLanded = () => Land(detector.LandingPoint);
        }
        foreach (var ring in launchRings)
        {
            ring.Course = this;
            _ = new FireRingCourse(new[] { ring.GetComponent<LineRenderer>() });
        }
        Notice = "CLEAR THE LAUNCH RINGS"; NoticeUntil = Time.time + 3f;
        // Build a bounded course once per round. Objects reveal ahead of the descent, with no spawn hitches on contact.
        var random = new System.Random(UnityEngine.Random.Range(1, int.MaxValue));
        bool[] rings = new bool[Layers];
        for (int i = 0; i < Layers / 2; i++) rings[i] = true;
        for (int i = rings.Length - 1; i > 0; i--) { int j = random.Next(i + 1); (rings[i], rings[j]) = (rings[j], rings[i]); }
        Vector2 offset = Vector2.zero;
        for (int layer = 0; layer < Layers; layer++)
        {
            offset += new Vector2((float)random.NextDouble() * 20f - 10f, (float)random.NextDouble() * 20f - 10f);
            offset = new Vector2(Mathf.Clamp(offset.x, -ObjectHalfSize, ObjectHalfSize), Mathf.Clamp(offset.y, -ObjectHalfSize, ObjectHalfSize));
            float height = Mathf.Lerp(SpawnHeight - 150f, 240f, layer / (float)(Layers - 1));
            Vector2 alignedOffset = offset * Mathf.InverseLerp(240f, 700f, height);
            Add(rings[layer] ? ringPrefab : dartPrefab, new Vector3(alignedOffset.x, height, alignedOffset.y));
            if (layer % 2 == 0 && layer < Layers - 1)
            {
                float nextHeight = Mathf.Lerp(SpawnHeight - 150f, 240f, (layer + 1) / (float)(Layers - 1));
                Add(cratePrefab, new Vector3(alignedOffset.x, (height + nextHeight) * .5f, alignedOffset.y));
            }
        }
        void Add(GameObject prefab, Vector3 offset)
        {
            var instance = Instantiate(prefab, target.position + offset, prefab.transform.rotation, transform);
            var obstacle = instance.GetComponent<FreeFallObstacle>();
            obstacle.Course = this;
            obstacle.CourseOffset = new Vector2(offset.x, offset.z);
            foreach (var tile in instance.GetComponentsInChildren<DartTile>()) tile.Bind(game);
            if (obstacle.Kind == FreeFallObstacle.Type.Ring)
                _ = new FireRingCourse(new[] { instance.GetComponent<LineRenderer>() });
            obstacles.Add(obstacle);
            instance.SetActive(false);
        }
    }

    internal bool IsPlayer(Rigidbody body) => body && player.Contains(body);
    internal void StabilizeImpact()
    {
        if (Landed || totalMass <= 0f) return;
        Vector3 velocity = Vector3.zero;
        foreach (var body in player) velocity += body.linearVelocity * (body.mass / totalMass);
        Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
        Vector3 excess = horizontal - Vector3.ClampMagnitude(horizontal, 18f);
        if (Descending) excess.y = Mathf.Max(0f, velocity.y - 6f);
        foreach (var body in player) body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity - excess, 75f);
    }
    internal void Release(FreeFallObstacle obstacle)
    {
        foreach (var shape in obstacle.GetComponentsInChildren<Collider>(true)) ignore(shape);
    }
    internal void Award(FreeFallObstacle obstacle, string label, int points)
    {
        if (!obstacle.TryScore()) return;
        BonusScore += points;
        Notice = $"{label} +{points}"; NoticeUntil = Time.time + 1.3f;
        awarded?.Invoke(label, points);
    }
    internal bool DartHit(DartTile tile, int points)
    {
        var obstacle = tile.GetComponentInParent<FreeFallObstacle>();
        if (!obstacle || obstacle.Scored) return false;
        ObstacleImpact();
        Award(obstacle, points >= 500 ? "BULLSEYE" : "DART HIT", points);
        obstacle.BreakApart();
        return true;
    }
    internal void Step(StuntManager game, Vector3 from, Vector3 to, IReadOnlyList<Rigidbody> bodies, bool airborne)
    {
        foreach (var ring in launchRings) if (airborne) ring.CheckPassage(from, to);
        float vertical = 0f;
        foreach (var body in bodies) vertical += body.linearVelocity.y * body.mass / totalMass;
        if (!Descending && vertical <= 0f)
        {
            Descending = true;
            game.SetAirSteeringReference(Vector3.forward, 0f);
            Notice = "STEER FOR RINGS & DARTBOARDS"; NoticeUntil = Time.time + 3f;
        }
        if (Descending && !courseAligned)
        {
            Vector3 drift = Vector3.zero;
            foreach (var body in bodies) drift += Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up) * (body.mass / totalMass);
            // Center the whole descent on the ejection, allowing for momentum as air steering slows it.
            AlignCourse(to + drift);
            courseAligned = true;
        }
        if (Descending && !Landed) DescentTime += Time.fixedDeltaTime;
        if (Descending && airborne) RecoverCourse(to);
        foreach (var obstacle in obstacles)
        {
            float below = to.y - obstacle.transform.position.y;
            bool visible = Descending && below < 220f && below > -28f && obstacle.transform.position.y > target.position.y + 60f;
            if (visible) obstacle.Revealed = true;
            if (obstacle.gameObject.activeSelf != visible) obstacle.gameObject.SetActive(visible);
            if (visible && airborne) obstacle.CheckPassage(from, to);
        }
        if (!airborne)
        {
            foreach (var body in bodies) if (!body.IsSleeping()) body.AddForce(Physics.gravity, ForceMode.Acceleration);
            return;
        }
        float minimumY = -FallSpeed - Physics.gravity.y * Time.fixedDeltaTime;
        float lift = Descending ? Mathf.Max(0f, (minimumY - vertical) / Time.fixedDeltaTime) : 0f;
        foreach (var body in bodies)
        {
            if (body.isKinematic) continue;
            // Shared vertical air resistance caps the mass-center speed without flattening the tumble.
            body.AddForce(Physics.gravity + Vector3.up * lift, ForceMode.Acceleration);
        }
        if (Descending && to.y < target.position.y + 200f && Time.time > NoticeUntil)
        {
            Notice = "LINE UP WITH THE BULLSEYE"; NoticeUntil = Time.time + .5f;
        }
    }

    void RecoverCourse(Vector3 position)
    {
        if (DescentTime > recoveryUntil) return;
        if (position.y - GroundLevel < 450f) return;
        FreeFallObstacle next = null;
        foreach (var obstacle in obstacles)
            if (!obstacle.Scored && obstacle.transform.position.y < position.y &&
                (!next || obstacle.transform.position.y > next.transform.position.y)) next = obstacle;
        if (!next || Vector3.ProjectOnPlane(next.transform.position - position, Vector3.up).magnitude < 55f) return;
        // Recenter the route horizontally; ground and every encounter keep their altitude.
        landingRecovered = true;
        recoveryUntil = -1f;
        AlignCourse(position);
        Notice = "COURSE REALIGNED"; NoticeUntil = Time.time + 3f;
    }

    void AlignCourse(Vector3 position)
    {
        landingPlatform.position = new Vector3(landingPlatform.position.x + position.x - target.position.x,
            platformStartPosition.y, landingPlatform.position.z + position.z - target.position.z);
        foreach (var obstacle in obstacles)
        {
            if (obstacle.Scored || position.y - obstacle.transform.position.y < 70f) continue;
            obstacle.transform.position = new Vector3(target.position.x + obstacle.CourseOffset.x,
                obstacle.transform.position.y, target.position.z + obstacle.CourseOffset.y);
        }
        Physics.SyncTransforms();
    }

    internal void Land(Vector3 point)
    {
        if (Landed) return;
        Landed = true; LandedAt = Time.fixedTime;
        LandingDistance = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(target.position.x, target.position.z));
        LandingScore = PointsForLanding(LandingDistance);
        Notice = LandingScore > 0 ? $"LANDING +{LandingScore}" : "OFF-CENTRE LANDING";
        NoticeUntil = Time.time + 3f;
        if (LandingScore > 0) awarded?.Invoke("LANDING", LandingScore);
    }
    internal static int PointsForLanding(float distance) => distance <= 3f ? 500 : distance <= 6f ? 300 : distance <= 10f ? 150 : distance <= 15f ? 50 : 0;
}
