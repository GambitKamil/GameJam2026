// The flat top of the flood: dark, oily and moving, with glints of the floodlights below and a
// silvery underside when seen from under water.
Shader "Game Jam/Sewer Water Surface"
{
    Properties
    {
        _Color ("Water", Color) = (.012,.03,.035,.9)
        _Glint ("Glint", Color) = (.55,.72,.78,1)
        _Under ("Underside", Color) = (.2,.36,.4,.75)
        _Scale ("Ripple scale", Float) = 0.85
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color, _Glint, _Under;
            float _Scale;

            struct Vertex { float4 pos : POSITION; };
            struct Fragment { float4 pos : SV_Position; float3 world : TEXCOORD0; UNITY_FOG_COORDS(1) };

            Fragment vert(Vertex input)
            {
                Fragment o;
                o.pos = UnityObjectToClipPos(input.pos);
                o.world = mul(unity_ObjectToWorld, input.pos).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            // Irregular, drifting ripples: two layers of value noise moving against each other.
            float waves(float2 p, float t)
            {
                float a = noise(p * 1.3 + float2(t * .35, t * .21));
                float b = noise(p * 2.9 - float2(t * .27, -t * .4) + 7.3);
                float c = noise(p * 6.1 + float2(-t * .5, t * .33) + 3.1);
                return a * .55 + b * .3 + c * .15 - .5;
            }

            fixed4 frag(Fragment i, fixed facing : VFACE) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.world.xz * _Scale;
                float h = waves(p, t);
                float hx = waves(p + float2(.04, 0), t) - h;
                float hz = waves(p + float2(0, .04), t) - h;
                float3 n = normalize(float3(-hx * 9, 1, -hz * 9));
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float fres = pow(1 - saturate(abs(dot(n, view))), 3);
                float glint = pow(saturate(dot(reflect(-view, n), normalize(float3(.2, .3, -1)))), 24);
                fixed4 col;
                if (facing > 0)
                {
                    col = _Color;
                    float streak = .5 + .5 * sin(i.world.x * .9 + h * 1.5 + t * .4);
                    col.rgb += _Glint.rgb * (glint * .35 * streak + fres * .18) + _Glint.rgb * .025 * saturate(h);
                    col.a = saturate(_Color.a + fres * .1);
                }
                else
                {
                    col = _Under;
                    col.rgb *= .7 + .6 * saturate(h * .5 + .5);
                    col.rgb += _Glint.rgb * glint * .4;
                }
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
