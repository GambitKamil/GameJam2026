// The city's one lit surface: matte Concrete & Fog forms. The generated meshes carry a per-part tint in
// the vertex colour (rgb) and a grime/occlusion factor (a: 1 = clean, 0 = grimy), so a single material
// covers every building with variety and tonal dirt from the ground up (no noisy photo textures).
// Smoothness comes from the detail map's alpha (wet patches, puddles) scaled by _Glossiness; rain makes
// everything that faces the sky a little wetter. Emission is multiplied by the vertex colour so lit
// windows, signs and lamps differ in warmth and brightness inside one draw call.
Shader "Game/City Surface"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Detail (rgb), wetness (a)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.25
        _Metallic ("Metallic", Range(0,1)) = 0
        _GrimeColor ("Grime colour", Color) = (0.05,0.055,0.06,1)
        _GrimeStrength ("Grime strength", Range(0,1)) = 0.6
        _SkyWet ("Wetness of upward faces", Range(0,1)) = 0.35
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0
        #pragma multi_compile_instancing

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        fixed4 _GrimeColor;
        half _GrimeStrength;
        half _SkyWet;
        half4 _EmissionColor;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float upward;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.upward = saturate(UnityObjectToWorldNormal(v.normal).y);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 detail = tex2D(_MainTex, IN.uv_MainTex);
            fixed3 albedo = _Color.rgb * detail.rgb * IN.color.rgb;
            half grime = (1 - IN.color.a) * _GrimeStrength;
            albedo = lerp(albedo, _GrimeColor.rgb, grime);
            o.Albedo = albedo;
            half wet = saturate(detail.a + IN.upward * _SkyWet);
            o.Smoothness = saturate(_Glossiness * (0.45 + wet));
            o.Metallic = _Metallic;
            o.Emission = _EmissionColor.rgb * IN.color.rgb;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
