using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckOceanHorizon
{
    public static async Task<string> Main()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        float worst = 0f;
        int samples = 0;
        foreach (string scene in new[] { "Bowling", "HighJump", "LongJump", "RingOfFire", "Darts", "Football" })
        {
            var load = SceneManager.LoadSceneAsync(scene);
            while (!load.isDone) await Task.Delay(20);
            await Task.Delay(120);
            var game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
            var camera = (Camera)typeof(StuntBowling).GetField("cam", flags).GetValue(game);
            var water = GameObject.Find("Harbor basin").GetComponent<Renderer>();
            var properties = new MaterialPropertyBlock();
            water.GetPropertyBlock(properties);
            var skybox = RenderSettings.skybox;
            if (properties.GetTexture("_Tex") != skybox.GetTexture("_Tex") ||
                properties.GetFloat("_Rotation") != skybox.GetFloat("_Rotation") ||
                properties.GetFloat("_Exposure") != skybox.GetFloat("_Exposure") ||
                properties.GetColor("_Tint") != skybox.GetColor("_Tint"))
                throw new Exception("Water does not use its scene panorama: " + scene);
            game.enabled = false;
            if (scene != "LongJump" && scene != "HighJump") continue;
            float level = (float)typeof(StuntBowling).GetProperty("WaterLevel", flags).GetValue(game);
            var target = new RenderTexture(512, 256, 24);
            var texture = new Texture2D(512, 256, TextureFormat.RGB24, false);
            var previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;
            camera.targetTexture = target;
            camera.aspect = 2f;
            Color[] Capture()
            {
                camera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 512, 256), 0, 0);
                texture.Apply();
                RenderTexture.active = previous;
                return texture.GetPixels();
            }
            try
            {
                foreach (float yaw in new[] { 0f, 90f, 225f })
                {
                    float height = scene == "HighJump" ? 140f : 70f;
                    camera.transform.SetPositionAndRotation(new Vector3(200f, level + height, 110f), Quaternion.Euler(12f, yaw, 0f));
                    water.enabled = true;
                    var actual = Capture();
                    water.enabled = false;
                    var background = Capture();
                    water.enabled = true;
                    var plane = new Plane(Vector3.up, new Vector3(0f, level, 0f));
                    int count = 0;
                    float difference = 0f;
                    for (int y = 0; y < 256; y++)
                    for (int x = 0; x < 512; x++)
                    {
                        if (x >= 128 && x < 384) continue;
                        var ray = camera.ViewportPointToRay(new Vector3((x + .5f) / 512f, (y + .5f) / 256f));
                        if (!plane.Raycast(ray, out float distance)) continue;
                        float depth = -camera.worldToCameraMatrix.MultiplyPoint(ray.GetPoint(distance)).z;
                        if (depth < camera.farClipPlane * .93f || depth > camera.farClipPlane * .98f) continue;
                        int index = y * 512 + x;
                        Color delta = actual[index] - background[index];
                        difference += (Mathf.Abs(delta.r) + Mathf.Abs(delta.g) + Mathf.Abs(delta.b)) / 3f;
                        count++;
                    }
                    if (count == 0) throw new Exception("No water edge samples: " + scene);
                    difference /= count;
                    worst = Mathf.Max(worst, difference);
                    samples += count;
                    if (difference > .015f) throw new Exception($"Visible water/sky seam: {scene}, yaw {yaw}, difference {difference:0.0000}");
                }
            }
            finally
            {
                water.enabled = true;
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                target.Release();
                UnityEngine.Object.Destroy(target);
                UnityEngine.Object.Destroy(texture);
            }
            if (ShaderUtil.GetShaderMessages(water.sharedMaterial.shader).Any(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error))
                throw new Exception("Water shader compilation failed");
        }
        string result = $"PASS: panorama bindings in all six stunts; {samples} edge pixels across low/high cameras and three directions, worst color difference {worst:0.0000}; shader compiled";
        Debug.Log(result);
        return result;
    }
}
