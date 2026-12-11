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
            float4 _PSX_PostParams2;  // x saturacao do cenario exato + ceu (paridade com o protoF PSX, que chega mais pastel)
            float4 _PSX_PalB[32];     // paleta do clipe anterior (linear) durante o blend
            float4 _PSX_PalLabB[32];
            float4 _PSX_Wipe;         // x progresso 0..1 (1 = so a nova), y n cores da anterior
            static const float BAYER4[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float4 _PSX_EnvTint;      // tinta do clipe no cenario de cor exata e no ceu (fim de tarde da abertura); branco = nada
            float4 _PSX_Flash;        // rgb linear, a opacidade (flash de corte: <= 0,35, 2 quadros, so no miolo; REV_UX 19)
            float4 _PSX_Feel;         // JUICE (global): x dessatura 0..0,6 (erro), y vinheta de borda 0..0,5, z mistura da tinta de borda 0..0,25; 0 = nada
            float4 _PSX_FeelTint;     // rgb linear da tinta de borda
            float4 _PSX_Rewind;       // JUICE rebobinar VHS (global): x quantidade 0..1 (0 = nada), y tempo (s), z rasgo horizontal em px (<= 6), w escurecer linhas 0..0,5
            float4 _PSX_Tension;      // Rodada 5 (global): xy centro do Tonho (viewport, y de baixo), z raio (fracao da altura), w forca 0..1 (0 = nada)
            float4 _PSX_Tension2;     // xy centro do alvo, z raio do alvo; fora dos dois circulos o mundo perde cor e escurece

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
                float2 suv = i.texcoord;
                float rwK = saturate(_PSX_Rewind.x);
                if (rwK > 0 && _PSX_Rewind.z > 0)
                {   // rasgo de tracking: 3 faixas de 6 px que rolam para cima, deslocadas em px inteiros (PSX)
                    float H = _ScreenParams.y, y = i.positionCS.y, tear = round(min(_PSX_Rewind.z, 6.0) * rwK);
                    [unroll] for (int b = 0; b < 3; b++)
                    {
                        float yc = frac(_PSX_Rewind.y * 0.9 + b * 0.37) * H;
                        if (abs(y - yc) < 3.0) suv.x += (b == 1 ? -tear : tear) / _ScreenParams.x;
                    }
                }
                float4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, suv);
                float3 c = src.rgb;
                bool exact = src.a < 0.5;   // cenario de cor exata (PSX Lit com _Unlit >= 0,5): sem gradacao, so o dither (protoF tinta 9)
                bool keyUI = src.a > 0.15 && src.a < 0.45;   // tecla 3D da tensao (PSX FX _Exact 2): cor exata e fora do escurecer/dessaturar
                int n = (int)_PSX_PostParams.z;
                // REV_ARTE #21: troca de paleta do clipe em dissolve ordenado (Bayer 4x4 no pixel do RT), como o wipe do protoF
                uint2 bp = uint2(i.positionCS.xy) & 3;
                bool useB = (BAYER4[bp.y * 4 + bp.x] + 0.5) / 16.0 >= _PSX_Wipe.x;
                if (useB) n = (int)_PSX_Wipe.y;
                if (n > 1 && _PSX_PostParams.x > 0 && !exact)
                {
                    float3 lab = OKLab(c);
                    float d1 = 1e9, d2 = 1e9; int i1 = 0, i2 = 0;
                    for (int k = 0; k < 32; k++)
                    {
                        if (k >= n) break;
                        float3 e = lab - (useB ? _PSX_PalLabB[k].xyz : _PSX_PalLab[k].xyz); float d = dot(e, e);
                        if (d < d1) { d2 = d1; i2 = i1; d1 = d; i1 = k; } else if (d < d2) { d2 = d; i2 = k; }
                    }
                    float a = sqrt(d1), b = sqrt(d2);
                    float t = a / max(1e-5, a + b);
                    float3 graded = useB ? lerp(_PSX_PalB[i1].rgb, _PSX_PalB[i2].rgb, t) : lerp(_PSX_Pal[i1].rgb, _PSX_Pal[i2].rgb, t);
                    c = lerp(c, graded, _PSX_PostParams.x);
                }
                if (exact && _PSX_PostParams2.y < 0.5 && dot(_PSX_EnvTint.rgb, 1) > 0.01) c *= _PSX_EnvTint.rgb;
                if (exact && _PSX_PostParams2.x < 0.999 && _PSX_PostParams2.y < 0.5)
                {
                    float3 s0 = LinearToSRGB(saturate(c));
                    float l0 = dot(s0, float3(0.299, 0.587, 0.114));
                    c = SRGBToLinear(lerp(l0.xxx, s0, _PSX_PostParams2.x));
                }
                if (_PSX_Tension.w > 0 && !keyUI)
                {   // Rodada 5: o mundo perde cor e escurece fora do Tonho e do alvo (tetos: 80% de cinza, 45% mais escuro)
                    float2 asp = float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                    float d1 = length((i.texcoord - _PSX_Tension.xy) * asp) / max(1e-3, _PSX_Tension.z);
                    float d2 = length((i.texcoord - _PSX_Tension2.xy) * asp) / max(1e-3, _PSX_Tension2.z);
                    float k = min(_PSX_Tension.w, 1.0) * smoothstep(0.8, 1.4, min(d1, d2));
                    float3 s0 = LinearToSRGB(saturate(c));
                    float l0 = dot(s0, float3(0.299, 0.587, 0.114));
                    c = SRGBToLinear(lerp(s0, l0.xxx, 0.8 * k) * (1.0 - 0.45 * k));
                }
                if (dot(_PSX_Feel.xyz, 1) > 0 && !keyUI)
                {   // JUICE: tetos de seguranca aqui no shader, nao so no driver
                    float3 s0 = LinearToSRGB(saturate(c));
                    float l0 = dot(s0, float3(0.299, 0.587, 0.114));
                    c = SRGBToLinear(lerp(s0, l0.xxx, min(_PSX_Feel.x, 0.6)));
                    float2 q = (i.texcoord - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                    float e = smoothstep(0.55, 0.95, length(q));
                    c *= 1.0 - e * min(_PSX_Feel.y, 0.5);
                    c = lerp(c, _PSX_FeelTint.rgb, e * min(_PSX_Feel.z, 0.25));
                }
                if (rwK > 0 && (uint(i.positionCS.y) & 1u)) c *= 1.0 - min(_PSX_Rewind.w, 0.5) * rwK;   // linhas de varredura (linha impar do RT)
                if (_PSX_Flash.a > 0)
                {   // depois da gradacao (o creme nao vira lilas na paleta da noite); mascara radial: cobre < 60% do quadro
                    float2 q = (i.texcoord - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1.0);
                    c = lerp(c, _PSX_Flash.rgb, _PSX_Flash.a * (1.0 - smoothstep(0.3, 0.55, length(q))));
                }
                if (_PSX_PostParams.w > 0.5)
                {
                    float3 s = LinearToSRGB(saturate(c));
                    uint2 p = uint2(i.positionCS.xy) & 3;
                    float d = PSX_DITHER[p.y * 4 + p.x] * _PSX_PostParams.y * (1.0 - _PSX_PostParams2.y);   // quadro do sol: chapado, sem dither
                    float3 c8 = clamp(floor(s * 255.0 + d), 0.0, 255.0);
                    s = floor(c8 / 8.0) * 8.0 / 255.0;
                    c = SRGBToLinear(s);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
        // REV_ARTE d/#16: quadro "CORTOU O SOL!" (antes do pos): toda geometria em silhueta _PSX_SunSil, o ceu dentro do disco
        // (centro/raio em _PSX_Sun.xyz, raio em fracao da altura) em _PSX_SunDisc e borda de ouro onde a profundidade salta
        // (silhueta perto da camera contra o fundo). Alfa 0 = cor exata (o pos pula a gradacao).
        Pass
        {
            Name "PSXSunFrame"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragSun
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X_FLOAT(_PSX_SunDepth);
            float4 _PSX_SunDepthTexel;   // xy 1/tamanho, zw tamanho
            float4 _PSX_Sun;             // xy centro (uv), z raio (fracao da altura), w liga
            float4 _PSX_Sun2;            // x profundidade do Tonho (u): o que fica 4 u atras dele vira sol (sem ceu no quadro, ex. roda)
            float4 _PSX_SunSil, _PSX_SunDisc, _PSX_SunRim;   // linear

            float RawD(float2 uv) { return SAMPLE_TEXTURE2D_X(_PSX_SunDepth, sampler_PointClamp, uv).r; }
            bool IsFar(float raw)
            {
            #if UNITY_REVERSED_Z
                return raw <= 1e-6;
            #else
                return raw >= 0.999999;
            #endif
            }

            half4 FragSun(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float raw = RawD(uv);
                bool far = IsFar(raw);
                float z = far ? 1e6 : LinearEyeDepth(raw, _ZBufferParams);
                float2 sd = (uv - _PSX_Sun.xy) * float2(_PSX_SunDepthTexel.z / _PSX_SunDepthTexel.w, 1.0);
                if ((far || z > 350.0 || z > _PSX_Sun2.x + 4.0) && length(sd) < _PSX_Sun.z) return half4(_PSX_SunDisc.rgb, 0);
                float3 c = _PSX_SunSil.rgb;
                if (!far && z < 18.0)   // so o primeiro plano (elenco); o chao em angulo raso salta ~0,46 u/px a 18 u
                {
                    float2 o[4] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1) };
                    float thr = 0.16 + z * 0.004;
                    float zs[4]; bool edge = false;
                    [unroll] for (int k = 0; k < 4; k++)
                    {
                        float rn = RawD(uv + o[k] * _PSX_SunDepthTexel.xy);
                        zs[k] = IsFar(rn) ? 1e6 : LinearEyeDepth(rn, _ZBufferParams);
                        if (zs[k] - z > max(thr, 0.5)) edge = true;
                    }
                    // chao em angulo raso (a linha do horizonte): a profundidade corre na vertical; elenco e fachadas sao quase planos de frente
                    float gv = min(zs[2] < 1e5 ? abs(zs[2] - z) : 1e6, zs[3] < 1e5 ? abs(zs[3] - z) : 1e6);
                    bool grazing = gv < 1e5 && gv > 0.006 * z + 0.02;
                    if (edge && !grazing) c = _PSX_SunRim.rgb;
                }
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
