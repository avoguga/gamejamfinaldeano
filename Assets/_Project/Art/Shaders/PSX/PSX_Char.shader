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
                    own = lerp(dot(own, half3(0.299, 0.587, 0.114)).xxx, own, 0.85);
                    c = lerp(rmp, own, 0.8);
                    half rimk = smoothstep(0.5, 0.8, fres) * (0.55 + 0.45 * step(0.0, n.y));
                    c = lerp(c, half3(1.0, 0.54, 0.18) * (0.53 + 0.47 * _PSX_Crowd2.r), rimk * 0.55);
                    if (_PSX_CrowdWarm > 0.5) c *= half3(1.1, 0.99, 0.88);   // so um toque de lampiao, sem matar a chita   // (1,12 0,98 0,84) do protoF em linear
                    return half4(lerp(c, _PSX_FogColor.rgb, i.fog * 0.41), 1);   // povo: no maximo ~35% de nevoa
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
