using System.Collections.Generic;
using UnityEngine;

internal sealed class DriverRig
{
    enum LaunchPose { FeetFirst, HeadFirst, Superman, Sideways }
    static int previousPose = -1;
    const float EjectionLift = .32f;
    static readonly string[] Sides = { "l", "r" };
    readonly Transform model;
    readonly Transform seat;
    readonly List<Renderer> seatedRenderers = new();
    readonly Dictionary<string, Transform> bones = new();
    readonly List<Rigidbody> bodies = new();
    readonly List<Collider> colliders = new();
    readonly List<(Transform bone, Transform body)> poseBindings = new();
    Transform physicsRoot;

    public Transform Chest => bones["spine_02"];
    public Vector3 Front => model.forward;
    public Rigidbody ChestBody { get; private set; }
    public float TotalMass { get; private set; }
    public Vector3 LaunchOrigin => Chest.position + Vector3.up * EjectionLift;
    public IReadOnlyList<Rigidbody> Bodies => bodies;
    public IReadOnlyList<Rigidbody> TorsoBodies { get; private set; }

    public DriverRig(Transform model, Transform seat)
    {
        this.model = model;
        this.seat = seat;
        foreach (Transform joint in model.GetComponentsInChildren<Transform>(true))
            bones.TryAdd(joint.name, joint);
        foreach (Animator animator in model.GetComponentsInChildren<Animator>(true))
            animator.enabled = false;
        // The Bandit prefab also contains weapon display meshes.
        foreach (Transform item in model.GetComponentsInChildren<Transform>(true))
        {
            if (item.name is "Revolver" or "RevolverDecor" or "Reload")
                item.gameObject.SetActive(false);
        }

        foreach (string side in Sides)
        {
            float outward = side == "l" ? -1f : 1f;
            AimBone("thigh_" + side, "calf_" + side, new Vector3(outward * .11f, -.11f, 1f));
            AimBone("calf_" + side, "foot_" + side, new Vector3(0f, -1f, .25f));
            AimBone("upperarm_" + side, "lowerarm_" + side, new Vector3(outward * .23f, -.8f, .55f));
            AimBone("lowerarm_" + side, "hand_" + side, new Vector3(-outward * .12f, .04f, 1f));
        }
        model.position += seat.position - bones["pelvis"].position;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.forceRenderingOff) continue;
            seatedRenderers.Add(renderer);
            renderer.forceRenderingOff = true;
        }
    }

    void AimBone(string name, string tipName, Vector3 localDirection)
    {
        Transform bone = bones[name];
        Vector3 direction = seat.TransformDirection(localDirection);
        bone.rotation = Quaternion.FromToRotation(bones[tipName].position - bone.position, direction) * bone.rotation;
    }

    public void Launch(Vector3 velocity, Rigidbody vehicle, bool freeFall = false)
    {
        Vector3 origin = LaunchOrigin;
        model.SetParent(null, true);
        LaunchPose pose = ChoosePose();
        PoseForLaunch(pose, freeFall ? new Vector3(0f, -.6f, 1f).normalized : velocity.normalized);
        model.position += origin - Chest.position;
        foreach (var renderer in seatedRenderers) renderer.forceRenderingOff = false;
        physicsRoot = new GameObject($"{model.name} Ragdoll").transform;
        foreach (SkinnedMeshRenderer mesh in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            mesh.updateWhenOffscreen = true;
        Rigidbody pelvis = AddBody("pelvis", "spine_02", .15f, 13f);
        Rigidbody chest = AddBody("spine_02", "head", .16f, 17f, pelvis, 22f);
        ChestBody = chest;
        // Head and limb joint wobble must not delay a stationary body's result.
        TorsoBodies = new[] { pelvis, chest };
        AddBody("head", null, .12f, 4f, chest, 26f);
        foreach (string side in Sides)
        {
            Rigidbody arm = AddBody("upperarm_" + side, "lowerarm_" + side, .076f, 3f, chest, 75f);
            AddBody("lowerarm_" + side, "hand_" + side, .065f, 2f, arm, 55f);
            Rigidbody leg = AddBody("thigh_" + side, "calf_" + side, .109f, 8f, pelvis, 50f);
            AddBody("calf_" + side, "foot_" + side, .082f, 5f, leg, 38f);
        }

        var vehicleColliders = vehicle.GetComponentsInChildren<Collider>();
        for (int i = 0; i < colliders.Count; i++)
        {
            Collider collider = colliders[i];
            foreach (var vehicleCollider in vehicleColliders)
                if (vehicleCollider.enabled && vehicleCollider.attachedRigidbody == vehicle)
                    Physics.IgnoreCollision(collider, vehicleCollider);
            for (int j = 0; j < i; j++) Physics.IgnoreCollision(collider, colliders[j]);
        }

        foreach (Rigidbody body in bodies)
        {
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        Physics.SyncTransforms();
        StartTumble(velocity, pelvis, chest, pose);
    }

    public void IgnoreCollisionWith(Collider other)
    {
        foreach (Collider collider in colliders)
            Physics.IgnoreCollision(collider, other);
    }

    static LaunchPose ChoosePose()
    {
        int choice = previousPose < 0 ? Random.Range(0, 4) : (previousPose + Random.Range(1, 4)) % 4;
        previousPose = choice;
        return (LaunchPose)choice;
    }

    void PoseForLaunch(LaunchPose pose, Vector3 heading)
    {
        foreach (string side in Sides)
        {
            float sign = side == "l" ? -1f : 1f;
            bool reaching = pose == LaunchPose.Superman;
            Vector3 arm = reaching ? new Vector3(sign * .15f, 1f, .1f) :
                pose == LaunchPose.Sideways ? new Vector3(sign, .1f, .1f) :
                new Vector3(sign * .42f, -.8f, .25f);
            AimBone("upperarm_" + side, "lowerarm_" + side, arm);
            AimBone("lowerarm_" + side, "hand_" + side, arm + Vector3.forward * .12f);
            AimBone("thigh_" + side, "calf_" + side, new Vector3(sign * .18f, -1f, .12f));
            float bend = pose == LaunchPose.Sideways && sign < 0f ? .95f : .16f;
            AimBone("calf_" + side, "foot_" + side, new Vector3(sign * .12f, -1f, -bend));
        }

        Vector3 spine = (bones["head"].position - bones["pelvis"].position).normalized;
        Vector3 target = pose == LaunchPose.FeetFirst ? -heading :
            pose == LaunchPose.Sideways ? Vector3.Cross(Vector3.up, heading).normalized : heading;
        model.rotation = Quaternion.AngleAxis(Random.Range(-16f, 16f), heading)
            * Quaternion.FromToRotation(spine, target) * model.rotation;
    }



    public void ApplyPhysicsPose()
    {
        // The pelvis follows the simulation. Other bones keep their bind lengths.
        var pelvis = poseBindings[0];
        pelvis.bone.SetPositionAndRotation(pelvis.body.position, pelvis.body.rotation);
        for (int i = 1; i < poseBindings.Count; i++)
        {
            var binding = poseBindings[i];
            binding.bone.rotation = binding.body.rotation;
        }
    }

    void StartTumble(Vector3 velocity, Rigidbody pelvis, Rigidbody chest, LaunchPose pose)
    {
        Vector3 heading = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
        if (heading.sqrMagnitude < .01f) heading = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, heading);
        Vector3 spin = pose switch
        {
            LaunchPose.FeetFirst => -right * Random.Range(.9f, 1.35f),
            LaunchPose.HeadFirst => right * Random.Range(.7f, 1.2f),
            LaunchPose.Sideways => heading * Random.Range(1.1f, 1.65f),
            _ => right * Random.Range(-.25f, .25f)
        };
        Vector3 center = Vector3.zero;
        float totalMass = 0f;
        foreach (Rigidbody body in bodies)
        {
            center += body.worldCenterOfMass * body.mass;
            totalMass += body.mass;
        }
        center /= totalMass;

        foreach (Rigidbody body in bodies)
        {
            // Spin around the mass center without changing the launch's overall velocity.
            Vector3 radius = body.worldCenterOfMass - center;
            body.linearVelocity = velocity + Vector3.Cross(spin, radius);
            body.angularVelocity = spin;
            if (body != pelvis && body != chest)
                body.angularVelocity += Random.insideUnitSphere * 2.8f;
        }
    }

    Rigidbody AddBody(string name, string tipName, float radius, float mass,
        Rigidbody connectedBody = null, float limit = 0f)
    {
        Transform bone = bones[name];
        Transform proxy = new GameObject(name).transform;
        proxy.SetParent(physicsRoot, false);
        proxy.SetPositionAndRotation(bone.position, bone.rotation);
        poseBindings.Add((bone, proxy));
        Rigidbody body = proxy.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.mass = mass;
        TotalMass += mass;
        body.solverIterations = 20;
        body.solverVelocityIterations = 8;
        bodies.Add(body);

        Transform shape = new GameObject("Ragdoll Collider").transform;
        shape.SetParent(proxy, false);
        Vector3 tip = tipName == null ? bone.position + (bone.position - Chest.position).normalized * .17f : bones[tipName].position;
        Vector3 axis = tip - bone.position;
        shape.SetPositionAndRotation(bone.position + axis * .5f, Quaternion.FromToRotation(Vector3.up, axis));
        CapsuleCollider capsule = shape.gameObject.AddComponent<CapsuleCollider>();
        capsule.radius = radius;
        capsule.height = Mathf.Max(axis.magnitude * 1.08f, 2f * radius);
        colliders.Add(capsule);

        if (connectedBody)
        {
            ConfigurableJoint joint = proxy.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = connectedBody;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = Vector3.zero;
            joint.connectedAnchor = connectedBody.transform.InverseTransformPoint(bone.position);
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Limited;
            joint.lowAngularXLimit = new SoftJointLimit { limit = -limit };
            joint.highAngularXLimit = new SoftJointLimit { limit = limit };
            joint.angularYLimit = joint.angularZLimit = new SoftJointLimit { limit = limit };
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = .035f;
            joint.projectionAngle = 10f;
        }
        return body;
    }
}
