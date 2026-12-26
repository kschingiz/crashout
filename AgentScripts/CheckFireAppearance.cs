using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

// Run after staging a RingOfFire flight in Play mode. Measures visible fire and motion, not only asset settings.
public static class CheckFireAppearance
{
    public static async Task<string> Main()
    {
        var camera=Camera.main;
        UnityEngine.Object.FindAnyObjectByType<StuntBowling>().enabled=false;
        foreach(var body in UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))body.isKinematic=true;
        var particles=UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
        var rings=particles.Where(p=>p.name=="Flames").ToArray();
        if(rings.Length!=11)throw new Exception("Expected 11 fire emitters");
        bool paused=EditorApplication.isPaused;EditorApplication.isPaused=false;
        var target=new RenderTexture(512,288,24);
        var image=new Texture2D(512,288,TextureFormat.RGBA32,false);
        var originalTarget=camera.targetTexture;var originalActive=RenderTexture.active;
        Color32[] Read()
        {
            camera.targetTexture=target;camera.Render();RenderTexture.active=target;
            image.ReadPixels(new Rect(0,0,512,288),0,0);image.Apply();
            camera.targetTexture=originalTarget;RenderTexture.active=originalActive;
            return image.GetPixels32();
        }
        bool Fire(Color32 p)=>p.r>170&&p.g>65&&p.r>p.g*1.05f&&p.r>p.b*1.7f;
        try
        {
            for(int i=0;i<10;i++)foreach(var p in rings){p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);p.Play();}
            await Task.Delay(300);var before=Read();await Task.Delay(400);var after=Read();
            int orange=after.Count(Fire),changed=0;
            for(int i=0;i<before.Length;i++)if((Fire(before[i])||Fire(after[i]))&&
                Math.Abs(before[i].r-after[i].r)+Math.Abs(before[i].g-after[i].g)+Math.Abs(before[i].b-after[i].b)>40)changed++;
            if(orange<2500||changed<500)throw new Exception($"Fire is too faint or static: {orange} orange pixels, {changed} animated pixels");
            if(UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length!=particles.Length)throw new Exception("Emitter count grew after restarts");
            string result=$"PASS: {orange} visible fire pixels, {changed} changing fire pixels at 512x288; emitter count stable after ten restarts";
            Debug.Log(result);return result;
        }
        finally
        {
            camera.targetTexture=originalTarget;RenderTexture.active=originalActive;EditorApplication.isPaused=paused;
            target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(image);
        }
    }
}
