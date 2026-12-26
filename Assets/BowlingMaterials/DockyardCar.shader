Shader "Crashout/Weathered car paint"
{
    Properties
    {
        _MainTex ("Car palette", 2D) = "white" {}
        _Grain ("Surface grain", 2D) = "gray" {}
        _WearTex ("Chipped enamel", 2D) = "white" {}
        _Paint ("Oxide red paint", Color) = (.48,.16,.13,1)
        _Stripe ("Faded ivory", Color) = (.78,.72,.59,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard vertex:vert
        #pragma target 3.0
        sampler2D _MainTex, _Grain, _WearTex;
        fixed4 _Paint, _Stripe;
        struct Input { float2 uv_MainTex; float3 bodyPosition; };
        void vert(inout appdata_full v, out Input data)
        {
            UNITY_INITIALIZE_OUTPUT(Input, data);
            data.bodyPosition = v.vertex.xyz;
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            fixed3 palette = tex2D(_MainTex, i.uv_MainTex).rgb;
            // The stock atlas reserves four yellow swatches for the painted panels.
            half panel = smoothstep(.10,.25, palette.r-palette.b)
                       * smoothstep(.09,.20, palette.g-palette.b);
            float3 p = i.bodyPosition;
            float2 uv = float2(p.z + .37*p.x, p.y + .69*p.x);
            half roughness = tex2D(_Grain, uv*.63).r;
            half grain = tex2D(_Grain, uv*2.7).r;
            half stripe = 1.0-smoothstep(.078,.088, abs(abs(p.x)-.26));
            half3 paint = lerp(_Paint.rgb, _Stripe.rgb, stripe);
            paint *= (.67+.46*palette.r) * (.77+.68*grain);
            half dust = saturate(.62-p.y*.58) * saturate(.32+roughness);
            paint = lerp(paint, half3(.24,.17,.11), dust*.46);
            // Irregular chips reveal oxidized steel along the lower quarter panels.
            half3 oxide = tex2D(_WearTex, uv * .86).rgb;
            half wear = 1 - smoothstep(.075, .39 + .12 * dust, oxide.g);
            paint = lerp(paint, oxide * half3(1.35,.89,.68) + .017, wear);
            o.Albedo = lerp(palette, paint, panel);
            o.Metallic = .30*panel;
            o.Smoothness = lerp(.26, .64-dust*.24-wear*.18, panel);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
