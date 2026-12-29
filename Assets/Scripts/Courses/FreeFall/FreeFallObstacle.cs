using System.Collections;
using UnityEngine;

public sealed class FreeFallObstacle : MonoBehaviour
{
    public enum Type { Ring, Dartboard, Crate }
    [SerializeField] Type kind;
    [SerializeField] Rigidbody[] pieces;
    public Type Kind => kind;
    public FreeFallCourse Course { get; set; }
    public bool Scored { get; private set; }
    internal Vector2 CourseOffset { get; set; }
    internal bool Revealed { get; set; }
    bool releasing;
    void Awake()
    {
        if (kind == Type.Crate)
            foreach (var piece in pieces) piece.GetComponent<Renderer>().enabled = false;
    }
    internal void ResetRound()
    {
        StopAllCoroutines();
        Scored = Revealed = releasing = false;
        Course = null;
    }
    internal bool TryScore()
    {
        if (Scored) return false;
        Scored = true;
        return true;
    }
    internal void CheckPassage(Vector3 from, Vector3 to)
    {
        if (kind != Type.Ring || Scored) return;
        Vector3 a = transform.InverseTransformPoint(from), b = transform.InverseTransformPoint(to);
        if (a.z >= 0 || b.z < 0) return;
        Vector3 crossing = Vector3.Lerp(a, b, -a.z / (b.z - a.z));
        float radius = GetComponent<LineRenderer>().GetPosition(0).magnitude - .6f;
        if (new Vector2(crossing.x, crossing.y).magnitude < radius)
            Course.Award(this, "RING PASS", 250);
    }
    void OnCollisionEnter(Collision collision)
    {
        if (!Course || !Course.IsPlayer(collision.rigidbody)) return;
        Course.ObstacleImpact();
        if (kind == Type.Crate && !Scored)
        {
            Course.Award(this, "CRATE", 100);
            GetComponent<Collider>().enabled = false;
            GetComponent<Renderer>().enabled = false;
            CrateEffects.Scatter(pieces, transform.position, collision.relativeVelocity);
            Course.Release(this);
        }
        else if (kind == Type.Ring && !releasing)
        {
            releasing = true;
            StartCoroutine(ReleaseAfterImpact());
        }
    }
    IEnumerator ReleaseAfterImpact()
    {
        yield return new WaitForSeconds(.08f);
        // Preserve the impact and fracture feedback, then let the fall continue instead of hanging on a rim.
        Course.Release(this);
    }
    internal void BreakApart()
    {
        Course.Release(this);
        if (kind == Type.Crate) GetComponent<Renderer>().enabled = false;
        foreach (var piece in pieces)
        {
            piece.gameObject.SetActive(true);
            piece.GetComponent<Renderer>().enabled = true;
            piece.detectCollisions = false;
            piece.isKinematic = false;
            piece.linearVelocity = Vector3.down * 4f + Random.insideUnitSphere * 3f;
            piece.angularVelocity = Random.insideUnitSphere * 4f;
        }
    }
}
