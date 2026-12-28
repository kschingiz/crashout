using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class FreeFallCourse : MonoBehaviour
{
    [SerializeField] GameObject ringPrefab, dartPrefab, cratePrefab;
    [SerializeField] Transform target;
    [SerializeField] Collider[] launchSurfaces;
    [SerializeField] BoxCollider landingDeck;
    [SerializeField] FreeFallObstacle[] launchRings;
    readonly List<FreeFallObstacle> obstacles = new();
    readonly HashSet<Rigidbody> player = new();
    Action<Collider> ignore;
    Action<string, int> awarded;
    public const float RoundSeconds = 60f, FallSpeed = 38f;
    public const float SpawnHeight = RoundSeconds * FallSpeed;
    public const float ObjectHalfSize = 20f, FlightHalfSize = 80f;
    public const int Layers = 18;
    float totalMass;
    public Vector3 SpawnPoint => new Vector3(0f, SpawnHeight + .8f, -32f);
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
            Add(rings[layer] ? ringPrefab : dartPrefab, new Vector3(offset.x, height, offset.y));
        }
        void Add(GameObject prefab, Vector3 offset)
        {
            var instance = Instantiate(prefab, target.position + offset, prefab.transform.rotation, transform);
            var obstacle = instance.GetComponent<FreeFallObstacle>();
            obstacle.Course = this;
            foreach (var tile in instance.GetComponentsInChildren<DartTile>()) tile.Bind(game);
            if (obstacle.Kind == FreeFallObstacle.Type.Ring)
                _ = new FireRingCourse(new[] { instance.GetComponent<LineRenderer>() });
            obstacles.Add(obstacle);
            instance.SetActive(false);
        }
    }

    internal bool IsPlayer(Rigidbody body) => body && player.Contains(body);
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
        if (Descending && !Landed) DescentTime += Time.fixedDeltaTime;
        foreach (var obstacle in obstacles)
        {
            float below = to.y - obstacle.transform.position.y;
            bool visible = below < 220f && below > -28f;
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
