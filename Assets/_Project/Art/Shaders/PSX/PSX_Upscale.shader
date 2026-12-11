// Upscale da imagem 480x270 para a tela (REV_ARTE §b1): nearest ate o maior multiplo inteiro, bilinear do resto
// ("sharp-bilinear") e suavizacao horizontal de composto [0.18, 0.64, 0.18] em pixels-fonte. Vai num RawImage.
Shader "LevantaBoi/PSX Upscale"
{
    Properties { _MainTex ("RT 480x270", 2D) = "black" {} _Composite ("Composto", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_TexelSize; float _Composite;
            struct a2v { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(a2v v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            float3 S(float2 texel)
            {
                float2 size = _MainTex_TexelSize.zw;
                float scale = max(1.0, floor(min(_ScreenParams.x / size.x, _ScreenParams.y / size.y)));
                float2 fl = floor(texel), s = frac(texel) - 0.5;
                float range = 0.5 - 0.5 / scale;
                float2 f = (s - clamp(s, -range, range)) * scale + 0.5;
                return tex2D(_MainTex, (fl + f) / size).rgb;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 texel = i.uv * _MainTex_TexelSize.zw;
                float3 c = S(texel);
                float3 l = S(texel - float2(1, 0)), r = S(texel + float2(1, 0));
                c = lerp(c, l * 0.18 + c * 0.64 + r * 0.18, _Composite);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
