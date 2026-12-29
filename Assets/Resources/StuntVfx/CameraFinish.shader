Shader "Hidden/Crashout/Camera finish"
{
    Properties { _MainTex("Scene", 2D) = "white" {} _GlowTex("Glow", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _GlowTex;
        float4 _MainTex_TexelSize;
        struct ScreenInput { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 sourceUv:TEXCOORD1; };
        ScreenInput Vert(appdata_img v)
        {
            v2f_img screen = vert_img(v);
            ScreenInput o; o.pos = screen.pos; o.uv = screen.uv; o.sourceUv = screen.uv;
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0) o.sourceUv.y = 1 - o.sourceUv.y;
            #endif
            return o;
        }
        half3 Bright(float2 uv)
        {
            half3 c = tex2D(_MainTex, uv).rgb;
            half peak = max(c.r, max(c.g, c.b));
            return c * max(0, peak - 1.15) / max(peak, .001);
        }
        half4 Extract(ScreenInput i) : SV_Target
        {
            float2 t = _MainTex_TexelSize.xy;
            return half4((Bright(i.sourceUv + t) + Bright(i.sourceUv - t) + Bright(i.sourceUv + float2(t.x, -t.y)) + Bright(i.sourceUv + float2(-t.x, t.y))) * .25, 1);
        }
        half4 Blur(ScreenInput i) : SV_Target
        {
            float2 t = _MainTex_TexelSize.xy * 1.5;
            half3 c = tex2D(_MainTex, i.sourceUv).rgb * .25;
            c += (tex2D(_MainTex, i.sourceUv + float2(t.x, 0)).rgb + tex2D(_MainTex, i.sourceUv - float2(t.x, 0)).rgb
                + tex2D(_MainTex, i.sourceUv + float2(0, t.y)).rgb + tex2D(_MainTex, i.sourceUv - float2(0, t.y)).rgb) * .125;
            c += (tex2D(_MainTex, i.sourceUv + t).rgb + tex2D(_MainTex, i.sourceUv - t).rgb
                + tex2D(_MainTex, i.sourceUv + float2(t.x, -t.y)).rgb + tex2D(_MainTex, i.sourceUv + float2(-t.x, t.y)).rgb) * .0625;
            return half4(c, 1);
        }
        half3 Antialias(float2 uv)
        {
            float2 t = _MainTex_TexelSize.xy;
            half3 center = tex2D(_MainTex, uv).rgb;
            half3 nw = tex2D(_MainTex, uv - t).rgb;
            half3 ne = tex2D(_MainTex, uv + float2(t.x, -t.y)).rgb;
            half3 sw = tex2D(_MainTex, uv + float2(-t.x, t.y)).rgb;
            half3 se = tex2D(_MainTex, uv + t).rgb;
            half3 weights = half3(.299, .587, .114);
            half m = dot(center, weights), a = dot(nw, weights), b = dot(ne, weights), c = dot(sw, weights), d = dot(se, weights);
            half low = min(m, min(min(a,b), min(c,d))), high = max(m, max(max(a,b), max(c,d)));
            if (high - low < max(.0312, high * .125)) return center;
            float2 direction = float2(-((a+b)-(c+d)), (a+c)-(b+d));
            float reduce = max((a+b+c+d) * .03125, .0078125);
            direction = clamp(direction / (min(abs(direction.x), abs(direction.y)) + reduce), -8, 8) * t;
            half3 pair = .5 * (tex2D(_MainTex, uv + direction * (-1.0/6.0)).rgb + tex2D(_MainTex, uv + direction * (1.0/6.0)).rgb);
            half3 wide = pair * .5 + .25 * (tex2D(_MainTex, uv - direction * .5).rgb + tex2D(_MainTex, uv + direction * .5).rgb);
            half luma = dot(wide, weights);
            return luma < low || luma > high ? pair : wide;
        }
        half4 Finish(ScreenInput i) : SV_Target
        {
            half3 c = Antialias(i.sourceUv) + tex2D(_GlowTex, i.uv).rgb * .28;
            c *= half3(1.045, 1.015, .985);
            half luminance = dot(c, half3(.2126, .7152, .0722));
            c = max(0, lerp(luminance.xxx, c, 1.06));
            c = max(0, (c - .18) * 1.06 + .18);
            half3 mapped = saturate((c * (2.51 * c + .03)) / (c * (2.43 * c + .59) + .14));
            half peak = max(c.r, max(c.g, c.b));
            half chroma = (peak - min(c.r, min(c.g, c.b))) / max(peak, .001);
            half3 preserved = c * max(mapped.r, max(mapped.g, mapped.b)) / max(peak, .001);
            c = lerp(mapped, preserved, smoothstep(1, 1.75, peak) * smoothstep(.2, .5, chroma));
            float2 edge = i.uv - .5;
            c *= 1 - dot(edge, edge) * .11;
            return half4(c, 1);
        }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Extract
            ENDCG
        }
        Pass { CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Blur
            ENDCG
        }
        Pass { CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Finish
            ENDCG
        }
    }
    Fallback Off
}
