using System.Collections.Generic;
using UnityEngine;
using TMPro;

// The collision surface follows the resting curve of the visible straps.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class HighJumpCourse : MonoBehaviour
{
    [SerializeField] Transform rampLip, heightSign;
    TextMeshPro heightReading;
    int displayedMetres = -1;
    [SerializeField] Renderer[] heightBars;
    [SerializeField] GameObject[] heightOnlyScenery;
    [SerializeField] Transform[] runwaySides;
    [SerializeField] Transform endBarrier, paintedStripe, dockyardScenery;
    const float HalfWidth = 18f, Top = 136f;
    Mesh weave, catchSurface;
    Vector3[] restVertices, bentVertices;
    Vector3 impact;
    float impactTime = -1f;
    int highlighted = -1;
    MaterialPropertyBlock highlight;

    public float LipZ => rampLip.position.z;

    public void SetDistanceMode(BoxCollider floor)
    {
        GetComponent<MeshRenderer>().enabled = false;
        foreach (var prop in heightOnlyScenery) prop.SetActive(false);

        Bounds original = floor.bounds;
        float landingLength = original.max.z - LipZ;
        float extension = 3f * landingLength;
        ExtendForward(floor.transform, extension);
        foreach (var side in runwaySides) ExtendForward(side, extension);
        endBarrier.position += Vector3.forward * extension;
        // The warehouses and stacked cargo beyond the old backstop include colliders.
        foreach (Transform prop in dockyardScenery)
            if (prop.position.z >= original.max.z)
                prop.position += Vector3.forward * extension;
        Physics.SyncTransforms();

        for (int metres = 25; metres <= 4f * landingLength; metres += 25)
        {
            var stripe = Instantiate(paintedStripe, floor.transform.parent);
            stripe.name = $"{metres} m line";
            stripe.position = new Vector3(original.center.x, original.max.y + .025f, LipZ + metres);
            stripe.rotation = Quaternion.identity;
            stripe.localScale = new Vector3(original.size.x - 2.4f, .025f, .22f);

            var label = new GameObject($"{metres} m", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(stripe.parent, false);
            label.transform.SetPositionAndRotation(stripe.position + new Vector3(-7f, .04f, -2f),
                Quaternion.Euler(90f, -55f, 0f));
            label.rectTransform.sizeDelta = new Vector2(7f, 3f);
            label.text = $"{metres} m";
            label.fontSize = 15;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
        }
    }

    // The runway and its sides are unit cubes aligned with the world Z axis.
    static void ExtendForward(Transform slab, float metres)
    {
        slab.localScale += Vector3.forward * metres;
        slab.position += Vector3.forward * (.5f * metres);
    }

    public bool PastLip(Vector3 position) => position.z >= rampLip.position.z;
    static float Depth(float x, float y) =>
        7f * Mathf.Clamp01(1f - x * x / (HalfWidth * HalfWidth)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(y / Top));

    public void EnableCatchSurface()
    {
        if (heightSign)
        {
            heightReading = new GameObject("Measured height", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            heightReading.transform.SetParent(heightSign.parent, false);
            heightReading.transform.SetPositionAndRotation(heightSign.position - heightSign.forward * .17f, heightSign.rotation);
            heightReading.rectTransform.sizeDelta = new Vector2(6f, 3.1f);
            heightReading.fontSize = 10f;
            heightReading.fontStyle = FontStyles.Bold | FontStyles.Italic;
            heightReading.alignment = TextAlignmentOptions.Center;
            MarkHeight(0f);
        }
        const int columns = 12, rows = 32;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int row = 0; row <= rows; row++)
        for (int column = 0; column <= columns; column++)
        {
            float x = Mathf.Lerp(-HalfWidth, HalfWidth, column / (float)columns);
            float y = Top * row / rows;
            int corner = vertices.Count;
            vertices.Add(new Vector3(x, y, Depth(x, y)));
            if (row == 0 || column == 0) continue;
            int below = corner - columns - 1;
            // Face the approaching driver (-Z).
            triangles.Add(below - 1);
            triangles.Add(corner - 1);
            triangles.Add(corner);
            triangles.Add(below - 1);
            triangles.Add(corner);
            triangles.Add(below);
        }
        catchSurface = new Mesh { name = "Catch net collision surface" };
        catchSurface.SetVertices(vertices);
        catchSurface.SetTriangles(triangles, 0);
        gameObject.AddComponent<MeshCollider>().sharedMesh = catchSurface;
        restVertices = weave.vertices;
        bentVertices = new Vector3[restVertices.Length];
    }

    void OnCollisionEnter(Collision collision)
    {
        if (catchSurface == null || impactTime >= 0f || collision.contactCount == 0) return;
        impact = transform.InverseTransformPoint(collision.GetContact(0).point);
        impactTime = Time.time;
    }

    void Update()
    {
        if (impactTime < 0f) return;
        float t = Mathf.Clamp01((Time.time - impactTime) / .8f);
        float wave = Mathf.Sin(t * Mathf.PI) * (1f - t) * 3f;
        for (int i = 0; i < restVertices.Length; i++)
        {
            Vector3 p = restVertices[i];
            float influence = Mathf.Max(0f, 1f - (p - impact).sqrMagnitude / 64f);
            bentVertices[i] = p + Vector3.forward * (influence * influence * wave);
        }
        weave.vertices = bentVertices;
        if (t >= 1f) impactTime = -1f;
    }

    public void MarkHeight(float metres)
    {
        int wholeMetres = Mathf.FloorToInt(metres);
        if (heightReading && wholeMetres != displayedMetres)
        {
            displayedMetres = wholeMetres;
            heightReading.text = $"<size=58%>HEIGHT</size>\n{wholeMetres} m";
        }
        int index = Mathf.Min(Mathf.FloorToInt(metres / 5f), heightBars.Length) - 1;
        if (index <= highlighted) return;
        if (highlight == null)
        {
            highlight = new MaterialPropertyBlock();
            highlight.SetColor("_Color", new Color(1f, .7f, .13f));
        }
        if (highlighted >= 0) heightBars[highlighted].SetPropertyBlock(null);
        highlighted = index;
        heightBars[index].SetPropertyBlock(highlight);
    }

    void OnEnable()
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        // Two diagonal families of narrow, double-sided straps in a single draw.
        const float step = 1.8f;
        for (int direction = -1; direction <= 1; direction += 2)
        for (float intercept = -HalfWidth; intercept <= Top + HalfWidth; intercept += step)
        {
            int previous = -1;
            for (int i = 0; i <= 24; i++)
            {
                float x = Mathf.Lerp(-HalfWidth, HalfWidth, i / 24f);
                float y = intercept + direction * x;
                if (y < 0 || y > Top) continue;
                int start = vertices.Count;
                Vector3 point = new(x, y, Depth(x, y));
                Vector3 edge = new Vector3(-direction, 1f, 0f) * .046f;
                vertices.Add(point - edge);
                vertices.Add(point + edge);
                if (previous >= 0)
                {
                    triangles.Add(previous);
                    triangles.Add(start + 1);
                    triangles.Add(start);
                    triangles.Add(previous);
                    triangles.Add(previous + 1);
                    triangles.Add(start + 1);
                }
                previous = start;
            }
        }
        int frontCount = vertices.Count;
        vertices.AddRange(vertices.ToArray());
        for (int i = triangles.Count - 1; i >= 0; i--)
            triangles.Add(triangles[i] + frontCount);
        weave = new Mesh { name = "Dockyard catch net", hideFlags = HideFlags.DontSave };
        weave.SetVertices(vertices);
        weave.SetTriangles(triangles, 0);
        weave.RecalculateNormals();
        GetComponent<MeshFilter>().sharedMesh = weave;
    }

    void OnDestroy()
    {
        if (catchSurface != null) Destroy(catchSurface);
    }

    void OnDisable()
    {
        GetComponent<MeshFilter>().sharedMesh = null;
        if (Application.isPlaying) Destroy(weave);
        else DestroyImmediate(weave);
    }
}
