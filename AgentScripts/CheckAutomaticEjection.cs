using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckAutomaticEjection
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    public static async Task<string> Main()
    {
        var type=typeof(StuntBowling);
        var shared=typeof(StuntRecords).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);
        var previous=shared.GetValue(null);
        string folder=Path.Combine(Path.GetTempPath(),"crashout-ejection-"+Guid.NewGuid().ToString("N"));
        shared.SetValue(null,new StuntRecords(Path.Combine(folder,"records.json")));
        int cases=0;
        async Task<StuntBowling> Load(string name,int driver=0)
        {
            var load=SceneManager.LoadSceneAsync(name);while(!load.isDone)await Task.Delay(20);await Task.Delay(80);
            var game=UnityEngine.Object.FindAnyObjectByType<StuntBowling>();game.enabled=false;
            type.GetField("selectedDriver",F).SetValue(game,driver);type.GetMethod("SelectDriver",F).Invoke(game,null);
            return game;
        }
        object Get(StuntBowling g,string field)=>type.GetField(field,F).GetValue(g);
        void Set(StuntBowling g,string field,object value)=>type.GetField(field,F).SetValue(g,value);
        void Run(StuntBowling g,string method,params object[] args)=>type.GetMethod(method,F).Invoke(g,args);
        void Phase(StuntBowling g,string name){var p=type.GetField("phase",F);p.SetValue(g,Enum.Parse(p.FieldType,name));}
        void Check(bool pass,string message){if(!pass)throw new Exception(message);}
        void Place(StuntBowling game,Vector3 position,Vector3 velocity)
        {
            var car=(Transform)Get(game,"car");var body=(Rigidbody)Get(game,"carBody");
            body.constraints=(RigidbodyConstraints)Get(game,"drivingConstraints");
            body.position=position;car.position=position;body.rotation=Quaternion.identity;car.rotation=Quaternion.identity;
            body.linearVelocity=velocity;body.angularVelocity=Vector3.zero;Physics.SyncTransforms();
        }
        try
        {
            foreach(string scene in new[]{"HighJump","LongJump"})foreach(int driver in new[]{0,1})foreach(float charge in new[]{0f,.35f,1f})
            {
                var game=await Load(scene,driver);
                float gate=(float)type.GetProperty("RampEjectZ",F).GetValue(game);
                var lip=scene=="HighJump"?(Transform)typeof(HighJumpCourse).GetField("rampLip",F).GetValue(Get(game,"jumpCourse")):(Transform)Get(game,"distanceOrigin");
                Check(gate>lip.position.z,"Gate is on or before ramp lip");
                float y=Mathf.Max(lip.position.y+1.5f,14f);
                Phase(game,charge==0?"Driving":"Aiming");Set(game,"aimStartedAt",Time.unscaledTime-charge);
                Place(game,new Vector3(0,y,gate-.1f),new Vector3(0,12,32));Run(game,"KeepCarOnRunway");
                Check(!(bool)Get(game,"ejected"),scene+": ejected before gate");
                Place(game,new Vector3(0,y,gate+.8f),new Vector3(0,12,32));Run(game,"KeepCarOnRunway");
                Check((bool)Get(game,"ejected")&&Get(game,"phase").ToString()=="Flying",scene+": crossing gate did not eject");
                Check(Mathf.Abs((float)Get(game,"launchForce")-charge)<.04f,scene+": held charge not preserved");
                Check(((Rigidbody)Get(game,"carBody")).linearVelocity.z>30,scene+": invisible gate stopped car");
                int contacts=UnityEngine.Object.FindObjectsByType<StuntBoneContact>(FindObjectsSortMode.None).Length;
                Run(game,"KeepCarOnRunway");
                Check(UnityEngine.Object.FindObjectsByType<StuntBoneContact>(FindObjectsSortMode.None).Length==contacts,scene+": gate ejected twice");
                cases++;
            }
            foreach(string scene in new[]{"HighJump","LongJump"})
            {
                var game=await Load(scene);Phase(game,"Aiming");Set(game,"aimStartedAt",Time.unscaledTime-1f);
                Run(game,"ReleaseAim");Run(game,"KeepCarOnRunway");
                Check((bool)Get(game,"ejected")&&(float)Get(game,"launchForce")>.99f,scene+": manual ejection broken");cases++;
            }
            var rings=await Load("RingOfFire");var fence=(Transform)Get(rings,"fence");
            var rims=(LineRenderer[])Get(rings,"ringRims");var target=(Transform)Get(rings,"landingTarget");
            Vector3 origin=new Vector3(0,1.65f,fence.position.z);
            Vector3 Velocity(float charge)=>(Vector3)type.GetMethod("LaunchVelocity",F).Invoke(rings,new object[]{origin,charge});
            float gravity=-((Vector3)type.GetProperty("FlightGravity",F).GetValue(rings)).y;
            float Range(Vector3 v)=>v.z*(v.y+Mathf.Sqrt(v.y*v.y+2*gravity*origin.y))/gravity;
            Place(rings,new Vector3(0,1,fence.position.z-10),new Vector3(0,0,50));
            var weak=Velocity(0);var half=Velocity(.5f);var full=Velocity(1);
            float targetDistance=target.position.z-origin.z;
            Check(Range(weak)<targetDistance*.4f&&Range(half)<targetDistance*.8f,"Uncharged/half-charge ring launch still reaches target");
            Check(Mathf.Abs(Range(full)-targetDistance)<10f,"Charged high-speed ring launch cannot reach target");
            int cleared=0;
            foreach(var rim in rims)
            {
                float t=(rim.transform.position.z-origin.z)/full.z;
                var p=origin+full*t+Vector3.down*(.5f*gravity*t*t);
                if(Vector2.Distance(new Vector2(p.x,p.y),new Vector2(rim.transform.position.x,rim.transform.position.y))<rim.GetPosition(0).magnitude-.5f)cleared++;
            }
            Check(cleared==11,"Charged high-speed arc does not fit all ring openings");
            Place(rings,new Vector3(0,1,fence.position.z-10),Vector3.zero);
            Check(Range(Velocity(1))<Range(full)*.5f,"Ring launch ignores approach speed");
            Place(rings,new Vector3(6,1,fence.position.z-10),new Vector3(0,0,50));
            Check(Mathf.Abs(Velocity(1).x)<.01f,"Ring launch still aims itself sideways at target");
            Debug.Log($"Ring charge ranges: zero {Range(weak):0.0}m, half {Range(half):0.0}m, full {Range(full):0.0}m; target {targetDistance:0.0}m; full arc clears {cleared}/11 openings");
            foreach(float charge in new[]{0f,.4f,1f})
            {
                var game=await Load("RingOfFire");var car=(Transform)Get(game,"car");var shape=(BoxCollider)Get(game,"carCollider");
                float front=shape.bounds.max.z-car.position.z;
                float stop=((Transform)Get(game,"fence")).position.z-.1f-front;
                Phase(game,charge==0?"Driving":"Aiming");Set(game,"aimStartedAt",Time.unscaledTime-charge);
                Place(game,new Vector3(0,1,stop),new Vector3(0,0,50));Run(game,"KeepCarOnRunway");
                Check((bool)Get(game,"ejected")&&Mathf.Abs((float)Get(game,"launchForce")-charge)<.04f,"Ring fallback does not use actual charge");cases++;
            }
            foreach(var trial in new[]{("HighJump",0f),("LongJump",0f),("RingOfFire",0f),("RingOfFire",1f)})
            {
                var game=await Load(trial.Item1);
                float line=trial.Item1=="RingOfFire"?((Transform)Get(game,"fence")).position.z:
                    (float)type.GetProperty("RampEjectZ",F).GetValue(game)-3f;
                bool ramp=trial.Item1!="RingOfFire";
                Place(game,new Vector3(0,ramp?14f:.8f,line-(ramp?1f:15f)),ramp?new Vector3(0,16,32):new Vector3(0,0,40));
                Phase(game,"Driving");Set(game,"stick",Vector2.up);Set(game,"throttle",1f);
                game.enabled=true;
                if(trial.Item2>0){Run(game,"Aim",-1);Set(game,"aimStartedAt",Time.unscaledTime-1.1f);}
                var timer=System.Diagnostics.Stopwatch.StartNew();
                while(!(bool)Get(game,"ejected")&&Get(game,"phase").ToString()!="Result"&&timer.ElapsedMilliseconds<10000)await Task.Delay(20);
                bool ejected=(bool)Get(game,"ejected");
                var body=(Rigidbody)Get(game,"carBody");
                Debug.Log($"Physics approach {trial.Item1}, charge {trial.Item2}: ejected {ejected}, phase {Get(game,"phase")}, car {body.position}, velocity {body.linearVelocity}, force {Get(game,"launchForce")}");
                game.enabled=false;
                Check(ejected&&Mathf.Abs((float)Get(game,"launchForce")-trial.Item2)<.04f,trial.Item1+": physical approach failed automatic ejection");
                cases++;
            }
            return $"PASS: {cases} automatic/manual ejection cases with both drivers; gates preserve momentum and charge, trigger once; four physical approach/takeoff checks, ring speed/charge ranges and 11-ring full-charge arc verified";
        }
        finally
        {
            shared.SetValue(null,previous);if(Directory.Exists(folder))Directory.Delete(folder,true);
        }
    }
}
