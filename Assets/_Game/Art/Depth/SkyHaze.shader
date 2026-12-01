// The backdrop behind everything: a soft vertical gradient of lit haze, brighter low down
// (light scattered in the fog over the yard), darker towards the top of the frame.
Shader "Game Jam/Sky Haze"
{
    Properties
    {
        _Low ("Low", Color) = (0.40, 0.45, 0.48, 1)
        _High ("High", Color) = (0.10, 0.12, 0.13, 1)
        _LowY ("Low at world Y", Float) = 0
        _HighY ("High at world Y", Float) = 40
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+1" }
        Pass
        {
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Low, _High; float _LowY, _HighY;
            struct v2f { float4 pos : SV_POSITION; float y : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.y = mul(unity_ObjectToWorld, v.vertex).y; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float t = saturate((i.y - _LowY) / max(0.01, _HighY - _LowY));
                return fixed4(lerp(_Low.rgb, _High.rgb, smoothstep(0, 1, t)), 1);
            }
            ENDCG
        }
    }
}
