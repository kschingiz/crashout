using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run outside Play mode through Pipeline. Updates visual assets without rebuilding courses or colliders.
public static class ApplyGraphicsPolish
{
    const string Folder = "Assets/BowlingMaterials/";
    public static string Main()
    {
        if(EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first");
        AssetDatabase.Refresh();
        System.IO.Directory.CreateDirectory("Assets/Resources/StuntVfx");
        var droplet = Material("Assets/Resources/StuntVfx/Droplet.mat", "Crashout/Stunt droplet");
        var flame = Material(Folder+"Ring flame.mat", "Crashout/Stunt flame");
        var steel = Material(Folder+"Worn ring steel.mat", "Crashout/Painted steel");
        steel.color = new Color(.24f,.29f,.31f);
        steel.SetTexture("_WearTex",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Chipped dock enamel.png"));
        steel.SetFloat("_Metallic",.65f);
        EditorUtility.SetDirty(steel);
        var hotSteel=Material(Folder+"Heated ring steel.mat","Crashout/Painted steel");
        hotSteel.color=new Color(.09f,.06f,.04f); hotSteel.SetFloat("_Metallic",.15f);
        hotSteel.SetTexture("_WearTex",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Chipped dock enamel.png"));
        EditorUtility.SetDirty(hotSteel);
        foreach(var name in new[]{"Pitch green","Defender jersey","Goal enamel","Sign navy"})
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/FootballMaterials/"+name+".mat");
            var color = material.color;
            material.shader=Shader.Find(name=="Pitch green"?"Crashout/Harbor turf":"Crashout/Painted steel");
            material.color=color;
            if(name!="Pitch green") material.SetTexture("_WearTex",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Chipped dock enamel.png"));
            EditorUtility.SetDirty(material);
        }
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Beveled steel.asset");
        if(!mesh){mesh=Bevel();AssetDatabase.CreateAsset(mesh,Folder+"Beveled steel.asset");}
        foreach(var name in new[]{"RingOfFire","Football"})
        {
            var scene=EditorSceneManager.OpenScene("Assets/"+name+".unity",OpenSceneMode.Additive);
            try
            {
                var objects=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
                if(name=="RingOfFire")
                {
                    foreach(var p in objects.Select(t=>t.GetComponent<ParticleSystem>()).Where(p=>p&&p.name=="Flames"))
                    {
                        var main=p.main; main.startLifetime=new ParticleSystem.MinMaxCurve(.4f,.7f); main.maxParticles=80;
                        main.startSpeed=new ParticleSystem.MinMaxCurve(.15f,.45f);
                        main.startSize3D=true; main.startSizeX=new ParticleSystem.MinMaxCurve(.8f,1.3f); main.startSizeY=new ParticleSystem.MinMaxCurve(1.5f,2.3f); main.startSizeZ=1f;
                        main.startColor=Color.white;
                        var emission=p.emission; emission.rateOverTime=80;
                        var velocity=p.velocityOverLifetime; velocity.enabled=true; velocity.space=ParticleSystemSimulationSpace.World;
                        velocity.x=new ParticleSystem.MinMaxCurve(0f); velocity.y=new ParticleSystem.MinMaxCurve(1.4f); velocity.z=new ParticleSystem.MinMaxCurve(0f);
                        var shrink=p.sizeOverLifetime; shrink.enabled=true; shrink.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0,.55f),new Keyframe(.2f,1f),new Keyframe(1,0)));
                        var fade=p.colorOverLifetime; fade.enabled=true;
                        var gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(0,1)}); fade.color=gradient;
                        var renderer=p.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial=flame; renderer.renderMode=ParticleSystemRenderMode.VerticalBillboard;
                    }
                    foreach(var r in objects.Select(t=>t.GetComponent<Renderer>()).Where(r=>r&&r.sharedMaterial&&r.sharedMaterial.name=="Steel")) r.sharedMaterial=steel;
                    foreach(var rim in objects.Select(t=>t.GetComponent<LineRenderer>()).Where(r=>r&&r.name.StartsWith("Fire ring "))) rim.sharedMaterial=hotSteel;
                }
                foreach(var filter in objects.Select(t=>t.GetComponent<MeshFilter>()).Where(f=>f&&f.sharedMesh&&f.sharedMesh.name=="Cube"))
                {
                    bool defender=filter.GetComponentInParent<FootballDefender>();
                    bool support=name=="RingOfFire" && filter.GetComponent<Renderer>().sharedMaterial==steel;
                    if(defender||support)filter.sharedMesh=mesh;
                }
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            finally{EditorSceneManager.CloseScene(scene,true);}
        }
        foreach(var path in new[]{"Dry quay slabs.png","Chipped dock enamel.png","Enamel scuffs.png"})
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(Folder+path); importer.anisoLevel=8; importer.SaveAndReimport();
        }
        int quality=QualitySettings.GetQualityLevel();
        for(int i=0;i<QualitySettings.names.Length;i++){QualitySettings.SetQualityLevel(i,false); QualitySettings.anisotropicFiltering=i<2?AnisotropicFiltering.Enable:AnisotropicFiltering.Disable;}
        QualitySettings.SetQualityLevel(quality,false);
        PlayerSettings.bundleVersion="0.1.24"; PlayerSettings.Android.bundleVersionCode=25;
        AssetDatabase.SaveAssets();
        return "Updated 11 flame emitters, painted props, beveled visual meshes, turf and surface filtering; v0.1.24 (25)";
    }
    static Material Material(string path,string shader)
    {
        var material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material){material=new Material(Shader.Find(shader));AssetDatabase.CreateAsset(material,path);}
        return material;
    }
    static Mesh Bevel()
    {
        var vertices=new List<Vector3>(); var triangles=new List<int>();
        const float a=.5f,b=.44f;
        void Face(params Vector3[] points)
        {
            int start=vertices.Count; Vector3 center=Vector3.zero;foreach(var p in points)center+=p;
            if(Vector3.Dot(Vector3.Cross(points[1]-points[0],points[2]-points[0]),center)<0)Array.Reverse(points);
            vertices.AddRange(points);for(int i=1;i<points.Length-1;i++)triangles.AddRange(new[]{start,start+i,start+i+1});
        }
        Vector3 V(int axis,float x,float y,float z)=>axis==0?new Vector3(x,y,z):axis==1?new Vector3(z,x,y):new Vector3(y,z,x);
        for(int axis=0;axis<3;axis++)foreach(int s in new[]{-1,1})Face(V(axis,s*a,-b,-b),V(axis,s*a,b,-b),V(axis,s*a,b,b),V(axis,s*a,-b,b));
        for(int axis=0;axis<3;axis++)foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1})
            Face(V(axis,s*a,t*b,-b),V(axis,s*b,t*a,-b),V(axis,s*b,t*a,b),V(axis,s*a,t*b,b));
        foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1})foreach(int z in new[]{-1,1})
            Face(new Vector3(x*a,y*b,z*b),new Vector3(x*b,y*a,z*b),new Vector3(x*b,y*b,z*a));
        var mesh=new Mesh{name="Beveled steel"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
}
