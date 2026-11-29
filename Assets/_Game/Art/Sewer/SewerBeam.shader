// Volumetric beam of an underwater floodlight: a camera-facing cone quad, source at uv.y = 1.
// Noisy shafts drift through it and it fades out where it reaches the water surface.
Shader "Game Jam/Sewer Beam"
{
    Properties
    {
        _Color ("Tint", Color) = (.75,.85,.9,.2)
        _Spread ("Cone spread", Range(.1,1)) = .8
        _Shafts ("Shaft contrast", Range(0,1)) = .55
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Spread, _Shafts;
            float _SewerWaterLevel;

            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Fragment { float4 pos : SV_Position; float2 uv : TEXCOORD0; float worldY : TEXCOORD1; };

            Fragment vert(Vertex input)
            {
                Fragment o;
                o.pos = UnityObjectToClipPos(input.pos);
                o.uv = input.uv;
                o.worldY = mul(unity_ObjectToWorld, input.pos).y;
                return o;
            }

            fixed4 frag(Fragment i) : SV_Target
            {
                float t = 1 - i.uv.y;
                float width = lerp(.09, .5, saturate(t * _Spread * 1.4));
                float x = (i.uv.x - .5) / width;
                float cone = 1 - smoothstep(.0, 1, abs(x));
                cone = cone * (.55 + .45 * cone);
                float fade = smoothstep(0, .05, t) * (1 - smoothstep(.35, 1, t));
                float time = _Time.y;
                float shafts = .55 + .25 * sin(x * 7.0 + time * .35) + .2 * sin(x * 17.0 - time * .6 + t * 3.0)
                             + .15 * sin(x * 31.0 + time * .9);
                shafts = lerp(1, saturate(shafts), _Shafts);
                float hot = 1 + 2.5 * (1 - smoothstep(0, .12, t)) * (1 - smoothstep(0, .5, abs(x)));
                float underwater = smoothstep(0, .35, _SewerWaterLevel - i.worldY);
                return fixed4(_Color.rgb, cone * fade * shafts * hot * underwater * _Color.a);
            }
            ENDCG
        }
    }
}
