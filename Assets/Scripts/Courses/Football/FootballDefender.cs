using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class FootballDefender : MonoBehaviour
{
    Rigidbody body;
    Vector3 origin;
    float phase, startedAt;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        origin = transform.localPosition;
        phase = Random.Range(0f, Mathf.PI * 2f);
        origin.x = 11f * Mathf.Sin(phase);
        body.position = transform.parent.TransformPoint(origin);
        startedAt = Time.fixedTime;
    }

    void FixedUpdate()
    {
        Vector3 position = origin;
        position.x = 11f * Mathf.Sin(phase + (Time.fixedTime - startedAt) * .75f);
        body.MovePosition(transform.parent.TransformPoint(position));
    }
}
