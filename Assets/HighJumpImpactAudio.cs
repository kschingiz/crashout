using UnityEngine;

// Attach to the ragdoll bodies so contacts with existing scene colliders also report impacts.
public sealed class HighJumpImpactAudio : MonoBehaviour
{
    internal System.Action<Collision> Contact { private get; set; }

    void OnCollisionEnter(Collision collision) => Contact?.Invoke(collision);
}
