using System;
using UnityEngine;

internal sealed class StuntInput
{
    readonly Action<int> Aim;
    readonly Action ReleaseAim, CancelAim;
    const float StickTravel = StuntScreen.StickTravel;
    public int aimFinger = -1, driveFinger = -1;
    bool mouseCharging;
    public Vector2 stickOrigin, stick;

    public StuntInput(Action<int> aim, Action release, Action cancel)
    { Aim = aim; ReleaseAim = release; CancelAim = cancel; }
    public void Reset() { mouseCharging = false; aimFinger = driveFinger = -1; stick = Vector2.zero; }

    static float StickAxis(float drag)
    {
        return Mathf.Sign(drag) * Mathf.InverseLerp(5f, StickTravel, Mathf.Abs(drag));
    }

    public void ReadDesktopActions(bool canAim, bool aiming)
    {
        StuntScreen.ControlRects(out _, out _, out Rect charge);
        Vector2 point = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / StuntScreen.Scale;
        if (Input.GetMouseButtonDown(0) && charge.Contains(point) && canAim)
        {
            Aim(-1);
            aiming = true;
            mouseCharging = true;
        }
        if (mouseCharging && Input.GetMouseButtonUp(0))
        {
            mouseCharging = false;
            if (aiming) ReleaseAim();
        }
    }

    public void ReadTouchControls(bool canAim)
    {
        StuntScreen.ControlRects(out _, out _, out Rect aim);
        bool drivingTouchFound = false, aimFingerFound = false;
        Rect safe = Screen.safeArea;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            bool ended = touch.phase is TouchPhase.Ended or TouchPhase.Canceled;
            if (touch.fingerId == aimFinger)
            {
                aimFingerFound = true;
                if (touch.phase == TouchPhase.Ended)
                {
                    ReleaseAim();
                    return;
                }
                else if (ended) CancelAim();
                continue;
            }
            Vector2 point = new Vector2(touch.position.x, Screen.height - touch.position.y) / StuntScreen.Scale;
            if (touch.phase == TouchPhase.Began)
            {
                if (driveFinger == -1 && safe.Contains(touch.position) && touch.position.x < safe.center.x)
                {
                    driveFinger = touch.fingerId;
                    stickOrigin = point;
                }
                else if (aim.Contains(point) && canAim)
                {
                    Aim(touch.fingerId);
                    canAim = false;
                    aimFingerFound = true;
                }
            }
            if (touch.fingerId != driveFinger || ended) continue;
            drivingTouchFound = true;
            Vector2 delta = point - stickOrigin;
            stick = new Vector2(StickAxis(delta.x), StickAxis(-delta.y));
        }
        if (!drivingTouchFound)
        {
            driveFinger = -1;
            stick = Vector2.zero;
        }
        if (aimFinger != -1 && !aimFingerFound) CancelAim();
    }

    public void ReadFreeFallInput(bool active)
    {
        if (!active) { stick = Vector2.zero; return; }
        Vector2 origin = StuntScreen.FreeFallPad;
        bool found = false;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            Vector2 point = new Vector2(touch.position.x, Screen.height - touch.position.y) / StuntScreen.Scale;
            if (touch.phase == TouchPhase.Began && driveFinger == -1 && Vector2.Distance(point, origin) < 65f) driveFinger = touch.fingerId;
            if (touch.fingerId != driveFinger) continue;
            found = touch.phase is not (TouchPhase.Ended or TouchPhase.Canceled);
            if (found) stick = Vector2.ClampMagnitude(new Vector2(point.x - origin.x, origin.y - point.y) / StickTravel, 1f);
        }
        if (driveFinger >= 0 && !found) { driveFinger = -1; stick = Vector2.zero; }
        if (Application.isMobilePlatform) return;
        Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / StuntScreen.Scale;
        if (Input.GetMouseButtonDown(0) && Vector2.Distance(mouse, origin) < 65f) driveFinger = -2;
        if (driveFinger == -2)
        {
            if (Input.GetMouseButton(0)) stick = Vector2.ClampMagnitude(new Vector2(mouse.x - origin.x, origin.y - mouse.y) / StickTravel, 1f);
            else { driveFinger = -1; stick = Vector2.zero; }
        }
        else stick = Vector2.ClampMagnitude(new Vector2((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f),
            (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f)), 1f);
    }

}
