Shader "Crashout/Dock surfaces"
{
    Properties
    {
        _MainTex ("Surface with wetness in alpha", 2D) = "white" {}
        _Tile ("Tile length in metres", Float) = 6
        _SafetyPaint ("Barrier stripes", Range(0,1)) = 0
        _Metallic ("Exposed metal", Range(0,1)) = 0
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard
        #pragma target 3.0
        sampler2D _MainTex;
        half _Tile, _Metallic, _SafetyPaint;
        fixed4 _Color;
        struct Input { float3 worldPos; float3 worldNormal; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            // Project in metres so extending the long-jump floor preserves the size of cracks.
            float3 n = abs(i.worldNormal);
            float2 plane = n.y >= max(n.x, n.z) ? i.worldPos.xz :
                (n.x > n.z ? i.worldPos.zy : i.worldPos.xy);
            float2 uv = plane / _Tile;
            fixed4 surface = tex2D(_MainTex, uv);
            half patch = tex2D(_MainTex, uv.yx * .29 + .37).a;
            half wet = smoothstep(.38, .76, patch) * saturate(surface.a * 1.8);
            o.Albedo = surface.rgb * _Color.rgb * lerp(1.10, .67, wet);
            if (_SafetyPaint > .5)
            {
                half stripe = step(.5, frac((i.worldPos.z + i.worldPos.y * .65) / 3.2));
                half3 pigment = lerp(half3(.68,.64,.54), half3(.38,.08,.045), stripe);
                o.Albedo = lerp(o.Albedo, pigment * (.55 + surface.r), .68 * smoothstep(.1,.58,surface.a));
            }
            o.Smoothness = lerp(.19, .89, wet);
            o.Metallic = _Metallic;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
