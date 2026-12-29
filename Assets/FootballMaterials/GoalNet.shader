Shader "Crashout/Goal net"
{
    Properties { _Color("Rope color", Color) = (.78,.80,.74,.85) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            half4 _Color;
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert(appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy;
                UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            float2 Integral(float2 x)
            {
                const float duty = .045 / .75;
                return floor(x) * duty + min(frac(x), duty);
            }
            half4 frag(v2f i):SV_Target
            {
                const float duty = .045 / .75;
                float2 grid = i.uv / .75 + duty * .5;
                float2 footprint = max(fwidth(grid), .0001);
                // Integrate rope coverage over the pixel, including multiple cells at distance.
                float2 coverage = saturate((Integral(grid + footprint * .5) - Integral(grid - footprint * .5)) / footprint);
                half alpha = (1 - (1 - coverage.x) * (1 - coverage.y)) * _Color.a;
                half3 light = .45 + _LightColor0.rgb * .55;
                half4 color = half4(_Color.rgb * light, alpha);
                UNITY_APPLY_FOG(i.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
