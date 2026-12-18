using CarContollingScripts;
using UnityEngine;

public sealed class StuntLoadout : ScriptableObject
{
    [System.Serializable]
    public struct Finish
    {
        public string name;
        public Material paint;
        [Min(1)] public int accelerationPercent;
        [Min(1)] public int topSpeedKmh;
        [Min(0)] public int nitroBonusPercent;
    }

    public GameObject[] driverModels;
    public GameObject carModel;
    public Finish[] finishes;
    public const string DriverKey = "selectedDriverId", CarKey = "selectedCarId";
    public static StuntLoadout Load() => Resources.Load<StuntLoadout>("StuntMenu/Loadout");

    public void Apply(GameObject car, CarController controller, int index)
    {
        Finish selected = finishes[Mathf.Clamp(index, 0, finishes.Length - 1)];
        // 100% is the original Red Racer wheel-torque setting.
        controller.maxAcceleration = 34f * selected.accelerationPercent / 100f;
        controller.maxSpeed = selected.topSpeedKmh;
        controller.NitroSpeedMultiplier = 1f + selected.nitroBonusPercent / 100f;
        foreach (var mesh in car.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mesh.name != "Body" && mesh.name != "Spoiler") continue;
            // The second slot contains the lamps and glass.
            var materials = mesh.sharedMaterials;
            materials[0] = selected.paint;
            mesh.sharedMaterials = materials;
        }
    }
}
