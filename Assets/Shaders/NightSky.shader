// Night sky: gradient, slow clouds, stars and a moon. Based on the sky of OstrovMonet.
Shader "Crystals/NightSky"
{
    Properties { _Top("Top", Color) = (.03,.05,.14,1) _Horizon("Horizon", Color) = (.10,.15,.28,1) _Cloud("Cloud", Color) = (.20,.27,.45,1) _Moon("Moon", Color) = (.95,.97,1,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Top, _Horizon, _Cloud, _Moon;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.pos = TransformObjectToHClip(p.xyz); o.dir = p.xyz; return o; }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + 1), f.x), f.y);
            }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir); float up = saturate(d.y);
                float3 c = lerp(_Horizon.rgb, _Top.rgb, pow(up, .5));
                // one star per cell of a grid wrapped around the sky
                float2 g = float2(atan2(d.x, d.z) * 22, d.y * 26), cell = floor(g);
                float2 at = float2(hash(cell), hash(cell + 17)) * .7 + .15;
                float spark = hash(cell + 41), far = length(frac(g) - at);
                float twinkle = .7 + .3 * sin(_Time.y * (1 + spark * 2) + spark * 40);
                c += step(.62, spark) * smoothstep(.09 * spark, 0, far) * twinkle * smoothstep(.03, .2, up);
                // moon with a soft halo, low over the trees
                float m = acos(clamp(dot(d, normalize(float3(-.35, .42, .83))), -1, 1));
                float3 moon = _Moon.rgb * (1 - .16 * smoothstep(.45, .7, noise(d.xy * 38)));
                c = lerp(c, moon, smoothstep(.062, .058, m)) + _Moon.rgb * .20 * exp(-m * 7);
                float2 p = d.xz / (up + .22) * 1.5 + _Time.y * .006;
                float n = noise(p) * .55 + noise(p * 2.3) * .3 + noise(p * 5) * .15;
                c = lerp(c, _Cloud.rgb, smoothstep(.52, .74, n) * smoothstep(.02, .18, up) * .55);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
