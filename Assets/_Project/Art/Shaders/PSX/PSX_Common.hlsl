// LEVANTA, BOI! — nucleo do look PSX (REV_ARTE §b2, b3, b6, b7). Valores identicos ao modo ?psx=1 do HTML.
// Luz e nevoa vem de globais escritos pelo ClipLookDriver (paleta/luz por clipe), nao das luzes do URP.
#ifndef LB_PSX_COMMON
#define LB_PSX_COMMON

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half _SnapK, _Affine, _Unlit, _Emission, _FogK, _Outline, _Cutoff, _RimK, _GoldFloor, _CrowdK;
    // padroes pintados (ARTE + CENARIO): ids 1-9, ver PSXPatFactor
    float4 _PatMeanA, _PatMeanB, _PatMeanC;   // luminancia media (cinza cru) dos ids 1-4, 5-8, 9
    float4 _PatTileA, _PatTileB, _PatTileC;   // u de mundo por ladrilho: A = id1.xy id2.zw, B = id3 id4, C = id5
    float4 _PatKA, _PatKB, _PatKC;            // contraste por id (0 = liso, 1 = cinza/media cheio)
    half _PatFlipV;
    float4 _UVScroll;    // fita de vagalumes (CENARIO): x = u de uv0 por batida, y = degraus por batida (0 = continuo), z = fase
    float4 _BaseMap_TexelSize;   // tamanho do atlas (espelhos em celulas de 2x2 texels)
    half _MirrorShimmer;         // PSX_Char: 1 = espelhos (texel branco puro / material de tinta 15) cintilam em 4 quadros na batida
    half _CrowdOwn;      // povo: peso da cor propria (vertice) contra a rampa do clipe; 0 = padrao 0,62 (CENARIO: ~0,8 na fileira assada)
    half _CrowdWobble;   // povo assado (CENARIO): 1 = balanco + palma pela batida (uv3 = pivo do pe xyz + mascara de braco w)
CBUFFER_END

#ifdef _PSX_PAT
TEXTURE2D(_Pat1); TEXTURE2D(_Pat2); TEXTURE2D(_Pat3); TEXTURE2D(_Pat4); TEXTURE2D(_Pat5);
TEXTURE2D(_Pat6); TEXTURE2D(_Pat7); TEXTURE2D(_Pat8); TEXTURE2D(_Pat9);
SAMPLER(sampler_point_repeat);
#endif

float  _BeatPhase;         // batida da musica (sb continuo), escrito pelo condutor
half   _PSX_Hype;          // JUICE (global) 0..1: povo pula mais com a corrente/FEVER; 0 = como antes
float4 _PSX_SnapGrid;      // xy = grade (240,135), z = liga
float4 _PSX_Fog;           // x = perto, y = longe, z = liga
half4  _PSX_FogColor;
half4  _PSX_KeyColor;      // rgb ja com intensidade
float4 _PSX_KeyDir;        // direcao PARA a luz (mundo)
half4  _PSX_HemiSky, _PSX_HemiGround;
half4  _PSX_Rim;           // rgb, a = forca
// paridade com o protoF (ARTE): cenario quase chapado (a cor vem da paleta/vertice), nevoa do cenario mais longe e em 4 faixas
float4 _PSX_EnvFog;        // x perto, y longe, z teto (0,86), w faixas (4; 0 = continua)
half   _PSX_EnvLitK;       // 0 = cor chapada, 1 = gouraud cheio (protoF ~0,35)
half4  _PSX_Crowd0, _PSX_Crowd1, _PSX_Crowd2;   // rampa do povo (paleta do clipe), linear
half   _PSX_CrowdWarm;     // 1 = paleta fria: luz de lampiao esquenta o povo

struct PSXAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv         : TEXCOORD0;
    float2 uv1        : TEXCOORD1;   // papel (glTFast inverte o v: papel = round((1-v)*255))
    float2 uv2        : TEXCOORD2;   // x = sombra assada, y = padrao (id = round((1-v)*255))
    float4 uv3        : TEXCOORD3;   // povo assado: xyz = pivo do pe da figura (espaco do objeto), w = mascara de braco (0..1)
    half4  color      : COLOR;
};

struct PSXVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    noperspective float2 uvAff : TEXCOORD1;
    half4  color      : COLOR;
    half3  light      : TEXCOORD2;
    half   fog        : TEXCOORD3;
    float3 normalWS   : TEXCOORD4;
    float3 viewWS     : TEXCOORD5;
#ifdef _PSX_PAT
    float4 pat        : TEXCOORD6;   // x = id do padrao, yzw = posicao no mundo
#endif
    half2  crowd      : TEXCOORD7;   // povo assado: x = hash da figura, y = altura acima do pe (u; < 0 = nao e povo)
};

// b2: snap do vertice em NDC (grade = metade da resolucao interna). k = 0 desliga; 0,5 = grade mais grossa.
float4 PSXSnap(float4 cs, half k)
{
    if (k > 0.001 && _PSX_SnapGrid.z > 0.5)
    {
        float2 g = _PSX_SnapGrid.xy * k;
        cs.xy = floor(cs.xy / cs.w * g + 0.5) / g * cs.w;
    }
    return cs;
}

