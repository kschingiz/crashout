using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckGraphicsPolish
{
    public static async Task<string> Main()
    {
        const BindingFlags f=BindingFlags.Instance|BindingFlags.NonPublic;
        var type=typeof(StuntBowling);
        int checks=0;
        foreach(string scene in new[]{"Darts","Football"})
        {
            var load=SceneManager.LoadSceneAsync(scene);while(!load.isDone)await Task.Delay(20);await Task.Delay(100);
            var game=UnityEngine.Object.FindAnyObjectByType<StuntBowling>(); game.enabled=false;
            var camera=(Camera)type.GetField("cam",f).GetValue(game);
            var corners=(Vector3[])type.GetField("airTargetCorners",f).GetValue(game);
            var center=(corners[0]+corners[7])*.5f;
            foreach(float aspect in new[]{16f/9f,20f/9f,4f/3f})foreach(float distance in new[]{100f,40f,10f,2f})foreach(float side in new[]{-12f,0f,12f})
            {
                camera.aspect=aspect;
                var focus=new Vector3(center.x+side,center.y-6f,center.z-distance);
                type.GetMethod("FrameAirTarget",f).Invoke(game,new object[]{focus+new Vector3(0,2,-4.8f),focus});
                foreach(var point in corners.Concat(new[]{focus+Vector3.up*.9f,focus-Vector3.up*.9f}))
                {
                    var p=camera.WorldToViewportPoint(point);
                    if(p.z<=0||p.x<.07f||p.x>.93f||p.y<.12f||p.y>.88f)throw new Exception($"{scene}: target/player clipped at aspect {aspect}, distance {distance}, side {side}: {p}");
                    checks++;
                }
                if(camera.fieldOfView>72.01f)throw new Exception("Excessive camera FOV");
            }
            camera.ResetAspect();
        }
        var ringLoad=SceneManager.LoadSceneAsync("RingOfFire");while(!ringLoad.isDone)await Task.Delay(20);await Task.Delay(700);
        var rings=UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Where(p=>p.name=="Flames").ToArray();
        int alive=rings.Sum(p=>p.particleCount);
        if(rings.Length!=11||alive<100||alive>880)throw new Exception($"Unexpected ring effects: {rings.Length} emitters, {alive} particles");
        if(rings.Any(p=>p.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name!="Crashout/Stunt flame"))throw new Exception("Flame shader missing");
        var droplet=Resources.Load<Material>("StuntVfx/Droplet");
        if(!droplet||!droplet.shader.isSupported)throw new Exception("Droplet material unsupported");
        foreach(string shader in new[]{"Crashout/Stunt flame","Crashout/Stunt droplet","Crashout/Harbor turf","Crashout/Painted steel"})
            if(UnityEditor.ShaderUtil.GetShaderMessages(Shader.Find(shader)).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error))throw new Exception("Shader compilation error: "+shader);
        Debug.Log($"Graphics polish PASS: {checks} target/player viewport checks; {alive} live ring particles; all four shaders compile");
        return $"PASS: {checks} viewport checks across two events, three aspect ratios, four distances and three offsets; {alive} ring particles; shaders supported";
    }
}
