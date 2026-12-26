Shader "Crashout/Dock surfaces"
{
    Properties
    {
        _MainTex ("Surface with wetness in alpha", 2D) = "white" {}
        _WearTex ("Chipped enamel", 2D) = "white" {}
        _Tile ("Tile length in metres", Float) = 6
        _Ramp ("Worn launch chevrons", Range(0,1)) = 0
        _Road ("Concrete lane", Range(0,1)) = 0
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
        sampler2D _MainTex, _WearTex;
        half _Tile, _Metallic, _Road, _Ramp, _SafetyPaint;
        fixed4 _Color;
        struct Input { float3 worldPos; float3 worldNormal; };

        float2 TileOffset(float2 tile)
        {
            float3 hash = frac(tile.xyx * float3(.1031, .1030, .0973));
            hash += dot(hash, hash.yzx + 33.33);
            return frac((hash.xx + hash.yz) * hash.zy);
        }

        half4 SampleWear(sampler2D textureMap, float2 uv)
        {
            // Blend independently offset copies on a triangular grid, with stable mip levels.
            float2 grid = float2(uv.x - uv.y * .57735, uv.y * 1.1547);
            float2 cell = floor(grid);
            float2 local = frac(grid);
            float farTriangle = step(1, local.x + local.y);
            float2 corner = lerp(local, 1 - local.yx, farTriangle);
            float3 weights = float3(1 - corner.x - corner.y, corner.x, corner.y);
            weights *= weights;
            weights /= dot(weights, float3(1, 1, 1));
            float2 dx = ddx(uv);
            float2 dy = ddy(uv);
            half4 a = tex2Dgrad(textureMap, uv + TileOffset(cell + farTriangle), dx, dy);
            half4 b = tex2Dgrad(textureMap, uv + TileOffset(cell + float2(1, 0)), dx, dy);
            half4 c = tex2Dgrad(textureMap, uv + TileOffset(cell + float2(0, 1)), dx, dy);
            return a * weights.x + b * weights.y + c * weights.z;
        }

        void surf(Input i, inout SurfaceOutputStandard o)
        {
            // Project in metres so extending the long-jump floor preserves the size of cracks.
            float3 n = abs(i.worldNormal);
            float2 plane = n.y >= max(n.x, n.z) ? i.worldPos.xz :
                (n.x > n.z ? i.worldPos.zy : i.worldPos.xy);
            float2 uv = plane / _Tile;
            fixed4 surface = SampleWear(_MainTex, uv);
            o.Albedo = surface.rgb * _Color.rgb;
            if (_Road > .5)
            {
                // Several passes with slightly different steering lines leave paired rubber streaks.
                float z = i.worldPos.z;
                float lateral = i.worldPos.x - 1.9 * sin(z * .048) - .65 * sin(z * .11);
                float track = abs(abs(lateral) - .84);
                float secondTrack = abs(abs(i.worldPos.x + 2.4 + sin(z * .068)) - .84);
                half rubber = 1 - smoothstep(.045, .16, min(track, secondTrack));
                half breakup = tex2D(_MainTex, float2(i.worldPos.x * 1.9, z * .054)).r;
                o.Albedo *= 1 - rubber * saturate(.79 - breakup) * (.56 + .32 * sin(z * .13));
            }
            if (_Ramp > .5 && n.y > .35)
            {
                float bands = frac((i.worldPos.z + abs(i.worldPos.x) * .48) / 4.8);
                half stripe = smoothstep(.12,.16,bands) * (1 - smoothstep(.36,.40,bands));
                half3 oxide = SampleWear(_WearTex, uv * .8).rgb;
                half paint = smoothstep(.08, .51, oxide.g);
                o.Albedo = oxide * half3(.80,.55,.41);
                half3 pigment = lerp(half3(.36,.067,.033),half3(.77,.69,.54),stripe);
                o.Albedo = lerp(o.Albedo, pigment * (.62 + .52 * surface.r), paint);
            }
            if (_SafetyPaint > .5)
            {
                float section = (i.worldPos.z + i.worldPos.y * .65) / 3.2;
                half stripe = step(.5, frac(section));
                half wear = TileOffset(float2(floor(section * 2), floor(i.worldPos.x * .5))).x;
                half3 pigment = lerp(half3(.68,.64,.54), half3(.38,.08,.045), stripe);
                half3 stain = SampleWear(_WearTex, uv).rgb;
                half paint = smoothstep(.07 + wear * .12, .45 + wear * .12, stain.g);
                o.Albedo = lerp(o.Albedo * .56 + stain * .21, pigment * (.48 + surface.r + wear * .18), paint * .88);
            }
            o.Smoothness = lerp(.16, .34, _Metallic);
            o.Metallic = _Metallic;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
