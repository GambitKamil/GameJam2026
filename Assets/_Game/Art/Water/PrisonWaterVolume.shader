// The body of water seen from the side camera: a murky tint that thickens with depth, with drifting light bands
// (caustics) near the surface. Drawn on the front face of the water box, in front of whatever is under the water.
Shader "GameJam/PrisonWaterVolume"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.03, 0.07, 0.09, 1)
        _DeepTint ("Deep Tint", Color) = (0.005, 0.015, 0.02, 1)
        _Caustic ("Caustic Color", Color) = (0.25, 0.38, 0.42, 1)
        _TopAlpha ("Opacity At Surface", Range(0, 1)) = 0.35
        _BottomAlpha ("Opacity At Depth", Range(0, 1)) = 0.85
        _Depth ("Depth Of Fade (m)", Float) = 3
        _Level ("Surface Height (world)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Tint, _DeepTint, _Caustic;
            float _TopAlpha, _BottomAlpha, _Depth, _Level;

            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; UNITY_FOG_COORDS(1) };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float d = saturate((_Level - i.world.y) / max(0.1, _Depth));
                float t = _Time.y;
                // two crossing sine fields make slow wobbling light bands under the surface
                float c = sin(i.world.x * 3.1 + t * 0.9 + sin(i.world.y * 4.0 + t * 0.6) * 1.3);
                c *= sin(i.world.x * 1.7 - t * 0.7 + sin(i.world.y * 2.3 - t * 0.4));
                c = pow(saturate(c), 3) * (1 - d) * (1 - d);
                float3 col = lerp(_Tint.rgb, _DeepTint.rgb, d) + _Caustic.rgb * c * 0.6;
                fixed4 o = fixed4(col, lerp(_TopAlpha, _BottomAlpha, d));
                UNITY_APPLY_FOG(i.fogCoord, o);
                return o;
            }
            ENDCG
        }
    }
}
