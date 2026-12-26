Shader "Crashout/Stunt flame"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
            struct v2f { float4 pos:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert(appdata v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.color=v.color; o.uv=v.uv; UNITY_TRANSFER_FOG(o,o.pos); return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float y=i.uv.y;
                float bend=(sin(y*8+_Time.y*9)*.07+sin(y*17-_Time.y*7)*.035)*y;
                float width=max(.01,.42*pow(saturate(1-y),.85)*(1+.13*sin(y*21+_Time.y*11)));
                float edge=1-smoothstep(width*.55,width,abs(i.uv.x-.5+bend));
                float alpha=edge*smoothstep(0,.12,y)*(1-smoothstep(.55,1,y))*i.color.a;
                fixed4 c=fixed4(lerp(float3(1,.48,.055),float3(1,.11,.005),y),alpha);
                c.rgb*=i.color.rgb;
                UNITY_APPLY_FOG_COLOR(i.fogCoord,c,fixed4(0,0,0,0));
                return c;
            }
            ENDCG
        }
    }
}
