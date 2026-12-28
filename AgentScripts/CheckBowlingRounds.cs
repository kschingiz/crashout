using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckBowlingRounds
{
    public static async Task<string> Main()
    {
        var records = typeof(StuntRecords).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var online = typeof(StuntOnline).GetField("shared", BindingFlags.Static | BindingFlags.NonPublic);
        var previousRecords = records.GetValue(null);
        var previousOnline = online.GetValue(null);
        string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crashout-bowling-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            records.SetValue(null, new StuntRecords(System.IO.Path.Combine(folder, "records.json")));
            online.SetValue(null, new StuntOnline(false, null));
            return await CheckRounds();
        }
        finally
        {
            records.SetValue(null, previousRecords);
            online.SetValue(null, previousOnline);
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
        }
    }

    static async Task<string> CheckRounds()
    {
        var load=SceneManager.LoadSceneAsync("Bowling");
        while(!load.isDone)await Task.Delay(20);
        await Task.Delay(80);
        const BindingFlags f=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var type=typeof(StuntManager);
        var game=UnityEngine.Object.FindAnyObjectByType<StuntManager>();
        object Field(string name)=>StuntTestAccess.Get(game, name);
        void Run(string name,params object[] args)=>StuntTestAccess.Run(game, name, args);
        void Check(bool pass,string message){if(!pass)throw new Exception(message);}
        void Phase(string value){var field=type.GetField("phase",f);field.SetValue(game,Enum.Parse(field.FieldType,value));}
        Rigidbody[] Pins()=>(Rigidbody[])Field("pins");
        async Task Next(int round)
        {
            Run("AdvanceRound");
            for(int i=0;i<60;i++)
            {
                await Task.Delay(30);
                var next=UnityEngine.Object.FindAnyObjectByType<StuntManager>();
                if(next&&next!=game&&(int)StuntTestAccess.Get(next, "round")==round&&StuntTestAccess.Get(next, "pinsInRound")!=null){game=next;return;}
            }
            throw new Exception("Round reload did not finish");
        }
        var wall=GameObject.Find("Backstop Arena Barrier").GetComponent<BoxCollider>();
        Check(wall.enabled&&!wall.isTrigger&&wall.bounds.size.y>=24&&wall.bounds.size.x>=28,"Large solid backstop missing");
        var probes=new GameObject[3];var hits=new bool[3];
        try
        {
            for(int i=0;i<3;i++)
            {
                probes[i]=new GameObject("Backstop collision test "+i);
                probes[i].transform.position=new Vector3((i-1)*12f,2f+i*10f,wall.bounds.min.z-3f);
                var capsule=probes[i].AddComponent<CapsuleCollider>();capsule.radius=.12f;capsule.height=.5f;
                var body=probes[i].AddComponent<Rigidbody>();body.useGravity=false;body.mass=4;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.linearVelocity=Vector3.forward*75f;
                int index=i;
                var listener=probes[i].AddComponent<HighJumpImpactAudio>();
                typeof(HighJumpImpactAudio).GetProperty("Contact",f).SetValue(listener,(Action<Collision>)(c=>{if(c.collider==wall)hits[index]=true;}));
            }
            Physics.SyncTransforms();
            for(int i=0;i<30&&!hits.All(h=>h);i++)await Task.Delay(30);
            Check(hits.All(h=>h),"Backstop missed a 75m/s ragdoll-sized probe");
            Check(probes.All(p=>p.transform.position.z<wall.bounds.min.z+.3f),"Probe escaped through backstop");
        }
        finally{foreach(var p in probes)if(p)UnityEngine.Object.Destroy(p);}

        void LayNine()
        {
            Phase("Flying");
            var pins=Pins();
            for(int i=0;i<pins.Length;i++)
            {
                pins[i].constraints=RigidbodyConstraints.FreezeAll;pins[i].detectCollisions=false;
                if(i==9)continue;
                pins[i].position=new Vector3(i%5*2f-4f,.7f,100f+i/5*3f);
                pins[i].rotation=Quaternion.Euler(0,0,90);
            }
        }
        LayNine();
        var lost=Pins()[9];lost.position=new Vector3(0,-6,145);lost.rotation=Quaternion.identity;
        lost.constraints=RigidbodyConstraints.None;lost.linearVelocity=Vector3.down*20f;
        Run("UpdateFallenPins");
        Check((bool)type.GetMethod("BodiesSettled",f).Invoke(game,new object[]{Pins(),true}),"An already lost falling pin stalls the round timer");
        Check(((bool[])Field("knockedDown")).Count(x=>x)==10,"Nine tilted pins plus upright lost pin still scores 9/10");
        Run("FinishShot");
        Check((int)Field("pinsDown")==10&&((Pose?[])Field("remainingRack")).All(p=>!p.HasValue),"Lost pin carried into next round");
        Check(Pins().All(p=>p.isKinematic),"Pin state is not frozen with scoring snapshot");
        float first=(float)Field("totalScore");Run("FinishShot");
        Check((float)Field("totalScore")==first&&first==750f,"Finish scored twice or strike score incorrect");
        await Next(2);
        Check(Pins().Count(p=>p.gameObject.activeInHierarchy)==10&&(int)Field("pinsAtRoundStart")==10,"Strike created an empty or ghost rack in round two");
        LayNine();
        Run("FinishShot");
        Check((int)Field("pinsDown")==9&&((Pose?[])Field("remainingRack")).Count(p=>p.HasValue)==1,"Real survivor was not carried correctly");
        await Next(3);
        Check(Pins().Count(p=>p.gameObject.activeInHierarchy)==1&&(int)Field("pinsAtRoundStart")==1&&((bool[])Field("pinsInRound")).Count(x=>x)==1,"Round three visible pins and denominator differ");
        Phase("Flying");Pins().Single(p=>p.gameObject.activeInHierarchy).gameObject.SetActive(false);
        Run("UpdateFallenPins");Run("FinishShot");
        Check((int)Field("pinsDown")==1&&(float)Field("totalScore")==1225f,"A missing last pin was not counted or inactive old pins scored again");
        await Next(1);
        Check(Pins().Count(p=>p.gameObject.activeInHierarchy)==10&&(float)Field("totalScore")==0f,"Match reset did not restore full rack");

        var sound=Field("stuntSound");var st=sound.GetType();
        var source=(AudioSource)st.GetField("bones",f).GetValue(sound);
        AudioClip previous=null;
        for(int i=0;i<8;i++)
        {
            st.GetMethod("BoneBreak",f).Invoke(sound,null);
            Check(source.clip&&source.clip.channels==1&&source.clip.length>1f,"Bone crunch clip missing or invalid");
            Check(source.clip!=previous,"Same crunch clip repeated immediately");previous=source.clip;
        }
        st.GetMethod("Pause",f).Invoke(sound,new object[]{true});Check(!source.isPlaying,"Bone sound does not pause");
        st.GetMethod("Pause",f).Invoke(sound,new object[]{false});
        return "PASS: 75m/s backstop at three heights, upright lost/missing pins, strike reload, one-pin carry, exact scores, no duplicate scoring, full match reset, valid varied crunch clips and pause";
    }
}
