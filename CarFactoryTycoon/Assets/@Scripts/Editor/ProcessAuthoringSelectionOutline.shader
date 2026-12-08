Shader "Hidden/ProcessAuthoring/SelectionOutline"
{
    Properties { _MainTex ("Selection mask", 2D) = "black" {} }
    SubShader
    {
        Cull Off
        ZTest Always
        ZWrite Off

        Pass
        {
            Name "Selection Mask"
            ColorMask R
            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment MaskFragment
            #include "UnityCG.cginc"

            float4x4 _AuthoringWorldToClip;

            float4 MaskVertex(float4 position : POSITION) : SV_POSITION
            {
                return mul(_AuthoringWorldToClip, mul(unity_ObjectToWorld, position));
            }

            half4 MaskFragment() : SV_Target
            {
                return 1;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outer Edge"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment EdgeFragment
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            half4 EdgeFragment(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float2 pixel = abs(_MainTex_TexelSize.xy);
                float2 horizontal = float2(pixel.x, 0);
                float2 vertical = float2(0, pixel.y);
                float2 diagonal = float2(pixel.x, -pixel.y);
                half coverage = tex2D(_MainTex, uv).r;
                half side = max(max(tex2D(_MainTex, uv + horizontal).r, tex2D(_MainTex, uv - horizontal).r),
                    max(tex2D(_MainTex, uv + vertical).r, tex2D(_MainTex, uv - vertical).r));
                half corner = max(max(tex2D(_MainTex, uv + pixel).r, tex2D(_MainTex, uv - pixel).r),
                    max(tex2D(_MainTex, uv + diagonal).r, tex2D(_MainTex, uv - diagonal).r));
                half outline = max(side, corner * .7h) * (1 - coverage);
                return half4(1, 1, 1, outline);
            }
            ENDHLSL
        }
    }
}
