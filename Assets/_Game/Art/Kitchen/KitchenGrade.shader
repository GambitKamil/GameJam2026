Shader "Hidden/Game Jam/Kitchen Grade"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Warmth;   // 0 = cold blue-grey prison grade, 1 = warm kitchen grade
            float _Underwater;   // 0..1 head under water: wobble, teal, murk
            float _Suffocation;  // 0..1 running out of air: the edges close in
            float _CellDesaturation; // Cell camera: bleached shadows, preserve the red aim dot

            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                if (_Underwater > 0.001)
                {
                    float t = _Time.y;
                    uv += _Underwater * float2(sin(uv.y * 14.0 + t * 1.3) * 0.0007 + sin(uv.y * 6.0 - t * 0.9) * 0.0005,
                                               cos(uv.x * 11.0 + t * 1.1) * 0.0006);
                }
                float3 source = tex2D(_MainTex, uv).rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    source = LinearToGammaSpace(source);
                #endif
                float luma = Luminance(source);
                float preserveWarmLights = smoothstep(.17, .54, luma) * saturate((source.r - source.b) * 3.8);
                float3 baseTint = lerp(float3(.88, .97, 1.10), float3(1.08, .98, .82), _Warmth);
                float3 tint = lerp(baseTint, float3(1.035, .985, .93), preserveWarmLights * (1 - _Warmth));
                float3 graded = lerp(luma.xxx, source, .70 + preserveWarmLights * .24) * tint;
                float3 contrasted = graded * (0.83 + 0.30 * smoothstep(.07, .48, luma));
                float2 edge = (input.uv - float2(.5, .46)) * float2(1.12, 1.0);
                contrasted *= 1.0 - .24 * smoothstep(.30, .69, length(edge));
                if (_CellDesaturation > 0.001)
                {
                    float signalRed = smoothstep(.28, .65, source.r - max(source.g,source.b))
                        * (1.0 - smoothstep(.09, .20, source.g));
                    float exposure = luma * (0.77 + 0.50 * smoothstep(.09,.63,luma));
                    float3 silver = exposure * float3(.96, 1.00, 1.045);
                    silver = lerp(silver, exposure * float3(1.04, 1.015, .95), preserveWarmLights * .38);
                    silver = lerp(silver, source, .10 + signalRed * .90);
                    silver *= 1.0 - .26 * smoothstep(.33, .67, length(edge));
                    contrasted = lerp(contrasted, silver, _CellDesaturation);
                }
                // Under water: absorb red, lift a little teal murk, soften the contrast.
                float3 murk = float3(.035, .085, .095);
                float3 wet = contrasted * float3(.62, .93, 1.02) * (1.0 - .18 * smoothstep(.2, .75, length(edge))) + murk * (1.0 - luma);
                contrasted = lerp(contrasted, wet, _Underwater);
                // Out of air: dark pulsing tunnel vision and draining colour.
                float pulse = .85 + .15 * sin(_Time.y * lerp(6.0, 11.0, _Suffocation));
                float tunnel = smoothstep(lerp(.75, .18, _Suffocation * pulse), .72, length(edge));
                contrasted = lerp(contrasted, Luminance(contrasted).xxx * float3(.8, .82, .86), _Suffocation * .55);
                contrasted *= 1.0 - tunnel * _Suffocation * .92;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    contrasted = GammaToLinearSpace(contrasted);
                #endif
                return fixed4(contrasted, 1);
            }
            ENDCG
        }
    }
}
