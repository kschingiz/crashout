using UnityEngine;

internal sealed class GameplayCamera
{
    public struct Frame
    {
        public bool Flying, FreeFall, JumpEvent, DistanceCourse, TookOff, FlightPath;
        public float CarSpeed;
        public Vector3 Focus, Heading;
        public Transform RigRoot, Goal, IgnoredObstacles;
    }
    readonly Camera cam;
    readonly float baseFieldOfView;
    readonly RaycastHit[] cameraHits = new RaycastHit[64];
    Vector3 cameraFocus, cameraHeading;
    Vector2 cameraFraming;
    float cameraLead;
    Transform ignoredObstacles;
    bool followingFreeFall;

    public GameplayCamera(Camera camera)
    {
        cam = camera; baseFieldOfView = camera.fieldOfView;
        if (!camera.TryGetComponent<CameraFinish>(out _)) camera.gameObject.AddComponent<CameraFinish>();
    }

    public void Follow(Frame frame, bool snap)
    {
        bool flying = frame.Flying;
        Vector3 focus = frame.Focus;
        Transform rigRoot = frame.RigRoot;
        ignoredObstacles = frame.IgnoredObstacles;
        if (!frame.FreeFall) followingFreeFall = false;
        if (flying && frame.FlightPath)
        {
            float blend = snap ? 1f : 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime);
            Vector3 direction = frame.Heading.sqrMagnitude > .01f ? frame.Heading : Vector3.forward;
            cameraHeading = snap ? direction : Vector3.Slerp(cameraHeading, direction, blend).normalized;
            Vector3 desired = focus - cameraHeading * 10f + Vector3.up * 3f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 68f, blend);
            Vector3 smoothedEye = Vector3.Lerp(cam.transform.position, desired, snap ? 1f : 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            cam.transform.position = ResolveCameraPosition(focus, smoothedEye, cameraHeading, rigRoot);
            Quaternion look = Quaternion.LookRotation(focus + cameraHeading * 12f - cam.transform.position);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, look, blend);
            return;
        }
        if (frame.FreeFall)
        {
            float blend = snap ? 1f : 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
            if (followingFreeFall) cam.transform.position += focus - cameraFocus;
            cam.transform.position = Vector3.Lerp(cam.transform.position, focus + new Vector3(0f, 5f, -1.8f), blend);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(new Vector3(0f, -12f, 2f)), blend);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 62f, blend);
            cameraFocus = focus;
            followingFreeFall = true;
            return;
        }
        if (frame.Goal != null)
        {
            float blend = snap ? 1f : 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime);
            cam.transform.position = Vector3.Lerp(cam.transform.position, frame.Goal.TransformPoint(new Vector3(-4f, 13f, -36f)), blend);
            Quaternion look = Quaternion.LookRotation(frame.Goal.TransformPoint(new Vector3(0f, 9f, 2f)) - cam.transform.position);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, look, blend);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 48f, blend);
            return;
        }
        // LateUpdate can read the interpolated render pose instead of the last physics step.
        Vector3 heading = frame.Heading;
        Vector2 framing = flying ? new Vector2(4.8f, 2f) : new Vector2(4.7f, 1.55f);
        if (frame.JumpEvent && !frame.DistanceCourse && frame.TookOff)
        {
            heading = new Vector3(-.84f, 0f, .54f);
            framing = new Vector2(6.8f, 2.5f);
        }
        float focusBlend = snap ? 1f : 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime);
        float framingBlend = snap ? 1f : 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime);
        cameraFocus = flying && frame.JumpEvent ? focus : Vector3.Lerp(cameraFocus, focus, focusBlend);
        cameraHeading = snap ? heading : Vector3.Slerp(cameraHeading, heading, framingBlend);
        cameraFraming = Vector2.Lerp(cameraFraming, framing, framingBlend);
        cameraLead = Mathf.Lerp(cameraLead, flying ? .4f : 4.2f, framingBlend);
        float fov = baseFieldOfView + (flying ? 0f : 6f * Mathf.Clamp01(frame.CarSpeed / 50f));
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, framingBlend);
        Vector3 eye = cameraFocus - cameraHeading * cameraFraming.x + Vector3.up * cameraFraming.y;
        Vector3 shoulder = Vector3.Cross(Vector3.up, cameraHeading) * .62f;
        if (!flying && !frame.TookOff) eye += shoulder;
        eye.y = Mathf.Max(eye.y, 1.9f);
        if (frame.DistanceCourse) eye = ResolveCameraPosition(focus, eye, cameraHeading, rigRoot);
        cam.transform.position = eye;
        cam.transform.LookAt(frame.DistanceCourse && flying ? focus : cameraFocus + cameraHeading * cameraLead + (!flying && !frame.TookOff ? shoulder : Vector3.zero));
    }

    Vector3 ResolveCameraPosition(Vector3 focus, Vector3 desired, Vector3 heading, Transform rigRoot)
    {
        // Validate the final, smoothed position and all near-plane corners on wide phones.
        float halfHeight = cam.nearClipPlane * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
        float clearance = new Vector3(halfHeight * cam.aspect, halfHeight, cam.nearClipPlane).magnitude + .08f;
        Vector3 anchor = AboveSurface(focus + Vector3.up * clearance, clearance);
        Vector3 eye = ClearCameraPosition(anchor, AboveSurface(desired, clearance), clearance, rigRoot);
        if ((eye - focus).sqrMagnitude < 9f)
        {
            Vector3 back = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
            if (back.sqrMagnitude < .01f) back = Vector3.forward;
            Vector3 raised = ClearCameraPosition(anchor, AboveSurface(anchor + Vector3.up * 4f - back * 5f, clearance), clearance, rigRoot);
            if ((raised - focus).sqrMagnitude > (eye - focus).sqrMagnitude) eye = raised;
        }
        return AboveSurface(eye, clearance);
    }

    Vector3 AboveSurface(Vector3 position, float clearance)
    {
        // Sweeps miss a surface when their starting sphere already overlaps it.
        Vector3 probe = position + Vector3.up * 18f;
        int hits = Physics.RaycastNonAlloc(probe, Vector3.down, cameraHits, 18f + clearance * 3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = cameraHits[i];
            if (hit.rigidbody || hit.normal.y < .35f || IsIgnoredObstacle(hit.collider)) continue;
            position.y = Mathf.Max(position.y, hit.point.y + clearance / hit.normal.y + .08f);
        }
        return position;
    }

    bool IsIgnoredObstacle(Collider collider) => ignoredObstacles && collider.transform.IsChildOf(ignoredObstacles);

    Vector3 ClearCameraPosition(Vector3 focus, Vector3 eye, float clearance, Transform rigRoot)
    {
        Vector3 offset = eye - focus;
        float distance = offset.magnitude;
        Vector3 direction = offset.normalized;
        int count = Physics.SphereCastNonAlloc(focus, clearance, direction, cameraHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = cameraHits[i];
            if (hit.collider.transform.IsChildOf(rigRoot) || IsIgnoredObstacle(hit.collider)) continue;
            distance = Mathf.Min(distance, Mathf.Max(.05f, hit.distance - .08f));
        }
        return focus + direction * distance;
    }

}
