// Cenario, multidao, props e fitas: gouraud por vertice + snap + warp afim + nevoa por vertice (REV_ARTE §b).
Shader "LevantaBoi/PSX Lit"
{
    Properties
    {
        _BaseMap ("Textura (64x64, nearest)", 2D) = "white" {}
        _BaseColor ("Cor", Color) = (1,1,1,1)
        _SnapK ("Tremor do vertice (uSnapK)", Range(0,1)) = 1
        _Affine ("Warp afim (uAffine)", Range(0,1)) = 0
        _Unlit ("Sem luz", Range(0,1)) = 0
        _Emission ("Brilho proprio", Range(0,2)) = 0
        _FogK ("Nevoa", Range(0,1)) = 1
        _Cutoff ("Recorte alpha", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [HideInInspector] _Outline ("", Float) = 0
        [HideInInspector] _RimK ("", Float) = 0
        [HideInInspector] _GoldFloor ("", Float) = 0
        [HideInInspector] _CrowdK ("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "PSXForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex PSXVert
            #pragma fragment Frag
            #define PSX_ENV 1
            #include "PSX_Common.hlsl"
            half4 Frag(PSXVaryings i) : SV_Target
            {
                half4 a = PSXAlbedo(i);
                // protoF: o cenario e a cor da paleta com a sombra assada no vertice; a luz da cena entra pouco (_PSX_EnvLitK)
                half3 L = lerp(half3(1, 1, 1), i.light, _PSX_EnvLitK);
                // alfa = mascara para o pos: 0 = cor exata do cenario (envCor do protoF, _Unlit >= 0,5) pula a gradacao; 1 = gradua
                return half4(PSXFinish(a.rgb * L, a, i), _Unlit >= 0.5 ? 0 : 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex PSXVert
            #pragma fragment FragDepth
            #include "PSX_Common.hlsl"
            half4 FragDepth(PSXVaryings i) : SV_Target { PSXAlbedo(i); return 0; }
            ENDHLSL
        }
    }
}
