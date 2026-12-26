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
    public const float SpawnHeight = 420f;
    public Vector3 SpawnPoint => target.position + new Vector3(18f, SpawnHeight, -12f);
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

    internal void Prepare(StuntBowling game, IReadOnlyList<Rigidbody> bodies, Action<Collider> ignoreCollision, Action<string, int> onAward, Action<float> onLanding)
    {
        foreach (var body in bodies) player.Add(body);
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
        bool[] rings = { true, true, true, false, false, false };
        for (int i = rings.Length - 1; i > 0; i--) { int j = random.Next(i + 1); (rings[i], rings[j]) = (rings[j], rings[i]); }
        for (int layer = 0; layer < 6; layer++)
        {
            float x = (random.Next(2) == 0 ? -1f : 1f) * (12f + (float)random.NextDouble() * 10f);
            float z = (float)random.NextDouble() * 24f - 12f;
            float height = 360f - layer * 55f;
            Add(rings[layer] ? ringPrefab : dartPrefab, new Vector3(x, height, z));
            Add(cratePrefab, new Vector3(Mathf.Clamp(x + (random.Next(2) == 0 ? -8f : 8f), -22f, 22f), height - 17f,
                Mathf.Clamp(z + (float)random.NextDouble() * 12f - 6f, -22f, 22f)));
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
            bool visible = below < 145f && below > -28f;
            if (obstacle.gameObject.activeSelf != visible) obstacle.gameObject.SetActive(visible);
            if (visible && airborne) obstacle.CheckPassage(from, to);
        }
        if (!airborne) return;
        Vector2 wish = Vector2.ClampMagnitude(input, 1f);
        Vector3 relative = to - target.position;
        if (Mathf.Abs(relative.x) > 55f) wish.x = -Mathf.Sign(relative.x);
        if (Mathf.Abs(relative.z) > 55f) wish.y = -Mathf.Sign(relative.z);
        foreach (var body in bodies)
        {
            if (body.isKinematic) continue;
            Vector3 velocity = body.linearVelocity;
            Vector3 steering = new Vector3(wish.x * 16f - velocity.x, 0f, wish.y * 16f - velocity.z) * 3f;
            body.AddForce(Physics.gravity + Vector3.ClampMagnitude(steering, 28f), ForceMode.Acceleration);
            if (velocity.y < -38f) body.linearVelocity = new Vector3(velocity.x, -38f, velocity.z);
        }
    }
    internal void Land(Vector3 point)
    {
        if (Landed) return;
        Landed = true; LandedAt = Time.fixedTime;
        LandingDistance = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(target.position.x, target.position.z));
        LandingScore = PointsForLanding(LandingDistance);
        Notice = LandingScore > 0 ? $"LANDING +{LandingScore}" : "LANDED OFF TARGET";
        NoticeUntil = Time.time + 3f;
        if (LandingScore > 0) awarded?.Invoke("LANDING", LandingScore);
    }
    internal static int PointsForLanding(float distance) => distance <= 3f ? 500 : distance <= 6f ? 300 : distance <= 10f ? 150 : distance <= 15f ? 50 : 0;
    public float DistanceToTarget(Vector3 point) => Vector2.Distance(new Vector2(point.x, point.z), new Vector2(target.position.x, target.position.z));
}
