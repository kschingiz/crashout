Shader "Crashout/Weathered siding"
{
    Properties
    {
        _MainTex ("Building atlas", 2D) = "white" {}
        _BumpMap ("Corrugation", 2D) = "bump" {}
        _BumpScale ("Relief", Float) = 1
        _WearTex ("Chipped enamel", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard
        #pragma target 3.0
        #include "UnityStandardUtils.cginc"
        sampler2D _MainTex, _BumpMap, _WearTex;
        half _BumpScale;
        struct Input { float2 uv_MainTex; float3 worldPos; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half3 baseColor = tex2D(_MainTex, i.uv_MainTex).rgb;
            float2 wall = float2(i.worldPos.x + i.worldPos.z, -i.worldPos.y);
            half3 oxide = tex2D(_WearTex, wall / float2(4.8, 7.5)).rgb;
            half rust = 1 - smoothstep(.09, .46, oxide.g);
            // Keep the atlas shadows, window openings, and ribbed sheet-metal relief.
            o.Albedo = lerp(baseColor, (.33 + baseColor * 1.6) * oxide * 1.55, rust * .76);
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, i.uv_MainTex), _BumpScale);
            o.Smoothness = lerp(.27, .10, rust);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
