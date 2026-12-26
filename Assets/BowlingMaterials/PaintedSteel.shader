Shader "Crashout/Painted steel"
{
    Properties
    {
        _Color("Paint",Color)=(.2,.25,.28,1)
        _WearTex("Wear",2D)="white"{}
        _Metallic("Metallic",Range(0,1))=.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _WearTex;
        fixed4 _Color;
        half _Metallic;
        struct Input { float3 worldPos; float3 worldNormal; };
        void surf(Input IN,inout SurfaceOutputStandard o)
        {
            float3 n=abs(IN.worldNormal);
            float2 uv=n.y>n.x && n.y>n.z ? IN.worldPos.xz : n.x>n.z ? IN.worldPos.zy : IN.worldPos.xy;
            float wear=tex2D(_WearTex,uv*.45).r;
            float chip=1-smoothstep(.12,.23,wear);
            o.Albedo=lerp(_Color.rgb*(.88+wear*.16),float3(.12,.105,.085),chip*.65);
            o.Metallic=lerp(_Metallic,.7,chip);
            o.Smoothness=lerp(.32,.16,chip);
        }
        ENDCG
    }
    Fallback "Standard"
}
