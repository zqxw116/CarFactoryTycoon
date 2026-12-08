Shader "CarFactory/VehicleWash"
{
    Properties
    {
        _BaseMap("Original Base Map", 2D) = "white" {}
        _BaseColor("Original Base Color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = 0
        _Metallic("Metallic", Range(0,1)) = 0

        _MetallicGlossMap("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _ClearCoatMask("Clear Coat Mask", Range(0,1)) = 0
        _ClearCoatSmoothness("Clear Coat Smoothness", Range(0,1)) = 0.9
        _EmissionMap("Emission", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0,1)
        _WashMask("Clean Surface Atlas", 2D) = "black" {}
        _WashSurfacePlane("Wash Surface Planes", 2D) = "black" {}
        _WashSurfacePlaneEnabled("Wash Surface Plane Enabled", Float) = 0
        _DirtColor("Dry Dirt", Color) = (.20,.15,.095,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Smoothness;
            half _Metallic;
            half _ClearCoatMask;
            half _ClearCoatSmoothness;
            half4 _EmissionColor;
            half4 _DirtColor;
            float4x4 _WashWorldToLocal;
            float4 _WashMin;
            float4 _WashSize;
            float _WashSurfacePlaneEnabled;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            // Runtime shader swaps require these small material variants to survive stripping.
            #pragma multi_compile_local_fragment _ _METALLICSPECGLOSSMAP
            #pragma multi_compile_local_fragment _ _CLEARCOAT
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_WashMask); SAMPLER(sampler_WashMask);
            TEXTURE2D(_WashSurfacePlane); SAMPLER(sampler_WashSurfacePlane);
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                float3 normalWS:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half fog:TEXCOORD3;
                half3 vertexLighting:TEXCOORD4;
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(pos.positionCS.z);
                output.vertexLighting = VertexLighting(pos.positionWS, output.normalWS);
                return output;
            }
            half4 frag(Varyings input):SV_Target
            {
                float3 local = mul(_WashWorldToLocal, float4(input.positionWS,1)).xyz;
                float3 q = saturate((local - _WashMin.xyz) / max(_WashSize.xyz, .0001));
                // Use geometric normals, matching MeshCollider triangle projections even when
                // a low-poly panel shares smooth vertex normals with the adjacent face.
                float3 n = normalize(cross(ddx(input.positionWS), ddy(input.positionWS)));
                if (dot(n, input.normalWS) < 0) n = -n;
                float3 geometricWorldNormal = n;
                n = normalize(mul((float3x3)_WashWorldToLocal, n));
                float3 a = abs(n);
                float face;
                float2 uv;
                half clean = 1;
                if (a.y >= a.x && a.y >= a.z) { face = 4; uv = q.xz; }
                else if (a.x >= a.z) { face = n.x > 0 ? 0 : 1; uv = q.zy; }
                else { face = n.z > 0 ? 2 : 3; uv = q.xy; }
                // Filter the dirt mask within its own face. Source planes still use point samples.
                float2 cell = min(floor(uv * 48), 47);
                float2 atlas = float2((face * 48 + cell.x + .5) / 240, (cell.y + .5) / 48);
                float2 maskPixel = clamp(uv * 48, .5, 47.5);
                float2 maskUV = float2((face * 48 + maskPixel.x) / 240, maskPixel.y / 48);
                if (!(a.y >= a.x && a.y >= a.z && n.y < 0))
                {
                    clean = SAMPLE_TEXTURE2D(_WashMask, sampler_WashMask, maskUV).r;
                    if (_WashSurfacePlaneEnabled > 0.5)
                    {
                        float4 plane = SAMPLE_TEXTURE2D(_WashSurfacePlane, sampler_WashSurfacePlane, atlas);
                        // Plane normal length zero means no eligible cell for this pixel.
                        // Convert local plane residual to world metres, including nonuniform scale.
                        float normalLength = length(plane.xyz);
                        float3 planeWorldNormal = mul(plane.xyz, (float3x3)_WashWorldToLocal);
                        float worldNormalLength = length(planeWorldNormal);
                        float planeDistance = abs(dot(plane.xyz, local) - plane.w) / max(worldNormalLength, 1e-6);
                        // Exterior cell and visible triangle must face the same general direction.
                        float normalAlignment = dot(geometricWorldNormal, planeWorldNormal) / max(worldNormalLength, 1e-6);
                        float exterior = step(0.5, normalLength) * (1 - smoothstep(0.026, 0.04, planeDistance))
                            * smoothstep(0.5, 0.64, normalAlignment);
                        clean = lerp(1, clean, exterior);
                    }
                }
                half4 original = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                float noise = frac(sin(dot(floor(local * 95), float3(12.9898,78.233,37.719))) * 43758.5453);
                half3 dirt = _DirtColor.rgb * lerp(.76,1.2,noise);

                half metallic = _Metallic;
                half smoothness = _Smoothness;
                #if defined(_METALLICSPECGLOSSMAP)
                    half4 metallicGloss = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv);
                    metallic = metallicGloss.r;
                    smoothness *= metallicGloss.a;
                #endif
                SurfaceData surface = (SurfaceData)0;
                // Break up the projected cell transition with the existing fine dirt pattern.
                half wet = 4.0h * clean * (1.0h - clean);
                half paint = smoothstep(.08h, .78h, clean + (noise - .5h) * wet * .18h);
                surface.albedo = lerp(dirt, original.rgb, paint) * (1.0h - .06h * wet);
                surface.metallic = metallic * paint;
                surface.smoothness = lerp(smoothness * paint, .43h, wet * .36h);
                surface.normalTS = half3(0,0,1);
                #if defined(_EMISSION)
                    surface.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb * paint;
                #endif
                surface.occlusion = 1;
                surface.alpha = 1;
                #if defined(_CLEARCOAT)
                    surface.clearCoatMask = _ClearCoatMask * paint;
                    surface.clearCoatSmoothness = _ClearCoatSmoothness;
                #endif
                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.normalWS = NormalizeNormalPerPixel(input.normalWS);
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    data.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                data.vertexLighting = input.vertexLighting;
                data.fogCoord = input.fog;
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1,1,1,1);
                half4 color = UniversalFragmentPBR(data, surface);
                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif

                Varyings output;
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(output.positionCS);
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; };
            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            half4 DepthNormalsFragment(Varyings input):SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    return half4(PackFloat2To888(saturate(octNormalWS * 0.5 + 0.5)), 0);
                #else
                    return half4(normalWS, 0);
                #endif
            }
            ENDHLSL
        }

    }
}
