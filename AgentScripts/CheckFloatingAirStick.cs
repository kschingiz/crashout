using System;
using UnityEngine;

public static class CheckFloatingAirStick
{
    public static string Main()
    {
        var type = typeof(StuntManager).Assembly.GetType("GameplayInput");
        var controls = Activator.CreateInstance(type, new object[] { (Action<int>)(_ => { }), (Action)(() => { }), (Action)(() => { }) });
        var finger = type.GetField("driveFinger");
        var stick = type.GetField("stick");
        var origin = type.GetField("stickOrigin");
        var read = type.GetMethod("ReadAirInput");
        foreach (int pointer in new[] { 42, -2 })
        {
            finger.SetValue(controls, pointer);
            stick.SetValue(controls, Vector2.one);
            origin.SetValue(controls, new Vector2(200f, 180f));
            read.Invoke(controls, new object[] { false });
            if ((int)finger.GetValue(controls) != -1 || (Vector2)stick.GetValue(controls) != Vector2.zero)
                throw new Exception("Disabled air steering retained a touch/mouse pointer or input");
        }
        finger.SetValue(controls, -2);
        origin.SetValue(controls, new Vector2(260f, 240f));
        stick.SetValue(controls, Vector2.one);
        if (Input.GetMouseButton(0)) throw new Exception("Release check requires no held mouse button");
        read.Invoke(controls, new object[] { true });
        if ((int)finger.GetValue(controls) != -1 || (Vector2)stick.GetValue(controls) != Vector2.zero || (Vector2)origin.GetValue(controls) != new Vector2(260f, 240f))
            throw new Exception("Released mouse did not clear input while preserving the captured origin");
        return "PASS: inactive air input releases both touch and mouse pointers; mouse release clears steering without shifting its captured origin";
    }
}
