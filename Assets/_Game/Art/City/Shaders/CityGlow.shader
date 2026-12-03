// Additive light in the air and on wet ground: lamp cones, searchlight beams, light pools, puddle glints,
// rain streaks. Soft edges come from the texture; vertex colour tints and fades each card, and the
// fog fades it out with distance like everything else. Cheap: one texture read, no lighting.
Shader "Game/City Glow"
{
    Properties
    {
        _MainTex ("Shape", 2D) = "white" {}
        [HDR] _Color ("Colour", Color) = (1,1,1,1)
        _EdgeFade ("Fade where seen edge-on", Range(0,4)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off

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
            half4 _Color;
            half _EdgeFade;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                if (_EdgeFade > 0)
                {
                    float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                    float3 n = normalize(UnityObjectToWorldNormal(v.normal));
                    float3 view = normalize(_WorldSpaceCameraPos - worldPos);
                    o.color.a *= pow(saturate(abs(dot(n, view))), _EdgeFade);
                }
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 shape = tex2D(_MainTex, i.uv);
                half3 c = shape.rgb * shape.a * _Color.rgb * i.color.rgb * i.color.a;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0,0,0,0));
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
