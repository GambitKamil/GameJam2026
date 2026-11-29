// Soft procedural sprite for the splash particles: a droplet/mist disc or a foam ring. No textures needed.
Shader "GameJam/WaterSplashParticle"
{
    Properties
    {
        [Toggle] _Ring ("Ring Shape", Float) = 0
        _Softness ("Softness", Range(0.01, 1)) = 0.5
        _Brightness ("Brightness", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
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

            float _Ring, _Softness, _Brightness;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_FOG_COORDS(1) };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv * 2 - 1;
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float r = length(i.uv);
                float a;
                if (_Ring > 0.5)
                {
                    float band = abs(r - 0.78);
                    a = saturate(1 - band / (0.08 + 0.2 * _Softness)) * step(r, 1);
                    a *= 0.6 + 0.4 * sin(atan2(i.uv.y, i.uv.x) * 9) * 0.5 + 0.2;
                }
                else
                {
                    a = saturate((1 - r) / max(0.01, _Softness));
                }
                fixed4 c = i.color;
                c.rgb *= _Brightness;
                c.a *= a;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
