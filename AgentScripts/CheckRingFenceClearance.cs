using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckRingFenceClearance
{
    public static async Task<string> Main()
    {
        const BindingFlags f=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        var type=typeof(StuntBowling);
        var shared=typeof(StuntRecords).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);
        var previous=shared.GetValue(null);
        string folder=Path.Combine(Path.GetTempPath(),"crashout-fence-"+Guid.NewGuid().ToString("N"));
        shared.SetValue(null,new StuntRecords(Path.Combine(folder,"records.json")));
        int cases=0;float lowestRise=float.PositiveInfinity;
        try
        {
            foreach(int driver in new[]{0,1})for(int pose=0;pose<4;pose++)
            {
                var load=SceneManager.LoadSceneAsync("RingOfFire");while(!load.isDone)await Task.Delay(20);await Task.Delay(80);
                var game=UnityEngine.Object.FindAnyObjectByType<StuntBowling>();game.enabled=false;
                object Get(string name)=>type.GetField(name,f).GetValue(game);
                type.GetField("selectedDriver",f).SetValue(game,driver);type.GetMethod("SelectDriver",f).Invoke(game,null);
                var car=(Transform)Get("car");var body=(Rigidbody)Get("carBody");var shape=(BoxCollider)Get("carCollider");var fence=(Transform)Get("fence");
                float front=shape.bounds.max.z-car.position.z;
                Vector3 position=new Vector3(0,.8f,fence.position.z-.1f-front);
                body.constraints=(RigidbodyConstraints)Get("drivingConstraints");body.position=position;car.position=position;
                body.rotation=Quaternion.identity;car.rotation=Quaternion.identity;body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;
                Physics.SyncTransforms();
                var rig=Get("driver");rig.GetType().GetField("previousPose",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,-1);
                int seed=0;for(;seed<1000;seed++){UnityEngine.Random.InitState(seed);if(UnityEngine.Random.Range(0,4)==pose)break;}
                UnityEngine.Random.InitState(seed);
                var phase=type.GetField("phase",f);phase.SetValue(game,Enum.Parse(phase.FieldType,"Driving"));
                type.GetMethod("KeepCarOnRunway",f).Invoke(game,null);
                if(!(bool)Get("ejected")||(float)Get("launchForce")!=0)throw new Exception("Stopped car did not auto-eject at zero charge");
                var chest=(Rigidbody)rig.GetType().GetProperty("ChestBody").GetValue(rig);
                float startY=chest.position.y;
                if(chest.linearVelocity.z<11.5f||chest.linearVelocity.y<8.5f)throw new Exception("Clearance kick missing");
                game.enabled=true;
                float started=Time.time;var timer=System.Diagnostics.Stopwatch.StartNew();
                while(chest.position.z<fence.position.z+1f&&timer.ElapsedMilliseconds<3000&&Time.time-started<1f)await Task.Delay(10);
                game.enabled=false;
                float rise=chest.position.y-startY;lowestRise=Mathf.Min(lowestRise,rise);
                float top=fence.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger).Max(c=>c.bounds.max.y);
                if(chest.position.z<fence.position.z+1f||chest.position.y<top+.35f||rise<1f)
                    throw new Exception($"Driver {driver}, pose {pose}: did not clear fence: torso {chest.position}, fence top {top:0.00}, rise {rise:0.00}");
                Debug.Log($"Fence clearance driver {driver}, pose {pose}: torso {chest.position.y:0.00}m above ground, fence top {top:0.00}m, rise {rise:0.00}m");
                cases++;
            }
            return $"PASS: {cases} stopped-car auto-ejections, both drivers and all four poses; minimum torso rise {lowestRise:0.00}m while clearing the fence";
        }
        finally
        {
            shared.SetValue(null,previous);if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
