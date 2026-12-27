using UnityEngine;

[CreateAssetMenu(menuName = "Crashout/Online settings")]
public sealed class StuntOnlineSettings : ScriptableObject
{
    public bool enabledForPlayers;
    public bool allowAccountSignIn;
    public string environment = "production";
}
