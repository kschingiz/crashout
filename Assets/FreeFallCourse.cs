using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class FreeFallCourse : MonoBehaviour
{
    [SerializeField] GameObject ringPrefab, dartPrefab, cratePrefab;
    [SerializeField] Transform target;
    readonly List<FreeFallObstacle> obstacles = new();
    readonly HashSet<Rigidbody> player = new();
    Action<Collider> ignore;
    Action<string, int> awarded;
    public const float RoundSeconds = 60f, FallSpeed = 38f;
    public const float SpawnHeight = RoundSeconds * FallSpeed;
    public const float ObjectHalfSize = 8f, FlightHalfSize = 14f;
    public const int Layers = 12;
    Rigidbody torso;
    float totalMass;
    public Vector3 SpawnPoint => target.position + new Vector3(12f, SpawnHeight, -12f);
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

    internal void Prepare(StuntManager game, IReadOnlyList<Rigidbody> bodies, Rigidbody chest, Action<Collider> ignoreCollision, Action<string, int> onAward, Action<float> onLanding)
    {
        torso = chest;
        foreach (var body in bodies) { player.Add(body); totalMass += body.mass; }
        ignore = ignoreCollision; awarded = onAward;
        foreach (var shape in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (!shape.enabled || !shape.gameObject.activeInHierarchy || shape.attachedRigidbody) continue;
            var detector = shape.GetComponent<BowlingLandingDetector>() ?? shape.gameObject.AddComponent<BowlingLandingDetector>();
            detector.Bodies = bodies;
            detector.OnImpact = speed => { if (Landed) return; Land(detector.LandingPoint); onLanding(speed); };
        }
        // Build a bounded course once per round. Objects reveal ahead of the descent, with no spawn hitches on contact.
        var random = new System.Random(UnityEngine.Random.Range(1, int.MaxValue));
        bool[] rings = new bool[Layers];
        for (int i = 0; i < Layers / 2; i++) rings[i] = true;
        for (int i = rings.Length - 1; i > 0; i--) { int j = random.Next(i + 1); (rings[i], rings[j]) = (rings[j], rings[i]); }
        for (int layer = 0; layer < Layers; layer++)
        {
            float x = (float)random.NextDouble() * ObjectHalfSize * 2f - ObjectHalfSize;
            float z = (float)random.NextDouble() * ObjectHalfSize * 2f - ObjectHalfSize;
            float height = Mathf.Lerp(SpawnHeight - 90f, 140f, layer / (float)(Layers - 1));
            Add(rings[layer] ? ringPrefab : dartPrefab, new Vector3(x, height, z));
            Add(cratePrefab, new Vector3(Mathf.Clamp(x + (random.Next(2) == 0 ? -4f : 4f), -ObjectHalfSize, ObjectHalfSize), height - 45f,
                Mathf.Clamp(z + (float)random.NextDouble() * 8f - 4f, -ObjectHalfSize, ObjectHalfSize)));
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
    internal void Step(Vector3 from, Vector3 to, IReadOnlyList<Rigidbody> bodies, Vector2 input, bool airborne)
    {
        foreach (var obstacle in obstacles)
        {
            float below = to.y - obstacle.transform.position.y;
            bool visible = below < 220f && below > -28f;
            if (obstacle.gameObject.activeSelf != visible) obstacle.gameObject.SetActive(visible);
            if (visible && airborne) obstacle.CheckPassage(from, to);
        }
        if (!airborne) return;
        ConstrainFlight(to, bodies);
        Vector2 wish = Vector2.ClampMagnitude(input, 1f);
        float drag = wish.sqrMagnitude > .01f ? 3.5f : 8f;
        float vertical = 0f;
        foreach (var body in bodies) vertical += body.linearVelocity.y * body.mass;
        vertical /= totalMass;
        float minimumY = -FallSpeed - Physics.gravity.y * Time.fixedDeltaTime;
        float lift = Mathf.Max(0f, (minimumY - vertical) / Time.fixedDeltaTime);
        foreach (var body in bodies)
        {
            if (body.isKinematic) continue;
            Vector3 velocity = body.linearVelocity;
            // Shared vertical air resistance caps the mass-center speed without flattening the tumble.
            body.AddForce(Physics.gravity + Vector3.up * lift - new Vector3(velocity.x, 0f, velocity.z) * drag, ForceMode.Acceleration);
        }
        // Like the other stunts, steer the torso with force; joints carry the limbs along.
        if (!torso.isKinematic) torso.AddForce(new Vector3(wish.x, 0f, wish.y) * (70f * totalMass), ForceMode.Force);
    }
    void ConstrainFlight(Vector3 position, IReadOnlyList<Rigidbody> bodies)
    {
        Vector3 relative = position - target.position;
        Vector3 shift = new Vector3(Mathf.Clamp(relative.x, -FlightHalfSize, FlightHalfSize) - relative.x, 0f,
            Mathf.Clamp(relative.z, -FlightHalfSize, FlightHalfSize) - relative.z);
        if (shift.sqrMagnitude == 0f) return;
        foreach (var body in bodies)
        {
            if (body.isKinematic) continue;
            // Move the ragdoll as one group only at the boundary, preserving joint spacing.
            body.position += shift;
            Vector3 velocity = body.linearVelocity;
            if (shift.x * velocity.x < 0f) velocity.x = 0f;
            if (shift.z * velocity.z < 0f) velocity.z = 0f;
            body.linearVelocity = velocity;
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
