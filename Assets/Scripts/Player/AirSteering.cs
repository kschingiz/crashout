using UnityEngine;

internal sealed class AirSteering
{
    readonly DriverRig driver;
    readonly Vector3 forward, side;
    readonly bool allowsForwardThrust;
    float forwardSpeed;

    public AirSteering(DriverRig driver, Vector3 heading, bool allowsForwardThrust)
    {
        this.driver = driver;
        this.allowsForwardThrust = allowsForwardThrust;
        forward = heading.sqrMagnitude > .01f ? heading.normalized : Vector3.forward;
        side = Vector3.Cross(Vector3.up, forward);
        forwardSpeed = Vector3.Dot(Velocity(), forward);
    }

    Vector3 Velocity()
    {
        Vector3 velocity = Vector3.zero;
        foreach (var body in driver.Bodies) velocity += body.linearVelocity * body.mass;
        return velocity / driver.TotalMass;
    }

    public void SetForwardSpeed(float speed) => forwardSpeed = speed;

    public void Apply(Vector2 input)
    {
        if (driver.ChestBody.isKinematic) return;
        input = Vector2.ClampMagnitude(input, 1f);
        Vector3 velocity = Vector3.ProjectOnPlane(Velocity(), Vector3.up);
        float desiredForward = forwardSpeed + input.y * 8f;
        if (!allowsForwardThrust)
        {
            float currentForward = Vector3.Dot(velocity, forward);
            // Preserve natural flight momentum; down may brake but cannot restore lost speed.
            desiredForward = input.y < 0f ? Mathf.Min(currentForward, desiredForward) : currentForward;
        }
        Vector3 desired = side * (input.x * 9f) + forward * desiredForward;
        Vector3 correction = Vector3.ClampMagnitude((desired - velocity) * 3f, 12f);
        // Pull the chest, as the old buttons did; joints carry the limbs instead of translating every part together.
        driver.ChestBody.AddForce(correction * driver.TotalMass, ForceMode.Force);
    }
}
