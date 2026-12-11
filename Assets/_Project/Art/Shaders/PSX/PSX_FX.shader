// VFX PSX (ARTE): particulas e pecas de efeito (fagulha, estrela, aro, smear, confete, poeira). Sem luz, cor de vertice,
// atlas 64x32 nearest com recorte, snap do vertice na grade do PSX. Dois modos do PS1: recorte opaco (Blend One Zero)
// e soma (Blend One One). Nada de alfa arbitrario (REV_UX c.7). A nevoa entra pouco para o efeito nao sumir.
Shader "LevantaBoi/PSX FX"
{
    Properties
    {
        _BaseMap ("Atlas FX", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 0
        _SnapK ("Tremor do vertice", Range(0,1)) = 1
        _FogK ("Nevoa", Range(0,1)) = 0.3
        _Exact ("Cor exata no pos (sem paleta; marcas de deixa). 2 = tecla 3D da tensao (fora do escurecer)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
        _ZSlab ("Fatia de profundidade perto da lente (tecla 3D na frente do mundo; 0 = normal)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "PSXFX"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite] ZTest LEqual Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half _SnapK, _FogK, _SrcBlend, _DstBlend, _Exact, _Cull, _ZWrite, _ZSlab;
            CBUFFER_END
            float4 _PSX_SnapGrid; float4 _PSX_Fog; half4 _PSX_FogColor;
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; half fog : TEXCOORD1; };
            V Vert(A v)
            {
                V o; float3 pW = TransformObjectToWorld(v.positionOS.xyz);
                float4 cs = TransformWorldToHClip(pW);
                if (_SnapK > 0.001 && _PSX_SnapGrid.z > 0.5) { float2 g = _PSX_SnapGrid.xy * _SnapK; cs.xy = floor(cs.xy / cs.w * g + 0.5) / g * cs.w; }
                // Rodada 5 (tecla 3D): a malha inteira cai numa fatia fina perto do plano proximo, na mesma ordem: fica na frente do
                // mundo e ainda se esconde a si mesma direito (truque da arma em primeira pessoa). UNITY_NEAR_CLIP_VALUE cobre D3D e GL/WebGL.
                if (_ZSlab > 0.001) { float zn = cs.z / cs.w; zn = lerp(UNITY_NEAR_CLIP_VALUE, zn, _ZSlab); cs.z = zn * cs.w; }
                o.positionCS = cs; o.uv = v.uv; o.color = v.color;
                float viewZ = -TransformWorldToView(pW).z;
                o.fog = saturate((viewZ - _PSX_Fog.x) / max(0.01, _PSX_Fog.y - _PSX_Fog.x)) * _PSX_Fog.z * _FogK;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(t.a - 0.5);
                half3 c = t.rgb * i.color.rgb;
                bool add = _DstBlend > 0.5;
                c = add ? c * (1 - i.fog) : lerp(c, _PSX_FogColor.rgb, i.fog);   // na soma, a nevoa apaga em vez de tingir
                return half4(c, _Exact > 1.5 ? 0.3 : _Exact > 0.5 ? 0 : 1);   // alfa 0 = o pos nao passa pela paleta (a cor da deixa nao pula de tom); 0,3 = tecla 3D (tambem fora do escurecer da tensao)
            }
            ENDHLSL
        }
    }
}
