Shader "Crashout/Ring glow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend One One
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert(appdata_full v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy;
                UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            half4 frag(v2f i):SV_Target
            {
                half edge = pow(saturate(1 - abs(i.uv.y * 2 - 1)), .7);
                half4 c = half4(half3(3.8, 1.45, .08) * edge, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, half4(0,0,0,0));
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
