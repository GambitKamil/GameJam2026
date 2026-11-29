// Front cross-section of the flooded sewer. Drawn just in front of the swimming lane from the floor up
// to the water level (_SewerWaterLevel, set by WaterController): everything behind it is refracted,
// tinted teal, darkened with depth and lifted by light scattered in the murk. A bright meniscus marks
// the surface line.
Shader "Game Jam/Sewer Water Volume"
{
    Properties
    {
        _Shallow ("Shallow tint", Color) = (.72,.93,.98,1)
        _Deep ("Deep tint", Color) = (.26,.45,.5,1)
        _Scatter ("Scattered light", Color) = (.012,.04,.045,1)
        _Line ("Surface line", Color) = (.55,.75,.8,1)
        _DepthRange ("Depth to darkest (m)", Float) = 8
        _Refraction ("Refraction", Range(0,0.02)) = .0009
    }
    SubShader
    {
        Tags { "Queue"="Transparent+60" "RenderType"="Transparent" "IgnoreProjector"="True" }
        GrabPass { "_SewerGrab" }
        Pass
        {
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _SewerGrab;
            float _SewerWaterLevel;
            fixed4 _Shallow, _Deep, _Scatter, _Line;
            float _DepthRange, _Refraction;

            struct Vertex { float4 pos : POSITION; };
            struct Fragment { float4 pos : SV_Position; float4 grab : TEXCOORD0; float3 world : TEXCOORD1; };

            Fragment vert(Vertex input)
            {
                Fragment o;
                o.pos = UnityObjectToClipPos(input.pos);
                o.grab = ComputeGrabScreenPos(o.pos);
                o.world = mul(unity_ObjectToWorld, input.pos).xyz;
                return o;
            }

            fixed4 frag(Fragment i) : SV_Target
            {
                float below = _SewerWaterLevel - i.world.y;
                clip(below);
                float t = _Time.y;
                float2 wobble = float2(
                    sin(i.world.y * 2.1 + t * 0.9 + i.world.x * 0.7) + 0.35 * sin(i.world.y * 5.0 - t * 1.4),
                    cos(i.world.x * 1.9 + t * 0.8) + 0.35 * sin(i.world.x * 4.0 + i.world.y * 1.5 + t * 1.1));
                float near = saturate(below / 0.4);
                float4 uv = i.grab;
                uv.xy += wobble * _Refraction * near * uv.w;
                float3 scene = tex2Dproj(_SewerGrab, uv).rgb;
                float depth = saturate(below / _DepthRange);
                float3 tint = lerp(_Shallow.rgb, _Deep.rgb, depth);
                float3 col = scene * tint + _Scatter.rgb * (1.2 - depth * .7);
                // Bright meniscus and a soft band of light just under the surface.
                float line1 = 1 - smoothstep(0, .03, below);
                float band = (1 - smoothstep(0, .45, below)) * (.5 + .5 * sin(i.world.x * 3.0 + t * 1.4));
                col += _Line.rgb * (line1 * .9 + band * .06);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
