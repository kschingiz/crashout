Shader "Crashout/Stunt flame"
{
    Properties { _MainTex("Flame",2D)="white"{} _Noise("Turbulence",2D)="gray"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        // Premultiplied alpha retains the orange body against the daylight sky.
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Noise;
            struct appdata { float4 vertex:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
            struct v2f { float4 pos:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; UNITY_FOG_COORDS(2) };
            v2f vert(appdata v)
            {
                v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.color=v.color; o.uv=v.uv; UNITY_TRANSFER_FOG(o,o.pos); return o;
            }
            half4 frag(v2f i):SV_Target
            {
                float y=i.uv.y;
                float2 flow=float2(i.world.x*.47+i.world.z*.31,i.world.y*.65-_Time.y*1.65);
                float2 large=tex2D(_Noise,flow*.43).rg;
                float fine=tex2D(_Noise,flow*1.17+float2(.17,-_Time.y*.23)).b;
                float2 uv=i.uv;
                uv.x+=(large.g-.5)*(.08+y*.15);
                uv.y+=(large.r-.5)*.13*y;
                half4 flame=tex2D(_MainTex,uv);
                float alpha=saturate(flame.a*1.12)*i.color.a*smoothstep(0,.045,y)*(1-smoothstep(.96,1,y));
                // RGB comes from the detailed flame asset; particle alpha supplies lifetime fading.
                half4 c=half4(flame.rgb*(1.15+fine*.35),alpha);
                UNITY_APPLY_FOG(i.fogCoord,c);
                c.rgb*=alpha;
                return c;
            }
            ENDCG
        }
    }
}
