using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run in Play mode: unity command script run --file AgentScripts/CheckBowlingMomentum.cs
public static class CheckBowlingMomentum
{
    public static async Task<string> Main()
    {
        var load = SceneManager.LoadSceneAsync("Bowling");
        while (!load.isDone) await Task.Delay(20);
        await Task.Delay(80);
        const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var game = UnityEngine.Object.FindAnyObjectByType<StuntBowling>();
        var type = typeof(StuntBowling);
        object Field(string name) => type.GetField(name, f).GetValue(game);
        void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
        var car = (Transform)Field("car");
        var body = (Rigidbody)Field("carBody");
        body.constraints = (RigidbodyConstraints)Field("drivingConstraints");
        var floor = (BoxCollider)Field("runwayFloor");
        var rack = (Transform)Field("rack");
        Vector3 origin = (Vector3)type.GetProperty("LaunchOrigin", f).GetValue(game);
        Vector3 Velocity(Vector3 at, float force) => (Vector3)type.GetMethod("LaunchVelocity", f).Invoke(game, new object[]{at,force});
        float gravity = -((Vector3)type.GetProperty("FlightGravity", f).GetValue(game)).y;
        float Range(Vector3 v, float height)
        {
            float time = (v.y + Mathf.Sqrt(v.y*v.y + 2f*gravity*height))/gravity;
            return Vector3.ProjectOnPlane(v,Vector3.up).magnitude * time;
        }
        body.linearVelocity = Vector3.zero;
        var stopped = Velocity(origin,1f);
        var weak = Velocity(origin,0f);
        float distance = Vector3.ProjectOnPlane(rack.position-origin,Vector3.up).magnitude;
        float stoppedRange = Range(stopped,Mathf.Max(0f,origin.y-floor.bounds.max.y));
        Check(stoppedRange < distance*.25f, "Stationary full-charge throw can still reach the distant rack");
        Check(Vector3.ProjectOnPlane(stopped,Vector3.up).magnitude <= 6.01f, "Stationary eject impulse too strong");
        Check(stopped.y > weak.y && stopped.z > weak.z, "Charge should still strengthen ejection");
        Check((Velocity(origin+new Vector3(100,20,-100),1f)-stopped).magnitude < .001f, "Launch still compensates for distance to rack");
        body.linearVelocity = new Vector3(4,2,30);
        Check((body.linearVelocity-new Vector3(4,2,30)).magnitude < .001f, "Test car velocity was blocked by constraints");
        var running = Velocity(origin,1f);
        Check((running-stopped-body.linearVelocity).magnitude < .001f, "Car momentum or lateral drift was lost");
        Check(Range(running,Mathf.Max(0f,origin.y-floor.bounds.max.y)) > stoppedRange*3f, "Approach speed does not meaningfully increase range");
        body.linearVelocity = Vector3.zero;
        Quaternion rotation = car.rotation;
        car.rotation = Quaternion.Euler(0,90,0);
        var sideways = Velocity(origin,1f);
        Check(sideways.x > 5.9f && Mathf.Abs(sideways.z) < .01f, "Launch turns toward the rack instead of following car heading");
        car.rotation = Quaternion.Euler(0,180,0);
        Check(Velocity(origin,1f).z < -5.9f, "Backward-facing eject still aims at pins");
        car.rotation = rotation;

        // Normal approach speed and a 60% charge must still produce a playable shot near the fence.
        body.linearVelocity = Vector3.forward * 40f;
        var launch = new Vector3(0,1.6f,((Transform)Field("fence")).position.z-3f);
        var playable = Velocity(launch,.6f);
        float timeToPins = (rack.position.z-launch.z)/playable.z;
        float heightAtPins = launch.y+playable.y*timeToPins-.5f*gravity*timeToPins*timeToPins;
        Check(heightAtPins > -.5f && heightAtPins < 3.5f, "Normal-speed 60%-charge throw no longer reaches pin height");
        body.linearVelocity = Vector3.forward * 60f;
        var forty = Velocity(launch,.4f);
        float fastTime = (rack.position.z-launch.z)/forty.z;
        float fastHeight = launch.y+forty.y*fastTime-.5f*gravity*fastTime*fastTime;
        Check(fastHeight > .25f && fastHeight < 2.6f, "40% force at high speed still flies above the pin bodies");
        body.linearVelocity = Vector3.zero;
        var phase = type.GetField("phase",f);
        phase.SetValue(game,Enum.Parse(phase.FieldType,"Ready"));
        type.GetMethod("Aim",f).Invoke(game,new object[]{-1});
        Check((bool)type.GetProperty("CanAim",f).GetValue(game)==false && !((LineRenderer)Field("arc")).enabled, "Charging state or hidden guide regressed");
        type.GetMethod("Launch",f).Invoke(game,new object[]{1f});
        var rig = Field("driver");
        var bodies = ((System.Collections.IEnumerable)rig.GetType().GetProperty("Bodies",f).GetValue(rig)).Cast<Rigidbody>().ToArray();
        float totalMass = bodies.Sum(b=>b.mass);
        var actual = bodies.Aggregate(Vector3.zero,(sum,b)=>sum+b.linearVelocity*b.mass)/totalMass;
        Check((actual-stopped).magnitude < .02f, "Real ragdoll launch does not match momentum-based velocity");
        float furthest = bodies.Max(b=>b.position.z);
        for(int i=0;i<250;i++)
        {
            await Task.Delay(40);
            furthest = Mathf.Max(furthest,bodies.Max(b=>b.position.z));
            if(Field("phase").ToString()=="Result") break;
        }
        Check(furthest < rack.position.z-80f, "Stationary ragdoll somehow reached the pins");
        Check((int)Field("pinsDown")==0, "Stationary throw knocked over distant pins");
        return $"PASS: stopped 100% range {stoppedRange:0.0}m vs {distance:0.0}m to pins, momentum/drift carry, real heading, distance independence, playable approach, and actual stationary ragdoll misses pins";
    }
}
