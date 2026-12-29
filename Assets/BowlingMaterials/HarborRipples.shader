Shader "Crashout/Harbor Ripples"
{
    Properties
    {
        _Tex ("Ocean panorama", Cube) = "black" {}
        _Tint ("Panorama tint", Color) = (.5, .5, .5, 1)
        _Exposure ("Panorama exposure", Float) = 1
        _Rotation ("Panorama rotation", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            samplerCUBE _Tex;
            half4 _Tex_HDR, _Tint;
            float _Exposure, _Rotation;

            half3 OceanBackground(float3 direction)
            {
                float angle = -_Rotation * UNITY_PI / 180;
                float sine, cosine;
                sincos(angle, sine, cosine);
                direction.xz = mul(float2x2(cosine, -sine, sine, cosine), direction.xz);
                return DecodeHDR(texCUBE(_Tex, direction), _Tex_HDR) * _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure;
            }

            struct Input { float4 vertex : POSITION; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; UNITY_FOG_COORDS(1) };

            float2 SwellPhase(float2 p, float t)
            {
                return float2(dot(p, float2(.12, .09)) - t * .8,
                              dot(p, float2(-.085, .15)) + t * .64);
            }

            Varyings vert(Input input)
            {
                Varyings output;
                float3 world = mul(unity_ObjectToWorld, input.vertex).xyz;
                float2 phase = SwellPhase(world.xz, _Time.y);
                world.y += .22 * sin(phase.x) + .12 * sin(phase.y);
                output.position = UnityWorldToClipPos(world);
                output.world = world;
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.world.xz;
                float t = _Time.y;
                float2 phase = SwellPhase(p, t);
                float2 slope = .22 * float2(.12, .09) * cos(phase.x)
                             + .12 * float2(-.085, .15) * cos(phase.y);
                // Wind ripples keep their world scale and fade before they alias at distance.
                float detail = saturate(1 - length(fwidth(p)) * .7);
                float2 drift = p + float2(sin(dot(p, float2(.13, .07)) + t * .11),
                                          sin(dot(p, float2(-.05, .17)) - t * .07)) * 2.5;
                float ripple = dot(drift, float2(.65, .30)) - t * 1.25 + .6 * sin(phase.y);
                float crossRipple = dot(drift, float2(-1.4, .9)) + t * 1.9 + .4 * sin(phase.x);
                slope += detail * (.09 * float2(.65, .30) * cos(ripple)
                                  + .045 * float2(-1.4, .9) * cos(crossRipple));
                slope += detail * detail * .013 * float2(3.1, 1.9) * cos(dot(p, float2(3.1, 1.9)) - t * 2.7);
                float aerial = smoothstep(100, 650, length(_WorldSpaceCameraPos - input.world));
                slope *= lerp(1, .12, aerial);
                half3 normal = normalize(float3(-slope.x, 1, -slope.y));
                half3 view = normalize(_WorldSpaceCameraPos - input.world);
                half3 reflected = reflect(-view, normal);
                half3 sky = lerp(half3(.13, .29, .37), half3(.48, .67, .80), saturate(reflected.y));
                half3 environment = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflected), unity_SpecCube0_HDR);
                half3 reflection = lerp(sky, environment, .45);
                half fresnel = .04 + .96 * pow(1 - saturate(dot(normal, view)), 5);
                half3 background = OceanBackground(-view);
                half3 deep = lerp(half3(.018, .11, .16), background, .16)
                           + sin(ripple) * detail * half3(.003, .012, .014);
                half3 color = lerp(deep, reflection, .22 + fresnel * .70);
                half3 light = normalize(_WorldSpaceLightPos0.xyz);
                half glint = pow(saturate(dot(normal, normalize(view + light))), lerp(36, 120, detail));
                color += glint * _LightColor0.rgb * lerp(1.5, .10, aerial);
                half4 output = half4(color, 1);
                UNITY_APPLY_FOG(input.fogCoord, output);
                // Match the skybox before the camera clips the surface, including from high jump views.
                float depth = -mul(UNITY_MATRIX_V, float4(input.world, 1)).z;
                float horizon = smoothstep(_ProjectionParams.z * .35, _ProjectionParams.z * .90, depth);
                output.rgb = lerp(output.rgb, background, horizon);
                return output;
            }
            ENDCG
        }
    }
}
