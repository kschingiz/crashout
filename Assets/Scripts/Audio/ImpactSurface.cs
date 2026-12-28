using UnityEngine;

public enum ImpactMaterial { Concrete, Metal, Net, Pins, Wood, Glass }

// The nearest label wins, so children can override a surface shared by their hierarchy.
[DisallowMultipleComponent]
public sealed class ImpactSurface : MonoBehaviour
{
    [SerializeField] ImpactMaterial material;
    public ImpactMaterial Material => material;

    public static ImpactMaterial Resolve(Collider collider)
    {
        var surface = collider.GetComponentInParent<ImpactSurface>();
        return surface ? surface.material : ImpactMaterial.Concrete;
    }

    public static void Set(GameObject target, ImpactMaterial material)
    {
        var surface = target.GetComponent<ImpactSurface>() ?? target.AddComponent<ImpactSurface>();
        surface.material = material;
    }
}
