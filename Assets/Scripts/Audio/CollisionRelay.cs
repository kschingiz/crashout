using UnityEngine;

// Shared collision callback used by ragdoll impact audio and physical checks.
public sealed class CollisionRelay : MonoBehaviour
{
    internal System.Action<Collision> Contact { private get; set; }

    void OnCollisionEnter(Collision collision) => Contact?.Invoke(collision);
}
