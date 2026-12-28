using System;
using UnityEditor;
using UnityEngine;

// Shared by scene setup tools; only particle rendering changes, never course colliders.
public static class FireRingVisuals
{
    public static void Apply(ParticleSystem particles, Material material)
    {
        particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=particles.main;
        main.startLifetime=new ParticleSystem.MinMaxCurve(.38f,.65f);
        main.maxParticles=180;
        main.startSpeed=new ParticleSystem.MinMaxCurve(.12f,.35f);
        main.startSize3D=true;
        main.startSizeX=new ParticleSystem.MinMaxCurve(1.1f,1.6f);
        main.startSizeY=new ParticleSystem.MinMaxCurve(1.5f,2.3f);
        main.startSizeZ=1f;
        main.startColor=Color.white;
        main.prewarm=true;
        var emission=particles.emission;emission.rateOverTime=240;
        var velocity=particles.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
        velocity.x=new ParticleSystem.MinMaxCurve(0f,0f);velocity.y=new ParticleSystem.MinMaxCurve(2.4f,3.6f);velocity.z=new ParticleSystem.MinMaxCurve(0f,0f);
        var noiseMotion=particles.noise;noiseMotion.enabled=true;noiseMotion.separateAxes=true;
        noiseMotion.strengthX=.35f;noiseMotion.strengthY=.2f;noiseMotion.strengthZ=.18f;
        noiseMotion.frequency=.8f;noiseMotion.scrollSpeed=1.6f;noiseMotion.quality=ParticleSystemNoiseQuality.Low;
        var shrink=particles.sizeOverLifetime;shrink.enabled=true;
        shrink.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0,.8f),new Keyframe(.15f,1f),new Keyframe(1,.2f)));
        var fade=particles.colorOverLifetime;fade.enabled=true;
        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1f,.45f,.1f),.65f),new GradientColorKey(new Color(.7f,.12f,.01f),1)},new[]{new GradientAlphaKey(.9f,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(.9f,.6f),new GradientAlphaKey(0,1)});fade.color=gradient;
        var renderer=particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial=material;renderer.renderMode=ParticleSystemRenderMode.Stretch;
        renderer.lengthScale=1.6f;renderer.velocityScale=.12f;
        renderer.pivot=new Vector3(0,.08f,0);
        renderer.sortMode=ParticleSystemSortMode.Distance;
        EditorUtility.SetDirty(particles);EditorUtility.SetDirty(renderer);
    }

    public static Material Material()
    {
        const string noisePath="Assets/BowlingMaterials/Flame turbulence.asset";
        var noise=AssetDatabase.LoadAssetAtPath<Texture2D>(noisePath);
        if(!noise)
        {
            noise=new Texture2D(128,128,TextureFormat.RGBA32,true,true){name="Flame turbulence",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            var pixels=new Color[128*128];
            float Tile(float x,float y,float offset)
            {
                float a=Mathf.PerlinNoise(x*5+offset,y*5+offset),b=Mathf.PerlinNoise((x-1)*5+offset,y*5+offset);
                float c=Mathf.PerlinNoise(x*5+offset,(y-1)*5+offset),d=Mathf.PerlinNoise((x-1)*5+offset,(y-1)*5+offset);
                return Mathf.Lerp(Mathf.Lerp(a,b,x),Mathf.Lerp(c,d,x),y);
            }
            for(int y=0;y<128;y++)for(int x=0;x<128;x++)pixels[y*128+x]=new Color(Tile(x/128f,y/128f,19),Tile(x/128f,y/128f,41),Tile(x/128f,y/128f,73),1);
            noise.SetPixels(pixels);noise.Apply(true,true);AssetDatabase.CreateAsset(noise,noisePath);
        }
        var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/BowlingMaterials/Ring flame.mat");
        if(!material)throw new InvalidOperationException("Ring flame material is missing");
        var serialized=new SerializedObject(material);
        var textures=serialized.FindProperty("m_SavedProperties.m_TexEnvs");
        for(int i=textures.arraySize-1;i>=0;i--)if(textures.GetArrayElementAtIndex(i).FindPropertyRelative("first").stringValue=="_MainTex")textures.DeleteArrayElementAtIndex(i);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        material.SetTexture("_Noise",noise);EditorUtility.SetDirty(material);
        return material;
    }
}
