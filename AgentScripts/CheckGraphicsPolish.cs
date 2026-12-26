using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckGraphicsPolish
{
    public static async Task<string> Main()
    {
        var ringLoad=SceneManager.LoadSceneAsync("RingOfFire");while(!ringLoad.isDone)await Task.Delay(20);await Task.Delay(700);
        var rings=UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Where(p=>p.name=="Flames").ToArray();
        int alive=rings.Sum(p=>p.particleCount);
        if(rings.Length!=11||alive<100||alive>1760)throw new Exception($"Unexpected ring effects: {rings.Length} emitters, {alive} particles");
        if(rings.Any(p=>p.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name!="Crashout/Stunt flame"))throw new Exception("Flame shader missing");
        if(rings.Any(p=>!p.main.prewarm||!p.GetComponent<ParticleSystemRenderer>().sharedMaterial.GetTexture("_Noise")||!p.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture))throw new Exception("Flame texture, turbulence or prewarm missing");
        var droplet=Resources.Load<Material>("StuntVfx/Droplet");
        if(!droplet||!droplet.shader.isSupported)throw new Exception("Droplet material unsupported");
        foreach(string shader in new[]{"Crashout/Stunt flame","Crashout/Stunt droplet","Crashout/Harbor turf","Crashout/Painted steel"})
            if(UnityEditor.ShaderUtil.GetShaderMessages(Shader.Find(shader)).Any(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error))throw new Exception("Shader compilation error: "+shader);
        Debug.Log($"Graphics polish PASS: {alive} live ring particles; all four shaders compile");
        return $"PASS: {alive} ring particles; shaders supported";
    }
}