half3 PSXAmbient(float3 n)
{
    return lerp(_PSX_HemiGround.rgb, _PSX_HemiSky.rgb, saturate(n.y * 0.5 + 0.5));
}

// b6 cenario: L = amb + key*max(0, N.L)*0.8, por vertice (gouraud)
half3 PSXGouraud(float3 n)
{
    half ndl = max(0, dot(n, normalize(_PSX_KeyDir.xyz)));
    return PSXAmbient(n) + _PSX_KeyColor.rgb * ndl * 0.8;
}

half PSXEnvFog(float3 positionWS)
{
    float viewZ = -TransformWorldToView(positionWS).z;
    float f = saturate((viewZ - _PSX_EnvFog.x) / max(0.01, _PSX_EnvFog.y - _PSX_EnvFog.x));
    if (_PSX_EnvFog.w > 0.5) f = floor(f * _PSX_EnvFog.w + 0.5) / _PSX_EnvFog.w;
    return f * _PSX_EnvFog.z * _PSX_Fog.z;
}

half PSXFog(float3 positionWS)
{
    float viewZ = -TransformWorldToView(positionWS).z;
    return saturate((viewZ - _PSX_Fog.x) / max(0.01, _PSX_Fog.y - _PSX_Fog.x)) * _PSX_Fog.z;
}

// Povo assado em malha estatica: balanco e palma pela batida, em degrau (PSX: 2 quadros por batida, nada de seno macio).
// Fase por figura pelo hash do pivo: metade bate no tempo, metade no contratempo; amplitude 0,6..1. +-0,06 u.
float3 PSXCrowdWobble(float3 p, float4 piv)
{
    float h = frac(sin(dot(piv.xz, float2(12.9898, 78.233))) * 43758.5453);
    float ph = h < 0.5 ? 0.0 : 0.5, amp = 0.6 + 0.4 * frac(h * 7.0);
    float hy = 1.0 + 1.5 * saturate(_PSX_Hype); amp *= hy;
    float f = frac(_BeatPhase + ph);
    float bob = (f < 0.5 ? 1.0 : 0.0) * 0.06 * amp;      // sobe na 1a metade da batida
    float clap = f < 0.25 ? 1.0 : 0.0;                    // maos juntas no 1o quarto (palma seca)
    float up = saturate((p.y - piv.y) / 0.3);             // pe preso no chao
    p.y += bob * up;
    float w = saturate(piv.w);
    p.xz -= (p.xz - piv.xz) * min(0.45 * hy, 0.8) * clap * w;            // bracos fecham para o eixo do corpo
    p.y += 0.06 * hy * clap * w;
    return p;
}

PSXVaryings PSXVert(PSXAttributes v)
{
    PSXVaryings o;
    o.crowd = half2(0, -1);
    half lampK = 1.0;
    if (_CrowdWobble > 0.5)
    {
        o.crowd = half2(frac(sin(dot(v.uv3.xz, float2(12.9898, 78.233))) * 43758.5453), v.positionOS.y - v.uv3.y);
        v.positionOS.xyz = PSXCrowdWobble(v.positionOS.xyz, v.uv3);
    }
    else if (v.uv3.x > 0.5)
    {   // JUICE/CENARIO: mundo pulsa na batida (uv3.x 1 = bandeirinha balanca, peso em uv3.y; 2 = brilho do lampiao, fase em uv3.y). Degrau, sem seno.
        float hp = saturate(_PSX_Hype);
        if (v.uv3.x < 1.5)
        {   // ao longo da normal (objeto), num hemisferio so: frente e verso de bandeira dupla andam juntos
            float3 sn = v.normalOS * (v.normalOS.x + v.normalOS.z < 0 ? -1.0 : 1.0);
            float tw = floor(_Time.y * 15.0) / 15.0;   // vento constante (CENARIO): +-0,02 u a ~0,4 Hz, fase pela posicao, em degraus de 15 qps
            float wind = 0.02 * sin(6.2832 * 0.4 * tw + (v.positionOS.x + v.positionOS.z) * 0.9);
            v.positionOS.xyz += sn * ((wind + (frac(_BeatPhase * 0.5) < 0.5 ? 0.04 : -0.04) * hp) * saturate(v.uv3.y));
        }
        else if (v.uv3.x < 2.5) lampK = 1.0 + 0.15 * hp * (frac(_BeatPhase + v.uv3.y) < 0.5 ? 1.0 : 0.0);
    }
    float3 pW = TransformObjectToWorld(v.positionOS.xyz);
    float3 nW = TransformObjectToWorldNormal(v.normalOS);
    float4 cs = PSXSnap(TransformWorldToHClip(pW), _SnapK);
    o.positionCS = cs;
    o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
    if (_UVScroll.x != 0) { float b = _BeatPhase + _UVScroll.z; if (_UVScroll.y > 0.5) b = floor(b * _UVScroll.y) / _UVScroll.y; o.uv.x += frac(b * _UVScroll.x); }   // rolagem em degraus na batida (PSX)
    o.uvAff = o.uv;
    o.color = half4(v.color.rgb * lampK, v.color.a);
    o.light = PSXGouraud(nW);
#ifdef PSX_ENV
    o.fog = PSXEnvFog(pW) * _FogK;
#else
    o.fog = PSXFog(pW) * _FogK * 0.85;   // protoF: nevoa por vertice dos personagens a 85%
#endif
    o.normalWS = nW;
    o.viewWS = GetWorldSpaceViewDir(pW);
#ifdef _PSX_PAT
    o.pat = float4(round((1.0 - v.uv2.y) * 255.0), pW);   // malha sem uv2 -> 255 = sem padrao
#endif
    return o;
}

