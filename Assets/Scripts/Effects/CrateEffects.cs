using UnityEngine;

public static class CrateEffects
{
    public static void Scatter(Rigidbody[] pieces, Vector3 center, Vector3 impactVelocity)
    {
        Vector3 kick = Vector3.ClampMagnitude(impactVelocity * .35f, 12f);
        foreach (var piece in pieces)
        {
            piece.gameObject.SetActive(true);
            piece.GetComponent<Renderer>().enabled = true;
            piece.detectCollisions = false;
            piece.isKinematic = false;
            Vector3 outward = Vector3.ProjectOnPlane(piece.worldCenterOfMass - center, Vector3.up);
            piece.linearVelocity = kick + outward.normalized * Random.Range(2f, 4f) + Vector3.up * Random.Range(3f, 5f);
            piece.angularVelocity = Random.onUnitSphere * Random.Range(5f, 11f);
            Object.Destroy(piece.gameObject, 1.2f);
        }
    }
}
