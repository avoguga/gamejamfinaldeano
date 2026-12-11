// Ceu do clipe: degrade de 3 tons por altura do olhar (sem snap, sem nevoa). Vai numa esfera que segue a camera.
Shader "LevantaBoi/PSX Sky"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Name "PSXSky"
            Tags { "LightMode"="UniversalForward" }
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _PSX_Sky0, _PSX_Sky1, _PSX_Sky2;   // topo, meio, horizonte
            struct A { float4 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V Vert(A v) { V o; float3 w = TransformObjectToWorld(v.p.xyz); o.cs = TransformWorldToHClip(w); o.d = w - _WorldSpaceCameraPos; return o; }
            half4 Frag(V i) : SV_Target
            {
                float y = normalize(i.d).y;
                half3 c = y > 0.18 ? lerp(_PSX_Sky1.rgb, _PSX_Sky0.rgb, saturate((y - 0.18) / 0.5)) : lerp(_PSX_Sky2.rgb, _PSX_Sky1.rgb, saturate((y + 0.05) / 0.23));
                return half4(c, 0);   // alfa 0 = ceu exato (protoF: ceu fora da LUT)
            }
            ENDHLSL
        }
    }
}
