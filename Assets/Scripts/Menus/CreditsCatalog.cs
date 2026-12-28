using System;
using UnityEngine;

[Serializable]
public sealed class AssetCredit
{
    public string category, title, creator, license, source, licenseUrl, notes;
    public string[] assetPrefixes;
}

public static class CreditsCatalog
{
    [Serializable] sealed class CreditList { public AssetCredit[] entries; }
    static AssetCredit[] entries;
    public static AssetCredit[] Entries => entries ??= JsonUtility.FromJson<CreditList>(Resources.Load<TextAsset>("Credits/ThirdParty").text).entries;
}
