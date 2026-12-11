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
        [Header(Padroes pintados ids 1 a 9 (PSXPatterns.Apply))]
        [Toggle(_PSX_PAT)] _PatOn ("Padroes por vertice (uv2)", Float) = 0
        [NoScaleOffset] _Pat1 ("1 paralelepipedo", 2D) = "white" {}
        [NoScaleOffset] _Pat2 ("2 pedra portuguesa", 2D) = "white" {}
        [NoScaleOffset] _Pat3 ("3 telha", 2D) = "white" {}
        [NoScaleOffset] _Pat4 ("4 laje", 2D) = "white" {}
        [NoScaleOffset] _Pat5 ("5 terra batida", 2D) = "white" {}
        [NoScaleOffset] _Pat6 ("6 porta", 2D) = "white" {}
        [NoScaleOffset] _Pat7 ("7 veneziana", 2D) = "white" {}
        [NoScaleOffset] _Pat8 ("8 janela", 2D) = "white" {}
        [NoScaleOffset] _Pat9 ("9 azulejo", 2D) = "white" {}
        _PatMeanA ("Media 1-4", Vector) = (1,1,1,1)
        _PatMeanB ("Media 5-8", Vector) = (1,1,1,1)
        _PatMeanC ("Media 9", Vector) = (1,1,1,1)
        _PatTileA ("Ladrilho u: id1 xy, id2 zw", Vector) = (2.4,2.4,2.4,2.4)
        _PatTileB ("Ladrilho u: id3 xy, id4 zw", Vector) = (1.3,1.1,4,4)
        _PatTileC ("Ladrilho u: id5 xy", Vector) = (3.2,3.2,1,1)
        _PatKA ("Contraste 1-4", Vector) = (0.18,0.55,0.2,0.09)
        _PatKB ("Contraste 5-8", Vector) = (0.12,1,1,1)
        _PatKC ("Contraste 9", Vector) = (1,1,1,1)
        _PatFlipV ("Pecas: v invertido (glTFast)", Float) = 1
        _UVScroll ("Rolagem uv0.x: u/batida, degraus/batida, fase", Vector) = (0,4,0,0)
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
            #pragma multi_compile_local _ _PSX_PAT   // multi_compile: materiais criados em runtime (WorldBuilder) nao podem ter a variante removida no build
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
            half4 FragDepth(PSXVaryings i) : SV_Target { PSXAlbedo(i); return 0; }   // sem _PSX_PAT: o recorte so usa o alfa da _BaseMap
            ENDHLSL
        }
    }
}
