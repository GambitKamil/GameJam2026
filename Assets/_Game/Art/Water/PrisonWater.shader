// Night-prison water surface (Built-in RP, no textures).
// Motion: three travelling swells in the vertices + procedural ripples in the pixels.
// Splash rings: up to 4 expanding ripples fed by WaterSurface (_Ripples: xy = world XZ, z = start time, w = strength).
Shader "GameJam/PrisonWater"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.015, 0.035, 0.045, 1)
        _ShallowColor ("Shallow Color", Color) = (0.06, 0.11, 0.13, 1)
        _FoamColor ("Foam Color", Color) = (0.55, 0.62, 0.66, 1)
        _Alpha ("Opacity", Range(0, 1)) = 0.88
        _WaveAmp ("Swell Height", Float) = 0.035
        _WaveLength ("Swell Length", Float) = 2.4
        _WaveSpeed ("Swell Speed", Float) = 0.6
        _DetailScale ("Ripple Detail Scale", Float) = 2.2
        _DetailStrength ("Ripple Detail Strength", Range(0, 1)) = 0.35
        _RingSpeed ("Splash Ring Speed", Float) = 1.6
        _RingHeight ("Splash Ring Height", Float) = 0.09
        _Gloss ("Gloss", Range(8, 512)) = 160
        _Specular ("Specular", Range(0, 4)) = 1.4
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 4
        _EdgeFoam ("Edge Foam Distance", Float) = 0.35
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        LOD 200

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            fixed4 _DeepColor, _ShallowColor, _FoamColor;
            float _Alpha, _WaveAmp, _WaveLength, _WaveSpeed, _DetailScale, _DetailStrength;
            float _RingSpeed, _RingHeight, _Gloss, _Specular, _FresnelPower, _EdgeFoam;
            float4 _Ripples[4];
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct appdata { float4 vertex : POSITION; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 screen : TEXCOORD2;
                float crest : TEXCOORD3;
                UNITY_FOG_COORDS(4)
            };

            float Swell(float2 p, float t)
            {
                float k = 6.2831 / max(0.1, _WaveLength);
                float h = sin(dot(p, float2(1.0, 0.25)) * k + t * _WaveSpeed * 2.1);
                h += 0.6 * sin(dot(p, float2(-0.4, 1.0)) * k * 1.7 + t * _WaveSpeed * 2.9);
                h += 0.3 * sin(dot(p, float2(0.8, -0.7)) * k * 3.1 + t * _WaveSpeed * 4.3);
                return h * _WaveAmp;
            }

            // Expanding rings from splashes: a crest travelling out, fading with age and distance.
            float Rings(float2 p, float t, out float front)
            {
                float h = 0; front = 0;
                for (int i = 0; i < 4; i++)
                {
                    float4 r = _Ripples[i];
                    float age = t - r.z;
                    if (r.w <= 0 || age < 0 || age > 4) continue;
                    float d = distance(p, r.xy);
                    float radius = age * _RingSpeed;
                    float x = d - radius;
                    float fade = r.w * exp(-age * 1.1) / (1 + d * 1.5);
                    float wave = sin(x * 14.0) * exp(-x * x * 6.0);
                    h += wave * fade * _RingHeight;
                    front += exp(-x * x * 40.0) * fade;
                }
                return h;
            }

            float Height(float2 p, float t, out float front)
            {
                return Swell(p, t) + Rings(p, t, front);
            }

            v2f vert (appdata v)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, v.vertex).xyz;
                float t = _Time.y;
                float front, f1, f2;
                float h = Height(w.xz, t, front);
                const float e = 0.05;
                float hx = Height(w.xz + float2(e, 0), t, f1);
                float hz = Height(w.xz + float2(0, e), t, f2);
                w.y += h;
                o.world = w;
                o.normal = normalize(float3(-(hx - h) / e, 1, -(hz - h) / e));
                o.crest = saturate(h / max(0.001, _WaveAmp * 1.6)) * 0.5 + saturate(front);
                o.pos = UnityWorldToClipPos(float4(w, 1));
                o.screen = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screen.z);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }
            float Detail(float2 p, float t)
            {
                return Noise(p * _DetailScale + float2(t * 0.35, t * 0.21)) * 0.6 +
                       Noise(p * _DetailScale * 2.3 - float2(t * 0.27, -t * 0.4)) * 0.4;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y;
                // fine moving ripples bend the normal (pixel-level water motion)
                const float e = 0.03;
                float d0 = Detail(i.world.xz, t);
                float dx = Detail(i.world.xz + float2(e, 0), t) - d0;
                float dz = Detail(i.world.xz + float2(0, e), t) - d0;
                float3 n = normalize(i.normal + float3(-dx, 0, -dz) * (_DetailStrength / e) * 0.08);

                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float3 light = normalize(_WorldSpaceLightPos0.xyz);
                float fresnel = pow(1 - saturate(dot(n, view)), _FresnelPower);

                // the scene's reflection probe / sky, darkened: lamps glint, the rest stays black
                float3 refl = reflect(-view, n);
                half3 env = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, refl), unity_SpecCube0_HDR);

                float3 col = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(d0 * 0.6 + n.y * 0.2));
                col = lerp(col, env * 0.6, fresnel * 0.7);
                float3 h = normalize(light + view);
                col += _LightColor0.rgb * pow(saturate(dot(n, h)), _Gloss) * _Specular;

                // foam: crests, splash ring fronts and where the surface meets walls / bodies
                float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float edge = 1 - saturate((sceneDepth - i.screen.z) / max(0.01, _EdgeFoam));
                if (sceneDepth <= 0 || sceneDepth > 1000) edge = 0;
                float foam = saturate(i.crest * 0.8 + edge) * smoothstep(0.45, 0.75, Detail(i.world.xz * 2.7, t * 1.6));
                col = lerp(col, _FoamColor.rgb, foam * 0.8);

                float alpha = saturate(_Alpha + fresnel * 0.1 + foam * 0.3);
                fixed4 c = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
