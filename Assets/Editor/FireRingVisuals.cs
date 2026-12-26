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
        main.startLifetime=new ParticleSystem.MinMaxCurve(.55f,.8f);
        main.maxParticles=160;
        main.startSpeed=new ParticleSystem.MinMaxCurve(.12f,.35f);
        main.startSize3D=true;
        main.startSizeX=new ParticleSystem.MinMaxCurve(1.6f,2.2f);
        main.startSizeY=new ParticleSystem.MinMaxCurve(2f,3.1f);
        main.startSizeZ=1f;
        main.startColor=new Color(1f,.8f,.4f,1f);
        main.prewarm=true;
        var emission=particles.emission;emission.rateOverTime=180;
        var velocity=particles.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
        velocity.x=new ParticleSystem.MinMaxCurve(0f);velocity.y=new ParticleSystem.MinMaxCurve(1f);velocity.z=new ParticleSystem.MinMaxCurve(0f);
        var shrink=particles.sizeOverLifetime;shrink.enabled=true;
        shrink.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0,.8f),new Keyframe(.15f,1f),new Keyframe(1,.2f)));
        var fade=particles.colorOverLifetime;fade.enabled=true;
        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.9f,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(.9f,.6f),new GradientAlphaKey(0,1)});fade.color=gradient;
        var renderer=particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial=material;renderer.renderMode=ParticleSystemRenderMode.VerticalBillboard;
        renderer.pivot=new Vector3(0,.3f,0);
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
        const string flamePath="Assets/BowlingMaterials/Turbulent flame.png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(flamePath);
        importer.alphaIsTransparency=true;importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=512;
        importer.mipmapEnabled=true;importer.SaveAndReimport();
        AssetDatabase.ImportAsset(flamePath,ImportAssetOptions.ForceSynchronousImport);
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(flamePath);
        if(!texture)throw new InvalidOperationException("Flame texture failed to import");
        material.SetTexture("_MainTex",texture);
        material.SetTexture("_Noise",noise);EditorUtility.SetDirty(material);
        return material;
    }
}
