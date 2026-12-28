using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CheckFreeFall
{
    public static async Task<string> BothDrivers()
    {
        int previous=PlayerPrefs.GetInt(VehicleLoadout.DriverKey,-1);
        try { for(int i=0;i<2;i++){PlayerPrefs.SetInt(VehicleLoadout.DriverKey,i);await Main();}return "PASS: complete Free Fall checks with both characters"; }
        finally { if(previous<0)PlayerPrefs.DeleteKey(VehicleLoadout.DriverKey);else PlayerPrefs.SetInt(VehicleLoadout.DriverKey,previous); }
    }
    public static async Task<string> NaturalDrop()
    {
        EditorApplication.isPaused=false;
        var shared=typeof(Records).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);var previous=shared.GetValue(null);
        string folder=Path.Combine(Path.GetTempPath(),"crashout-natural-fall-"+Guid.NewGuid().ToString("N"));
        shared.SetValue(null,new Records(Path.Combine(folder,"records.json")));
        try
        {
            var load=SceneManager.LoadSceneAsync("FreeFall");while(!load.isDone)await Task.Delay(20);await Task.Delay(100);
            var game=UnityEngine.Object.FindAnyObjectByType<StuntManager>();var type=typeof(StuntManager);
            TestAccess.Set(game, "goAt", Time.unscaledTime-1f);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while(TestAccess.Get(game, "phase").ToString()!="Result"&&timer.ElapsedMilliseconds<90000)await Task.Delay(30);
            var course=UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            if(TestAccess.Get(game, "phase").ToString()!="Result"||!course.Landed)throw new Exception("Unassisted full descent stalled before the ground/result");
            if(course.Obstacles.Count!=FreeFallCourse.Layers*2)throw new Exception("Obstacle count grew during the descent");
            float elapsed=(float)TestAccess.Get(game, "flightTime");
            if(elapsed<58f||elapsed>70f)throw new Exception("Descent duration outside minute-long range: "+elapsed);
            return $"PASS: {elapsed:0.0}s game-time; natural minute-long descent reached ground and results in {timer.ElapsedMilliseconds/1000f:0.0}s; score {course.Score}, landing distance {course.LandingDistance:0.0}m; {course.Obstacles.Count} pooled obstacles";
        }
        finally{shared.SetValue(null,previous);if(Directory.Exists(folder))Directory.Delete(folder,true);}
    }
    const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    public static async Task<string> Main()
    {
        EditorApplication.isPaused=false;
        var shared=typeof(Records).GetField("shared",BindingFlags.Static|BindingFlags.NonPublic);var previous=shared.GetValue(null);
        string folder=Path.Combine(Path.GetTempPath(),"crashout-freefall-"+Guid.NewGuid().ToString("N"));
        shared.SetValue(null,new Records(Path.Combine(folder,"records.json")));
        var type=typeof(StuntManager);
        void Check(bool value,string message){if(!value)throw new Exception(message);}
        object Get(StuntManager g,string name)=>TestAccess.Get(g, name);
        void Set(StuntManager g,string name,object value)=>TestAccess.Set(g, name, value);
        void Run(StuntManager g,string method,params object[] args)=>TestAccess.Run(g, method, args);
        string Phase(StuntManager g)=>Get(g,"phase").ToString();
        try
        {
            var load=SceneManager.LoadSceneAsync("FreeFall");while(!load.isDone)await Task.Delay(20);await Task.Delay(200);
            var game=UnityEngine.Object.FindAnyObjectByType<StuntManager>();var course=UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();
            var rig=Get(game,"driver");Check(rig!=null,"Free Fall did not initialize");
            var bodies=((System.Collections.IEnumerable)rig.GetType().GetProperty("Bodies").GetValue(rig)).Cast<Rigidbody>().ToArray();
            Check(bodies.All(b=>b.GetComponents<CollisionRelay>().Length==1),"Shared impact audio was not attached to Free Fall bodies");
            var chest=(Rigidbody)rig.GetType().GetProperty("ChestBody").GetValue(rig);
            var poseField=rig.GetType().GetField("previousPose",BindingFlags.Static|BindingFlags.NonPublic);
            int startingPose=(int)poseField.GetValue(null);
            Check(startingPose>=0&&startingPose<4,"Free Fall did not use the shared randomized launch poses");
            Check(!((Transform)Get(game,"car")).gameObject.activeSelf,"Car is still visible/active");
            Check(Phase(game)=="Countdown"&&bodies.All(b=>b.isKinematic),"Countdown does not hold skydiver");
            Check(course.Obstacles.Count==FreeFallCourse.Layers*2&&course.Obstacles.Count(o=>o.Kind==FreeFallObstacle.Type.Ring)==FreeFallCourse.Layers/2&&course.Obstacles.Count(o=>o.Kind==FreeFallObstacle.Type.Dartboard)==FreeFallCourse.Layers/2,"Unexpected randomized course");
            Check(course.Obstacles.All(o=>Mathf.Abs(o.transform.position.x-course.TargetPoint.x)<=FreeFallCourse.ObjectHalfSize+.01f&&Mathf.Abs(o.transform.position.z-course.TargetPoint.z)<=FreeFallCourse.ObjectHalfSize+.01f),"Obstacle outside compact spawn box");
            Set(game,"goAt",Time.unscaledTime-1);await Task.Delay(100);game.enabled=false;
            Check(Phase(game)=="Flying"&&bodies.All(b=>!b.isKinematic),"Countdown did not start free fall");
            foreach(var input in new[]{Vector2.right,Vector2.left,Vector2.up,Vector2.down})
            {
                var centerShift=new Vector3(course.TargetPoint.x-chest.position.x,0,course.TargetPoint.z-chest.position.z);
                foreach(var b in bodies){b.position+=centerShift;b.linearVelocity=Vector3.down*FreeFallCourse.FallSpeed;}
                Set(game,"previousChest",chest.position);
                Set(game,"stick",input);
                var pose=bodies.Select(b=>b.position).ToArray();
                Run(game,"FixedUpdate");
                Check(bodies.Where((b,i)=>(b.position-pose[i]).sqrMagnitude>.0001f).Count()==0,"Steering teleported the ragdoll instead of applying force");
                for(int i=0;i<4;i++){Run(game,"FixedUpdate");await Task.Delay(25);}
                var velocity=bodies.Aggregate(Vector3.zero,(sum,b)=>sum+b.linearVelocity*b.mass)/bodies.Sum(b=>b.mass);
                Check(Vector2.Dot(new Vector2(velocity.x,velocity.z),input)>.1f,"Air steering failed for "+input);
            }
            foreach(var corner in new[]{new Vector2(30,30),new Vector2(-30,-30)})
            {
                var offset=course.TargetPoint+new Vector3(corner.x,chest.position.y-course.TargetPoint.y,corner.y)-chest.position;
                foreach(var b in bodies){b.position+=offset;b.linearVelocity=new Vector3(corner.x,0,corner.y);}
                var relative=bodies.Select(b=>b.position-chest.position).ToArray();Set(game,"previousChest",chest.position);Set(game,"stick",Vector2.zero);Run(game,"FixedUpdate");
                Check(Mathf.Abs(chest.position.x-course.TargetPoint.x)<=FreeFallCourse.FlightHalfSize+.01f&&Mathf.Abs(chest.position.z-course.TargetPoint.z)<=FreeFallCourse.FlightHalfSize+.01f,"Flight bounds failed");
                Check(bodies.Where((b,i)=>(b.position-chest.position-relative[i]).sqrMagnitude>.0001f).Count()==0,"Bounds tore apart joint spacing");
            }
            var ring=course.Obstacles.First(o=>o.Kind==FreeFallObstacle.Type.Ring);
            ring.gameObject.SetActive(true);
            void Cross(FreeFallObstacle o,Vector3 shift)=>typeof(FreeFallObstacle).GetMethod("CheckPassage",F).Invoke(o,new object[]{o.transform.position+shift+Vector3.up*2,o.transform.position+shift-Vector3.up*2});
            Cross(ring,Vector3.zero);int score=course.Score;Cross(ring,Vector3.zero);
            Check(score==250&&course.Score==score,"Ring pass not scored once");
            var missed=course.Obstacles.Last(o=>o.Kind==FreeFallObstacle.Type.Ring);Cross(missed,Vector3.right*9);
            Check(course.Score==score,"Missed ring scored");
            var board=course.Obstacles.First(o=>o.Kind==FreeFallObstacle.Type.Dartboard);board.gameObject.SetActive(true);
            var tile=board.GetComponentsInChildren<DartTile>().First(t=>(int)typeof(DartTile).GetField("points",F).GetValue(t)==500);
            Check((bool)type.GetMethod("ScoreDartTile",F).Invoke(game,new object[]{tile,chest,500,20f}),"Bullseye did not score");
            Check(!(bool)type.GetMethod("ScoreDartTile",F).Invoke(game,new object[]{tile,chest,500,20f})&&course.Score==750,"Board scored twice");
            var physicalBoard=course.Obstacles.Last(o=>o.Kind==FreeFallObstacle.Type.Dartboard);physicalBoard.gameObject.SetActive(true);
            Vector3 boardShift=physicalBoard.transform.position+Vector3.up*4f-chest.position;
            foreach(var b in bodies){b.position+=boardShift;b.linearVelocity=Vector3.down*38;b.angularVelocity=Vector3.zero;}
            Physics.SyncTransforms();Set(game,"previousChest",chest.position);game.enabled=true;var boardTimer=System.Diagnostics.Stopwatch.StartNew();
            while(!physicalBoard.Scored&&boardTimer.ElapsedMilliseconds<2500)await Task.Delay(20);
            Check(physicalBoard.Scored,"Terminal-speed physical dartboard hit did not score");
            int physicalDart=course.Score-750;
            Check(physicalDart is 100 or 200 or 500,"Physical dart score was invalid");
            var crate=course.Obstacles.First(o=>o.Kind==FreeFallObstacle.Type.Crate);crate.gameObject.SetActive(true);
            Vector3 shift=crate.transform.position+Vector3.up*4f-chest.position;
            foreach(var b in bodies){b.position+=shift;b.linearVelocity=Vector3.down*25;b.angularVelocity=Vector3.zero;}
            Physics.SyncTransforms();Set(game,"previousChest",chest.position);game.enabled=true;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while(!crate.Scored&&timer.ElapsedMilliseconds<2500)await Task.Delay(20);
            Check(crate.Scored&&course.Score==850+physicalDart,"Physical crate impact did not award bonus");
            var damage=Get(game,"boneDamage");
            while((int)damage.GetType().GetProperty("Count",F).GetValue(damage)==0&&timer.ElapsedMilliseconds<2500)await Task.Delay(20);
            Check((int)damage.GetType().GetProperty("Count",F).GetValue(damage)>0,"Existing bone-cracking system did not react to impact");
            int[] expected={500,300,150,50,0};float[] distances={0f,4f,8f,12f,20f};
            var points=typeof(FreeFallCourse).GetMethod("PointsForLanding",F|BindingFlags.Static);
            for(int i=0;i<distances.Length;i++)Check((int)points.Invoke(null,new object[]{distances[i]})==expected[i],"Landing accuracy bands incorrect");
            shift=course.TargetPoint+Vector3.up*7f-chest.position;
            foreach(var b in bodies){b.position+=shift;b.linearVelocity=Vector3.down*28;b.angularVelocity=Vector3.zero;}
            Physics.SyncTransforms();Set(game,"previousChest",chest.position);timer.Restart();
            while(Phase(game)!="Result"&&timer.ElapsedMilliseconds<10000)await Task.Delay(20);
            Check(Phase(game)=="Result"&&course.Landed,"Physical landing did not finish round");
            Check(course.LandingScore==500&&Mathf.Abs((float)Get(game,"totalScore")-(1350+physicalDart))<.01,"Landing/round total incorrect");
            Check(bodies.All(b=>b.isKinematic),"Result ragdoll did not freeze");
            var record=Records.Shared.Get(StuntKind.FreeFall);Check(record.hasRound&&record.bestRoundScore==1350+physicalDart&&!record.hasMatch,"Free Fall local record incorrect");
            var positions=course.Obstacles.Select(o=>o.transform.position).ToArray();Run(game,"AdvanceRound");
            await Task.Delay(250);var next=UnityEngine.Object.FindAnyObjectByType<StuntManager>();
            Check((int)Get(next,"round")==2,"Next round did not carry score");
            Check((int)poseField.GetValue(null)!=startingPose,"Next round repeated the starting pose");
            var nextCourse=UnityEngine.Object.FindAnyObjectByType<FreeFallCourse>();Check(nextCourse.Obstacles.Where((o,i)=>o.transform.position!=positions[i]).Any(),"Next round reused identical obstacle positions");
            Run(next,"ReturnToMainMenu");await Task.Delay(200);Check(SceneManager.GetActiveScene().name=="MainMenu","Main Menu action failed");
            return "PASS: countdown, no active car, four-axis physics steering, randomized round course, once-only rings/boards, physical crate impact and bone cracking, five landing bands, ground/result/freeze, local records, next round and menu";
        }
        finally{shared.SetValue(null,previous);if(Directory.Exists(folder))Directory.Delete(folder,true);}
    }
}
