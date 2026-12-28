using UnityEngine;

[CreateAssetMenu(menuName = "Crashout/Online settings")]
public sealed class OnlineSettings : ScriptableObject
{
    public bool enabledForPlayers;
    public bool allowAccountSignIn;
    public string environment = "production";
}
