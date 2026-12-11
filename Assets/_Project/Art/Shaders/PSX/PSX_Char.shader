// Personagens nomeados (Tonho, Boi, Mateus): cel suave + rim por fragmento + casco invertido de 0,012 u (REV_ARTE §b6, b8).
Shader "LevantaBoi/PSX Char"
{
    Properties
    {
        _BaseMap ("Atlas (64/128, nearest)", 2D) = "white" {}
        _BaseColor ("Cor", Color) = (1,1,1,1)
        _SnapK ("Tremor do vertice (uSnapK)", Range(0,1)) = 1
        _Affine ("Warp afim (uAffine)", Range(0,1)) = 1
        _Unlit ("Sem luz", Range(0,1)) = 0
        _Emission ("Brilho proprio", Range(0,2)) = 0
        _FogK ("Nevoa", Range(0,1)) = 1
        _Cutoff ("Recorte alpha", Range(0,1)) = 0
        _Outline ("Casco invertido (u)", Range(0,0.05)) = 0.012
        _RimK ("Rim", Range(0,1)) = 1
        _GoldFloor ("Piso do ouro", Range(0,1)) = 0
        _CrowdK ("Povo (meio-tom quente)", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _MirrorShimmer ("Espelhos cintilam na batida (texel #FFFFFF)", Float) = 1
        _CrowdOwn ("Povo: peso da cor propria (0 = 0,62)", Range(0,1)) = 0
        _CrowdWobble ("Povo assado: balanco pela batida (uv3)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "PSXCharForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex PSXVert
            #pragma fragment Frag
            #include "PSX_Common.hlsl"
            half4 Frag(PSXVaryings i) : SV_Target
            {
                half4 a = PSXAlbedo(i);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.viewWS);
                half ndl = dot(n, normalize(_PSX_KeyDir.xyz));
                half k = smoothstep(0.40, 0.58, ndl * 0.5 + 0.5);
                half3 key = _PSX_KeyColor.rgb / max(0.001, max(_PSX_KeyColor.r, max(_PSX_KeyColor.g, _PSX_KeyColor.b)));
                half3 light = lerp(0.62, 1.0, k) * lerp(half3(1, 1, 1), key, 0.35) * lerp(1.0, PSXAmbient(n) * 1.6 + 0.4, 0.25);
                light = max(light, _GoldFloor * 0.82);
                half fres = 1 - saturate(dot(n, v));
                half rim = smoothstep(0.55, 0.75, fres) * (1 - k * 0.8) * 0.42 * _RimK * _PSX_Rim.a * 2;
                half3 col = a.rgb * light + _PSX_Rim.rgb * rim;
                if (_CrowdK > 0.5)
                {
                    // protoF (render.js, ramo do povo): gente de festa em meio-tom, nunca recorte escuro.
                    // cor propria normalizada (max 0,5) e dessaturada 50%, misturada com a rampa do clipe; borda e topo pegam luz quente.
                    half3 c = a.rgb * light;
                    half l = dot(c, half3(0.299, 0.587, 0.114));
                    half3 rmp = l < 0.047 ? _PSX_Crowd0.rgb : (l < 0.18 ? _PSX_Crowd1.rgb : _PSX_Crowd2.rgb);   // limiares 0,24/0,46 do protoF (sRGB) em linear
                    half3 own = saturate(a.rgb * (0.45 / max(max(a.r, max(a.g, a.b)), 0.003)) /* cor por pessoa le (pedido do lead) */);
                    own = lerp(dot(own, half3(0.299, 0.587, 0.114)).xxx, own, 0.7);   // ARTE V4: paridade com o protoF PSX (chita a 68%)
                    c = lerp(rmp, own, _CrowdOwn > 0.001 ? _CrowdOwn : 0.62);                                            // (0,8 deixava a pele salmao saturada na roda a noite)
                    if (i.crowd.y >= 0)
                    {   // ARTE polimento (roda): camisa por figura nas cores da festa, na faixa do tronco (0,55..1,0 u acima do pe), depois da rampa
                        static const half3 SHIRT[8] = { half3(0.68, 0.02, 0.05), half3(1.0, 0.54, 0.03), half3(0.01, 0.08, 0.52), half3(0.03, 0.52, 0.17),
                                                        half3(1.0, 0.05, 0.37), half3(1.0, 0.2, 0.01), half3(0.88, 0.79, 0.6), half3(0.2, 0.03, 0.52) };
                        half y = i.crowd.y, band = smoothstep(0.52, 0.58, y) * (1 - smoothstep(0.98, 1.04, y));   // povo.glb: corpo 0..1,41 u (cabeca ~1,1+)
                        half3 sh = SHIRT[(int)floor(i.crowd.x * 8.0) & 7];
                        half ls = dot(sh, half3(0.299, 0.587, 0.114)), lc = dot(c, half3(0.299, 0.587, 0.114));
                        sh = lerp(ls.xxx, sh, 0.85) * clamp(lc / max(0.02, ls), 0.6, 1.6);   // mesma luz da figura, camisa saturada
                        c = lerp(c, sh, band * 0.85);
                    }
                    half rimk = smoothstep(0.5, 0.8, fres) * (0.55 + 0.45 * step(0.0, n.y));
                    c = lerp(c, half3(1.0, 0.54, 0.18) * (0.53 + 0.47 * _PSX_Crowd2.r), rimk * 0.55);
                    if (_PSX_CrowdWarm > 0.5) c *= half3(1.1, 0.99, 0.88);   // so um toque de lampiao, sem matar a chita   // (1,12 0,98 0,84) do protoF em linear
                    return half4(lerp(c, _PSX_FogColor.rgb, i.fog * 0.41), 1);   // povo: no maximo ~35% de nevoa
                }
                // ARTE (contrato de espelho, papel INK 15): texel branco puro (#FFFFFF) ou material de espelho inteiro branco = espelho.
                // 4 quadros em 2 batidas (2 por batida, degrau PSX), fase por celula de 2x2 texels + por objeto: claro, branco, apagado (azulC), ouro.
                if (_MirrorShimmer > 0.5 && min(a.r, min(a.g, a.b)) > 0.93)
                {
                    float2 uvm = lerp(i.uv, i.uvAff, _Affine);
                    float2 cell = floor(uvm * max(_BaseMap_TexelSize.zw, 1) * 0.5);
                    float3 op = UNITY_MATRIX_M._m03_m13_m23;
                    float ph = frac(sin(dot(cell + op.xz * 3.1 + op.y, float2(12.9898, 78.233))) * 43758.5453);
                    int f = (int)floor(frac(_BeatPhase * 0.5 + ph) * 4.0);
                    half3 m = f == 0 ? half3(1.0, 1.0, 1.0) : (f == 1 ? half3(0.86, 0.9, 0.95) : (f == 2 ? half3(0.159, 0.392, 1.0) : half3(1.0, 0.78, 0.25)));
                    return half4(lerp(m, _PSX_FogColor.rgb, i.fog), 0);   // alfa 0 = cor exata no pos (sem gradacao: o branco do espelho fica branco)
                }
                return half4(PSXFinish(col, a, i), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "PSXOutline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex VertOutline
            #pragma fragment FragOutline
            #include "PSX_Common.hlsl"
            PSXVaryings VertOutline(PSXAttributes v)
            {
                v.positionOS.xyz += normalize(v.normalOS) * _Outline;
                PSXVaryings o = PSXVert(v);
                if (_Outline <= 0) o.positionCS = float4(2, 2, 2, 1);
                return o;
            }
            half4 FragOutline(PSXVaryings i) : SV_Target
            {
                half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor * i.color;
                if (_CrowdK > 0.5) return half4(lerp(a.rgb * 0.55, _PSX_FogColor.rgb, i.fog * 0.41), 1);
                return half4(lerp(a.rgb * 0.35, _PSX_FogColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }
        // V4 (GAMEPLAY): silhueta do Tonho atras do Boi/cenario. Desenhada pelo PSXFeature so nos renderers marcados (PSXXrayTarget,
        // renderingLayerMask). ZTest Greater com o vertice puxado 0,4 u para a camera: as partes dele atras dele mesmo nao contam.
        // Cor chapada com dither ordenado 4x4 (opacidade = limiar), alfa 0 = cor exata no pos.
        Pass
        {
            Name "PSXXray"
            Tags { "LightMode"="PSXXray" }
            ZTest Greater ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex VertX
            #pragma fragment FragX
            #include "PSX_Common.hlsl"
            half4 _PSX_XrayColor;   // rgb linear, a = opacidade (0 = desliga)
            PSXVaryings VertX(PSXAttributes v)
            {
                PSXVaryings o = PSXVert(v);
                float3 pW = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = PSXSnap(TransformWorldToHClip(pW + normalize(_WorldSpaceCameraPos - pW) * 0.4), _SnapK);
                return o;
            }
            static const float BAYER[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            half4 FragX(PSXVaryings i) : SV_Target
            {
                uint2 p = uint2(i.positionCS.xy) & 3;
                clip(_PSX_XrayColor.a - (BAYER[p.y * 4 + p.x] + 0.5) / 16.0);
                return half4(_PSX_XrayColor.rgb, 0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex PSXVert
            #pragma fragment FragDepth
            #include "PSX_Common.hlsl"
            half4 FragDepth(PSXVaryings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
