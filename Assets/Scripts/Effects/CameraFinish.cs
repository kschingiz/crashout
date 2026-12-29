using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class CameraFinish : MonoBehaviour
{
    Material material;
    bool previousHdr, previousMsaa;

    void OnEnable()
    {
        var camera = GetComponent<Camera>();
        previousHdr = camera.allowHDR;
        previousMsaa = camera.allowMSAA;
        var shader = Resources.Load<Shader>("StuntVfx/CameraFinish");
        if (!shader || !shader.isSupported) return;
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        camera.allowHDR = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
        camera.allowMSAA = false;
    }

    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (!material) { Graphics.Blit(source, destination); return; }
        var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.Default;
        var bright = RenderTexture.GetTemporary(Mathf.Max(1, source.width / 4), Mathf.Max(1, source.height / 4), 0, format);
        var glow = RenderTexture.GetTemporary(bright.width, bright.height, 0, format);
        bright.filterMode = glow.filterMode = FilterMode.Bilinear;
        bright.wrapMode = glow.wrapMode = TextureWrapMode.Clamp;
        try
        {
            Graphics.Blit(source, bright, material, 0);
            Graphics.Blit(bright, glow, material, 1);
            material.SetTexture("_GlowTex", glow);
            Graphics.Blit(source, destination, material, 2);
        }
        finally
        {
            RenderTexture.ReleaseTemporary(bright);
            RenderTexture.ReleaseTemporary(glow);
        }
    }

    void OnDisable()
    {
        GetComponent<Camera>().allowHDR = previousHdr;
        GetComponent<Camera>().allowMSAA = previousMsaa;
        if (material)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
        material = null;
    }
}
