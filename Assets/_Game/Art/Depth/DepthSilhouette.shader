// Flat silhouettes for the far and middle background layers. Unity fog would swallow them
// (the corridor fog ends ~14 m out), so the shader does its own haze: it blends the colour
// toward _HazeColor with distance from the camera and towards the ground (ground fog).
Shader "Game Jam/Depth Silhouette"
{
    Properties
    {
        _Color ("Silhouette", Color) = (0.12, 0.14, 0.15, 1)
        _HazeColor ("Haze", Color) = (0.36, 0.41, 0.43, 1)
        _HazeNear ("Haze from (m)", Float) = 10
        _HazeFar ("Full haze at (m)", Float) = 120
        _HazeMax ("Max haze", Range(0, 1)) = 0.85
        _GroundFogTop ("Ground fog top (world Y)", Float) = 1.5
        _GroundFogBottom ("Ground fog bottom (world Y)", Float) = -2
        _GroundFog ("Ground fog strength", Range(0, 1)) = 0.6
        _WindowColor ("Window glow", Color) = (0, 0, 0, 0)
        _WindowGrid ("Window grid (x, y cells per metre)", Vector) = (0, 0, 0, 0)
        _WindowFill ("Lit windows share", Range(0, 1)) = 0.12
        _PaneSize ("Pane size in its cell", Vector) = (0.4, 0.5, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color, _HazeColor, _WindowColor;
            float _HazeNear, _HazeFar, _HazeMax, _GroundFogTop, _GroundFogBottom, _GroundFog;
            float4 _WindowGrid;
            float _WindowFill;
            float4 _PaneSize;

            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float hash (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 col = _Color.rgb;
                // Sparse lit windows on far blocks: a grid of small cells, a few of them on.
                if (_WindowGrid.x > 0)
                {
                    float2 cell = float2(i.world.x * _WindowGrid.x, i.world.y * _WindowGrid.y);
                    float2 f = frac(cell);
                    float2 h = _PaneSize.xy * 0.5;
                    float inside = step(0.5 - h.x, f.x) * step(f.x, 0.5 + h.x) * step(0.5 - h.y, f.y) * step(f.y, 0.5 + h.y);
                    float on = step(1 - _WindowFill, hash(floor(cell) + floor(i.world.z)));
                    col = lerp(col, _WindowColor.rgb, inside * on * _WindowColor.a);
                }
                float d = distance(_WorldSpaceCameraPos.xyz, i.world);
                float haze = saturate((d - _HazeNear) / max(1, _HazeFar - _HazeNear)) * _HazeMax;
                float ground = saturate((_GroundFogTop - i.world.y) / max(0.01, _GroundFogTop - _GroundFogBottom)) * _GroundFog;
                haze = saturate(haze + ground * (1 - haze));
                return fixed4(lerp(col, _HazeColor.rgb, haze), 1);
            }
            ENDCG
        }
    }
}
