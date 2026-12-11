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
CBUFFER_END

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

PSXVaryings PSXVert(PSXAttributes v)
{
    PSXVaryings o;
    float3 pW = TransformObjectToWorld(v.positionOS.xyz);
    float3 nW = TransformObjectToWorldNormal(v.normalOS);
    float4 cs = PSXSnap(TransformWorldToHClip(pW), _SnapK);
    o.positionCS = cs;
    o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
    o.uvAff = o.uv;
    o.color = v.color;
    o.light = PSXGouraud(nW);
#ifdef PSX_ENV
    o.fog = PSXEnvFog(pW) * _FogK;
#else
    o.fog = PSXFog(pW) * _FogK * 0.85;   // protoF: nevoa por vertice dos personagens a 85%
#endif
    o.normalWS = nW;
    o.viewWS = GetWorldSpaceViewDir(pW);
    return o;
}

half4 PSXAlbedo(PSXVaryings i)
{
    float2 uv = lerp(i.uv, i.uvAff, _Affine);   // b3: warp afim
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor * i.color;
    if (_Cutoff > 0.001) clip(c.a - _Cutoff);
    return c;
}

half3 PSXFinish(half3 col, half4 albedo, PSXVaryings i)
{
    col = lerp(col, albedo.rgb, _Unlit) + albedo.rgb * _Emission;
    return lerp(col, _PSX_FogColor.rgb, i.fog);   // b7: nevoa antes do dither
}

#endif
