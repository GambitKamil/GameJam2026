// Unlit, fogged, vertex-tinted: the far city (window-grid towers, sky backdrop, silhouettes) that only
// needs to read as shape and light through the haze. _FogScale < 1 lets the far skyline keep a little
// shape inside thick fog; _Scroll pans the texture (screens, drifting smoke cards).
Shader "Game/City Unlit"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HDR] _Emission ("Emission (texture × colour)", Color) = (0,0,0,1)
        _EmissionMap ("Emission map", 2D) = "black" {}
        _FogScale ("Fog amount", Range(0,1)) = 1
        _Scroll ("Scroll (xy) of the main map", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _EmissionMap;
            float4 _EmissionMap_ST;
            fixed4 _Color;
            half4 _Emission;
            half _FogScale;
            float4 _Scroll;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv.xy = TRANSFORM_TEX(v.uv, _MainTex) + _Scroll.xy * _Time.y;
                o.uv.zw = TRANSFORM_TEX(v.uv, _EmissionMap);
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                o.fogCoord.x = lerp(1, o.fogCoord.x, _FogScale);
                #endif
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv.xy) * _Color * i.color;
                c.rgb += tex2D(_EmissionMap, i.uv.zw).rgb * _Emission.rgb * i.color.rgb;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
