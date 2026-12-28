using UnityEngine;

public sealed class FootballCourse : MonoBehaviour
{
    public const float HalfWidth = 15f, Height = 16f;
    [SerializeField] Renderer[] targets;
    public int Points { get; private set; }
    public bool Judged { get; private set; }
    public string Result { get; private set; } = "MISS";

    public static int PointsAt(Vector3 point)
    {
        if (Mathf.Abs(point.x) >= HalfWidth || point.y <= 0f || point.y >= Height) return 0;
        bool corner = Mathf.Abs(point.x) >= 9f;
        return corner && point.y >= 11f ? 300 : corner && point.y <= 5f ? 200 : 100;
    }

    public bool CheckPassage(Vector3 from, Vector3 to)
    {
        if (Judged) return false;
        Vector3 a = transform.InverseTransformPoint(from), b = transform.InverseTransformPoint(to);
        if (a.z >= 0f || b.z < 0f) return false;
        Judged = true;
        Vector3 crossing = Vector3.Lerp(a, b, -a.z / (b.z - a.z));
        Points = PointsAt(crossing);
        if (Points == 0) return false;
        Result = Points == 300 ? "TOP CORNER!" : Points == 200 ? "BOTTOM CORNER!" : "GOAL!";
        int index = (crossing.x > 0 ? 1 : 0) + (crossing.y >= 11f ? 2 : 0);
        if (Points > 100 && targets != null && index < targets.Length)
        {
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Color", new Color(.3f, 1f, .45f));
            targets[index].SetPropertyBlock(tint);
        }
        return true;
    }
}
