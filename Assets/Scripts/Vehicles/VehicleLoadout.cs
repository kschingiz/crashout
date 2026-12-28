using CarContollingScripts;
using UnityEngine;

public sealed class VehicleLoadout : ScriptableObject
{
    [System.Serializable]
    public struct Car
    {
        public string name;
        public GameObject model;
        [Min(1)] public int accelerationPercent;
        [Min(1)] public int topSpeedKmh;
        [Min(0)] public int nitroBonusPercent;
    }

    public GameObject[] driverModels;
    public Material redPaint;
    public Car[] cars;
    public const string DriverKey = "selectedDriverId", CarKey = "selectedCarId";
    public static VehicleLoadout Load() => Resources.Load<VehicleLoadout>("StuntMenu/Loadout");

    public Transform Apply(CarController controller, BoxCollider chassis, int index)
    {
        Car selected = cars[Mathf.Clamp(index, 0, cars.Length - 1)];
        // The shared baseline keeps each car's relative acceleration rating.
        controller.maxAcceleration = 55f * selected.accelerationPercent / 100f;
        foreach (var wheel in controller.wheels)
        {
            var traction = wheel.wheelCollider.forwardFriction;
            traction.stiffness = 2.4f;
            wheel.wheelCollider.forwardFriction = traction;
        }
        controller.maxSpeed = selected.topSpeedKmh;
        controller.NitroSpeedMultiplier = 1f + selected.nitroBonusPercent / 100f;

        if (selected.model)
            return FitModel(controller, chassis, selected.model);

        foreach (var mesh in chassis.transform.parent.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mesh.name != "Body" && mesh.name != "Spoiler") continue;
            var materials = mesh.sharedMaterials;
            materials[0] = redPaint;
            mesh.sharedMaterials = materials;
        }
        return null;
    }

    static Transform FitModel(CarController controller, BoxCollider chassis, GameObject prefab)
    {
        Transform car = controller.transform;
        foreach (var renderer in chassis.transform.parent.GetComponentsInChildren<MeshRenderer>())
            renderer.enabled = false;

        Transform model = Instantiate(prefab, car, false).transform;
        WheelCollider reference = controller.wheels[0].wheelCollider;
        // Match the old tire contact height before fitting the new wheelbase.
        float floor = car.InverseTransformPoint(reference.transform.TransformPoint(reference.center)).y - reference.radius;
        model.localPosition = Vector3.up * floor;
        for (int i = 0; i < controller.wheels.Count; i++)
        {
            var wheel = controller.wheels[i];
            var collider = wheel.wheelCollider;
            bool left = car.InverseTransformPoint(collider.transform.position).x < 0f;
            string axle = wheel.axel == CarController.Axel.Front ? "F" : "R";
            Transform rim = model.Find("Wheel_" + axle + (left ? "L" : "R"));
            collider.radius = rim.GetComponent<MeshFilter>().sharedMesh.bounds.extents.y;
            collider.transform.position = rim.position - collider.transform.TransformVector(collider.center);
            wheel.wheelModel = rim.gameObject;
            controller.wheels[i] = wheel;
        }

        Transform body = model.Find("Body");
        Bounds shell = body.GetComponent<MeshFilter>().sharedMesh.bounds;
        Vector3 min = shell.min + model.localPosition;
        Vector3 max = shell.max + model.localPosition;
        min.y = chassis.center.y - chassis.size.y * .5f;
        chassis.center = (min + max) * .5f;
        chassis.size = max - min;
        return model;
    }
}
