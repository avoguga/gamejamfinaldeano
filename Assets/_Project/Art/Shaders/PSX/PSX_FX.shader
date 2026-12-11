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
        _Exact ("Cor exata no pos (sem paleta; marcas de deixa)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "PSXFX"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half _SnapK, _FogK, _SrcBlend, _DstBlend, _Exact;
            CBUFFER_END
            float4 _PSX_SnapGrid; float4 _PSX_Fog; half4 _PSX_FogColor;
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; half fog : TEXCOORD1; };
            V Vert(A v)
            {
                V o; float3 pW = TransformObjectToWorld(v.positionOS.xyz);
                float4 cs = TransformWorldToHClip(pW);
                if (_SnapK > 0.001 && _PSX_SnapGrid.z > 0.5) { float2 g = _PSX_SnapGrid.xy * _SnapK; cs.xy = floor(cs.xy / cs.w * g + 0.5) / g * cs.w; }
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
                return half4(c, _Exact > 0.5 ? 0 : 1);   // alfa 0 = o pos nao passa pela paleta (a cor da deixa nao pula de tom)
            }
            ENDHLSL
        }
    }
}
