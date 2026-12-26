using UnityEngine;

// On each physics proxy so the hit is attributed to the actual limb, in every event.
public sealed class StuntBoneContact : MonoBehaviour
{
    internal System.Action<string, float, float, Vector3> Hit;
    internal System.Action Stabilize;
    internal Vector3 TorsoFront;
    Rigidbody body;
    void Awake() => body = GetComponent<Rigidbody>();

    void OnCollisionEnter(Collision collision)
    {
        if (collision.contactCount == 0 || body == null) return;
        Stabilize?.Invoke();
        float approach = 0f;
        Vector3 point = collision.GetContact(0).point;
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            if (speed < approach) continue;
            approach = speed;
            point = contact.point;
        }
        string bone = RegionAt(point);
        Hit?.Invoke(bone, approach, collision.impulse.magnitude / body.mass, point);
    }

    void OnCollisionStay(Collision collision) => Stabilize?.Invoke();
    internal string RegionAt(Vector3 point) => name == "spine_02" &&
        Vector3.Dot(point - body.worldCenterOfMass, transform.TransformDirection(TorsoFront)) < -.025f
            ? "spine" : name;
}
