// Pos a 480x270 (REV_ARTE §b4, b5): gradacao continua pela paleta do clipe (OKLab, i1/i2/t, uGradeK) e depois
// 15 bits com o dither ordenado do PSX ancorado no pixel do RT. Usado pelo PSXFeature (Render Graph, Blitter).
Shader "Hidden/LevantaBoi/PSX Post"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "PSXPost"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _PSX_Pal[32];      // linear
            float4 _PSX_PalLab[32];   // OKLab
            float4 _PSX_PostParams;   // x gradeK, y ditherK, z n cores, w dither liga

            static const float PSX_DITHER[16] = { -4, 0, -3, 1, 2, -2, 3, -1, -3, 1, -4, 0, 3, -1, 2, -2 };

            float3 OKLab(float3 c)
            {
                float l = 0.4122214708 * c.r + 0.5363325363 * c.g + 0.0514459929 * c.b;
                float m = 0.2119034982 * c.r + 0.6806995451 * c.g + 0.1073969566 * c.b;
                float s = 0.0883024619 * c.r + 0.2817188376 * c.g + 0.6299787005 * c.b;
                l = pow(max(l, 0), 1.0 / 3.0); m = pow(max(m, 0), 1.0 / 3.0); s = pow(max(s, 0), 1.0 / 3.0);
                return float3(0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
                              1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
                              0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, i.texcoord);
                float3 c = src.rgb;
                bool exact = src.a < 0.5;   // cenario de cor exata (PSX Lit com _Unlit >= 0,5): sem gradacao, so o dither (protoF tinta 9)
                int n = (int)_PSX_PostParams.z;
                if (n > 1 && _PSX_PostParams.x > 0 && !exact)
                {
                    float3 lab = OKLab(c);
                    float d1 = 1e9, d2 = 1e9; int i1 = 0, i2 = 0;
                    for (int k = 0; k < 32; k++)
                    {
                        if (k >= n) break;
                        float3 e = lab - _PSX_PalLab[k].xyz; float d = dot(e, e);
                        if (d < d1) { d2 = d1; i2 = i1; d1 = d; i1 = k; } else if (d < d2) { d2 = d; i2 = k; }
                    }
                    float a = sqrt(d1), b = sqrt(d2);
                    float t = a / max(1e-5, a + b);
                    float3 graded = lerp(_PSX_Pal[i1].rgb, _PSX_Pal[i2].rgb, t);
                    c = lerp(c, graded, _PSX_PostParams.x);
                }
                if (_PSX_PostParams.w > 0.5)
                {
                    float3 s = LinearToSRGB(saturate(c));
                    uint2 p = uint2(i.positionCS.xy) & 3;
                    float d = PSX_DITHER[p.y * 4 + p.x] * _PSX_PostParams.y;
                    float3 c8 = clamp(floor(s * 255.0 + d), 0.0, 255.0);
                    s = floor(c8 / 8.0) * 8.0 / 255.0;
                    c = SRGBToLinear(s);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
