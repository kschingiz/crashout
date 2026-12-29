using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

public static class CheckAndroidVisuals
{
    [Serializable] public class Measurement { public float mean, variation, minimum, maximum; }
    public static Task<string> Before() => Net("before", false);
    public static Task<string> After() => Net("after", true);
    public static string Highlights()
    {
        var material = new Material(Resources.Load<Shader>("StuntVfx/CameraFinish"));
        material.SetTexture("_GlowTex", Texture2D.blackTexture);
        var source = new Texture2D(4,4,TextureFormat.RGBAFloat,false,true);
        var target = RenderTexture.GetTemporary(4,4,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
        var pixels = new Texture2D(4,4,TextureFormat.RGBAFloat,false,true);
        var active = RenderTexture.active;
        try
        {
            foreach (var color in new[] { new Color(4f,1.2f,.05f,1f), new Color(2f,2f,2f,1f) })
            {
                source.SetPixels(Enumerable.Repeat(color,16).ToArray()); source.Apply();
                Graphics.Blit(source,target,material,2); RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,4,4),0,0); pixels.Apply();
                var output=pixels.GetPixel(1,1);
                if (color.r > color.g * 2f)
                {
                    if (output.r < output.g * 2.5f || output.r < .75f) throw new Exception("HDR fire washed toward yellow/white: " + output);
                }
                else if (Mathf.Max(output.r,Mathf.Max(output.g,output.b))-Mathf.Min(output.r,Mathf.Min(output.g,output.b)) > .05f || output.r < .8f)
                    throw new Exception("Neutral scene highlight changed color: " + output);
            }
            return "PASS: saturated HDR highlights retain orange while neutral highlights keep the existing tone treatment";
        }
        finally
        {
            RenderTexture.active=active; RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(material); UnityEngine.Object.Destroy(source); UnityEngine.Object.Destroy(pixels);
        }
    }
    static async Task<string> Net(string prefix, bool verify)
    {
        var load = SceneManager.LoadSceneAsync("Football"); while (!load.isDone) await Task.Delay(20); await Task.Delay(100);
        var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>(); game.enabled = false;
        var source = GameObject.Find("Goal net weave");
        var preview = new GameObject("Net sampling test", typeof(MeshFilter), typeof(MeshRenderer)); preview.layer = 31;
        preview.transform.localScale = source.transform.lossyScale;
        preview.GetComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        var material = new Material(source.GetComponent<Renderer>().sharedMaterial); preview.GetComponent<Renderer>().sharedMaterial = material;
        preview.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; preview.GetComponent<Renderer>().receiveShadows = false;
        var camera = new GameObject("Net sampling camera", typeof(Camera)).GetComponent<Camera>();
        camera.enabled = false; camera.orthographic = true; camera.orthographicSize = 24f; camera.aspect = 2f;
        camera.allowMSAA = false; camera.allowHDR = false; camera.cullingMask = 1 << 31;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
        var target = RenderTexture.GetTemporary(256, 128, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var pixels = new Texture2D(256, 128, TextureFormat.RGB24, false, true);
        var active = RenderTexture.active;
        try
        {
            var center = preview.GetComponent<Renderer>().bounds.center;
            var values = new float[16]; camera.targetTexture = target;
            for (int frame = 0; frame < values.Length; frame++)
            {
                float phase = frame / (float)values.Length;
                camera.transform.SetPositionAndRotation(center + new Vector3(.375f * phase, .375f * phase * .61f, -60f), Quaternion.identity);
                camera.Render(); camera.Render(); RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 256, 128), 0, 0); pixels.Apply();
                float sum = 0f; int count = 0;
                for (int y = 40; y < 88; y++) for (int x = 80; x < 176; x++) { sum += pixels.GetPixel(x, y).grayscale; count++; }
                values[frame] = sum / count;
            }
            float mean = values.Average();
            var result = new Measurement { mean = mean, variation = Mathf.Sqrt(values.Average(v => (v - mean) * (v - mean))) / Mathf.Max(.00001f, mean), minimum = values.Min(), maximum = values.Max() };
            string folder = Path.GetFullPath("output/android-visuals"); Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "net-" + prefix + ".json"), JsonUtility.ToJson(result));
            File.WriteAllBytes(Path.Combine(folder, "net-" + prefix + ".png"), pixels.EncodeToPNG());
            if (verify)
            {
                var baseline = JsonUtility.FromJson<Measurement>(File.ReadAllText(Path.Combine(folder, "net-before.json")));
                if (mean < .001f || result.variation > .05f || result.variation > baseline.variation * .5f)
                    throw new Exception("Net shimmer did not improve: " + JsonUtility.ToJson(result) + ", baseline=" + JsonUtility.ToJson(baseline));
                if (!material.shader.isSupported || UnityEditor.ShaderUtil.GetShaderMessages(material.shader).Any(e => e.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error))
                    throw new Exception("Filtered net shader did not compile");
                if (source.GetComponent<MeshFilter>().sharedMesh.vertexCount != 16) throw new Exception("Net is not four filtered visual faces");
                if (source.GetComponent<Collider>()) throw new Exception("Visual net unexpectedly changed collision geometry");
            }
            return $"{prefix}: sixteen subpixel camera positions, net mean={mean:F4}, relative variation={result.variation:P2}, MSAA deliberately off to isolate net filtering";
        }
        finally
        {
            RenderTexture.active = active; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(pixels); UnityEngine.Object.Destroy(material); UnityEngine.Object.Destroy(preview); UnityEngine.Object.Destroy(camera.gameObject);
            SceneManager.LoadScene("MainMenu");
        }
    }
}