#ifdef _PSX_PAT
// Padrao pintado em cinza, tingido pela cor do papel (vertice) e compensado pela media: a cor media continua a da paleta.
// 1 paralelepipedo, 2 pedra portuguesa, 3 telha, 4 laje, 5 terra batida: ladrilho em u de mundo (planar pela normal)
// 6 porta, 7 veneziana, 8 janela, 9 azulejo: UV 0..1 da peca (TEXCOORD_0, v invertido pelo glTFast -> _PatFlipV)
// Devolve o fator em gamma (o cinza esta cru, sem sRGB) e o chamador aplica em linear (^2,2).
half PSXPatFactor(PSXVaryings i, float2 uvPiece)
{
    int id = (int)i.pat.x;
    if (id < 1 || id > 9) return 1;
    float3 p = i.pat.yzw;
    float2 uvW;
    float3 n = normalize(i.normalWS);
    if (abs(n.y) > 0.5) uvW = p.xz;
    else { float2 t = normalize(float2(n.z, -n.x) + 1e-5); uvW = float2(dot(p.xz, t), p.y); }
    float2 uvP = float2(uvPiece.x, _PatFlipV > 0.5 ? 1.0 - uvPiece.y : uvPiece.y);
    half g = 1, m = 1, k = 0;
    switch (id)
    {
        case 1: g = SAMPLE_TEXTURE2D_LOD(_Pat1, sampler_point_repeat, uvW / max(0.05, _PatTileA.xy), 0).r; m = _PatMeanA.x; k = _PatKA.x; break;
        case 2: g = SAMPLE_TEXTURE2D_LOD(_Pat2, sampler_point_repeat, uvW / max(0.05, _PatTileA.zw), 0).r; m = _PatMeanA.y; k = _PatKA.y; break;
        case 3: g = SAMPLE_TEXTURE2D_LOD(_Pat3, sampler_point_repeat, uvW / max(0.05, _PatTileB.xy), 0).r; m = _PatMeanA.z; k = _PatKA.z; break;
        case 4: g = SAMPLE_TEXTURE2D_LOD(_Pat4, sampler_point_repeat, uvW / max(0.05, _PatTileB.zw), 0).r; m = _PatMeanA.w; k = _PatKA.w; break;
        case 5: g = SAMPLE_TEXTURE2D_LOD(_Pat5, sampler_point_repeat, uvW / max(0.05, _PatTileC.xy), 0).r; m = _PatMeanB.x; k = _PatKB.x; break;
        case 6: g = SAMPLE_TEXTURE2D_LOD(_Pat6, sampler_point_repeat, uvP, 0).r; m = _PatMeanB.y; k = _PatKB.y; break;
        case 7: g = SAMPLE_TEXTURE2D_LOD(_Pat7, sampler_point_repeat, uvP, 0).r; m = _PatMeanB.z; k = _PatKB.z; break;
        case 8: g = SAMPLE_TEXTURE2D_LOD(_Pat8, sampler_point_repeat, uvP, 0).r; m = _PatMeanB.w; k = _PatKB.w; break;
        default: g = SAMPLE_TEXTURE2D_LOD(_Pat9, sampler_point_repeat, uvP, 0).r; m = _PatMeanC.x; k = _PatKC.x; break;
    }
    return max(0, 1 + k * (g / max(0.05, m) - 1));
}
#endif

half4 PSXAlbedo(PSXVaryings i)
{
    float2 uv = lerp(i.uv, i.uvAff, _Affine);   // b3: warp afim
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor * i.color;
#ifdef _PSX_PAT
    c.rgb *= pow(PSXPatFactor(i, uv), 2.2);   // fator em gamma (cinza cru) -> linear
#endif
    if (_Cutoff > 0.001) clip(c.a - _Cutoff);
    return c;
}

half3 PSXFinish(half3 col, half4 albedo, PSXVaryings i)
{
    col = lerp(col, albedo.rgb, _Unlit) + albedo.rgb * _Emission;
    return lerp(col, _PSX_FogColor.rgb, i.fog);   // b7: nevoa antes do dither
}

#endif
