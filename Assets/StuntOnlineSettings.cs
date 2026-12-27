using UnityEngine;

[CreateAssetMenu(menuName = "Crashout/Online settings")]
public sealed class StuntOnlineSettings : ScriptableObject
{
    public bool enabledForPlayers;
    public string environment = "production";
}
