Shader "Crashout/Stunt flame"
{
    Properties { _Noise("Turbulence",2D)="gray"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        // Premultiplied alpha retains the red-orange body against the daylight sky.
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
            sampler2D _Noise;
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
                float2 flow=float2(i.world.x*.85+i.world.z*.49,i.world.y*.9-_Time.y*2.7);
                float2 coarse=tex2D(_Noise,flow*.65).rg;
                float fine=tex2D(_Noise,flow*1.8+float2(.17,-_Time.y*.5)).b;
                float n=saturate((coarse.r-.5)*4+.5);
                float detail=saturate((fine-.5)*4+.5);
                float2 p=(i.uv-float2(.5,.43))*float2(2,1.65);
                p.x+=(coarse.g-.5)*1.1*y;
                float density=.86-length(p)+(n-.5)*.65+(detail-.5)*.2;
                float alpha=smoothstep(0,.48,density)*i.color.a*
                    smoothstep(0,.08,y)*(1-smoothstep(.9,1,y));
                float heat=saturate(density*1.05+(1-y)*.08);
                half3 color=lerp(half3(.85,.008,.001),half3(1.6,.13,.003),smoothstep(0,.45,heat));
                color=lerp(color,half3(2.0,.30,.008),smoothstep(.5,.95,heat));
                color=lerp(color,half3(2.2,.43,.025),smoothstep(.94,1,heat));
                half3 tinted=color*i.color.rgb;
                alpha*=smoothstep(0,.5,alpha);
                half4 c=half4(tinted,alpha);
                UNITY_APPLY_FOG(i.fogCoord,c);
                c.rgb*=alpha;
                return c;
            }
            ENDCG
        }
    }
}
