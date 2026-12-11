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
            #include "PSX_Common.hlsl"
            half4 Frag(PSXVaryings i) : SV_Target
            {
                half4 a = PSXAlbedo(i);
                return half4(PSXFinish(a.rgb * i.light, a, i), 1);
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
