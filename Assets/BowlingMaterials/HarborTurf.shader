Shader "Crashout/Harbor turf"
{
    Properties { _Color("Grass",Color)=(.16,.28,.12,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        fixed4 _Color;
        struct Input { float3 worldPos; };
        float hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            float2 p=IN.worldPos.xz;
            float stripe=.75+.25*smoothstep(-.12,.12,sin(p.y*.42));
            float grain=hash(floor(p*35));
            float visible=1-saturate(max(length(ddx(p)),length(ddy(p)))*35);
            float wear=.92+.08*sin(p.x*.7+sin(p.y*.23));
            o.Albedo=_Color.rgb*stripe*wear*(1+(grain-.5)*.24*visible);
            o.Smoothness=.06;
            o.Metallic=0;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
