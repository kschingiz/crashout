using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CarContollingScripts;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run in Play mode: unity command script run --file AgentScripts/CheckUnifiedStuntControls.cs
public static class CheckUnifiedStuntControls
{
    public static async Task<string> Main()
    {
        const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var type = typeof(StuntManager);
        foreach (string scene in new[]{"Bowling","HighJump","LongJump","RingOfFire","Darts","Football"})
        {
            var load = SceneManager.LoadSceneAsync(scene);
            while (!load.isDone) await Task.Delay(20);
            await Task.Delay(80);
            var game = UnityEngine.Object.FindAnyObjectByType<StuntManager>();
            void Check(bool value, string message) { if (!value) throw new Exception(scene + ": " + message); }
            object Field(string name) => TestAccess.Get(game, name);
            void Set(string name, object value) => TestAccess.Set(game, name, value);
            bool Read(string name) => (bool)type.GetProperty(name, f).GetValue(game);
            void Run(string name, params object[] args) => TestAccess.Run(game, name, args);
            void Phase(string value) { var field = type.GetField("phase", f); field.SetValue(game, Enum.Parse(field.FieldType, value)); }
            var arc = (LineRenderer)Field("arc");
            var car = (Transform)Field("car");
            var body = (Rigidbody)Field("carBody");
            var controller = (CarController)Field("carController");
            Quaternion heading = car.rotation;
            Phase("Ready"); Set("throttle", 0f); Set("stick", Vector2.zero); body.linearVelocity = Vector3.zero;
            car.rotation = Quaternion.Euler(0,180,0);
            Check(Read("CanAim"), "Cannot charge at start, at rest, facing away from target");
            Check(!Read("NitroActive"), "Idle car should not accelerate itself");
            Run("Aim", -1);
            Check(Field("phase").ToString() == "Aiming" && !arc.enabled, "Charging displayed a flying vector");
            Run("CancelAim");
            Check(!arc.enabled, "Cancel restored flying vector");
            car.rotation = heading;

            Phase("Ready"); Run("UpdateDriveInput", -1f, 0f);
            Check(Field("phase").ToString() == "Driving" && (float)Field("throttle") == -1f,
                "Reverse from the initial ready state was ignored");

            Phase("Driving"); Set("throttle", 1f); Set("stick", Vector2.zero);
            Check(Read("NitroActive"), "Forward throttle did not automatically enable boost");
            Run("FixedUpdate");
            Check(controller.wheels.All(w => w.wheelCollider.motorTorque > controller.maxAcceleration * 70f), "Boost torque was not applied to wheels");
            Set("throttle", -1f); Set("stick", Vector2.down);
            Check(!Read("NitroActive"), "Boost prevented braking");
            Run("FixedUpdate");
            Check(controller.wheels.All(w => w.wheelCollider.motorTorque == 0f && w.wheelCollider.brakeTorque > 0f), "Brake did not override boost");
            Set("stick", Vector2.zero);
            Check(!Read("NitroActive"), "Reverse incorrectly enabled boost");
            Set("throttle", 0f);

            object[] rects = { null,null,null };
            type.GetMethod("TouchControlRects", f).Invoke(game, rects);
            var charge = (Rect)rects[2];
            Check(charge.width == 116f && charge.height == 44f, "Charge hit area does not match the compact button");
            Check(!charge.Overlaps((Rect)rects[0]) && !charge.Overlaps((Rect)rects[1]), "Charge and steering overlap");
            Check(type.GetMethod("NitroRect", f) == null && type.GetField("nitroFinger", f) == null, "Removed nitro control still handles input");

            Phase("Ready"); Run("Aim", -1); Run("ReleaseAim");
            Check(Field("phase").ToString() == "Flying" && !arc.enabled, "Release failed to launch from starting position");
            var rig = Field("driver");
            var bodies = ((System.Collections.IEnumerable)rig.GetType().GetProperty("Bodies", f).GetValue(rig)).Cast<Rigidbody>().ToArray();
            foreach (var part in bodies) { part.position += Vector3.up * 50f; part.linearVelocity = Vector3.zero; part.angularVelocity = Vector3.zero; }
            Physics.SyncTransforms();
            Check(Read("CanNudge") || (bool)TestAccess.Get(game, "AllowsAirInput"), "Air steering unavailable");
            game.enabled = false;
            Check(!Read("NitroActive"), "Car kept boosting after ejection");
            Vector3 side = Vector3.Cross(Vector3.up, (Vector3)Field("flightHeading"));
            float Velocity() => bodies.Sum(b => Vector3.Dot(b.linearVelocity, side) * b.mass) / bodies.Sum(b => b.mass);
            Set("airSteer", 1); Set("stick", Vector2.right); Run("FixedUpdate");
            await Task.Delay(100);
            Check(Velocity() > .01f, "Right air steer did not move the ragdoll");
            foreach (var part in bodies) { part.linearVelocity = Vector3.zero; part.angularVelocity = Vector3.zero; }
            Set("airSteer", -1); Set("stick", Vector2.left); Run("FixedUpdate");
            await Task.Delay(100);
            Check(Velocity() < -.01f, "Left air steer did not move the ragdoll");
            var landing = Field("landingDetector");
            typeof(LandingDetector).GetField("<LandedAt>k__BackingField", f).SetValue(landing, Time.fixedTime);
            Check(!Read("CanNudge") && !(bool)TestAccess.Get(game, "AllowsAirInput"), "Steering remained enabled after landing");
            Phase("Result"); Check(!Read("CanAim") && !Read("NitroActive"), "Results still accept charge or boost");
        }
        return "PASS in all 6 stunts: charge from rest anywhere, hidden vector, automatic forward boost, working brakes/reverse, compact shared hit area, launch, physical left/right air steering, and landing/results guards";
    }
}
