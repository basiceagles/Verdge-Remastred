// ============================================================================
// VisionFog SSAO
// ============================================================================
// A custom screen-space ambient occlusion shader for URP.
//
// It is intended to be used from the SSAOFeature renderer feature through the
// Blitter fullscreen-triangle path, so every pass derives its screen UVs from
// the interpolated blit texcoord (which is exactly the full-screen UV in both
// the downsampled AO buffer and the full-resolution color target).
//
// The view position is reconstructed from a per-vertex view ray:
//
//     ray  = ComputeViewSpacePosition(uv, 1.0, UNITY_MATRIX_I_P)
//     pos  = ray * (linearDepth / ray.z)
//
// ComputeViewSpacePosition returns a point in the Y-up view space that
// UNITY_MATRIX_P expects, so ray.z > 0 for points in front of the camera and
// the ratio linearDepth / ray.z rescales the ray to the true depth.
//
// Interpolating the ray is exact at every pixel including the screen corners,
// which fixes the "AO disappears at screen corners / edges" artifact of the
// built-in SSAO (that reconstructs the ray from per-pixel depth taps that do
// not exist beyond the depth texture borders).
//
// Pass layout:
//     0 = AO estimation                       -> _SsaoTex  (downsampled R16F)
//     1 = Blur (H/V chosen by _BlurDirection) -> _SsaoTex
//     2 = Composite                           -> camera color
// ============================================================================

Shader "Hidden/VisionFog/SSAO"
{
    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZTest Always
        ZWrite Off
        Cull Off

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"

            // ------------------------------------------------------------------
            // Uniforms (set by SSAOFeature.cs)
            // ------------------------------------------------------------------

            float4 _SSAOParams;      // x = radius, y = intensity, z = bias, w = sampleCount
            float4 _SSAOBlurParams;  // x = gaussian falloff, y = bilateral depth sharpness, z = spread, w = taps
            float2 _BlurDirection;   // (1,0) horizontal / (0,1) vertical

            TEXTURE2D_X(_SsaoTex);
            float4 _SsaoTex_TexelSize;

            // ------------------------------------------------------------------
            // Fullscreen triangle
            // ------------------------------------------------------------------

            struct Attributes
            {
                uint vertexID : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 viewRay : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);

                // View ray through this vertex, from the camera to the near plane.
                // Any reconstruction depth works because the fragment rescales
                // the ray by linearDepth / ray.z.
                output.viewRay = ComputeViewSpacePosition(output.uv, 1.0, UNITY_MATRIX_I_P);

                return output;
            }
        ENDHLSL

        // =====================================================================
        // Pass 0 - AO estimation
        // =====================================================================

        Pass
        {
            Name "VisionFog SSAO Estimation"

            HLSLPROGRAM
                #pragma vertex Vert
                #pragma fragment FragmentAO

                // IQ-style integer hash, per-pixel unique pattern rotation.
                float3 Hash3(float2 p)
                {
                    float3 s = float3(p, p.x + 61.7);
                    s = frac(s * 0.1031);
                    s += dot(s, s.zyx + 31.32);
                    return frac((s.xxy + s.yxx) * s.zyx);
                }

                float4 FragmentAO(Varyings input) : SV_Target
                {
                    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                    float2 uv = input.uv;

                    float rawDepth = SampleSceneDepth(uv);
                    float linearDepth = LinearEyeDepth(rawDepth, _ZBufferParams);

                    // Sky: nothing to occlude behind the far plane.
                    if (linearDepth >= _ProjectionParams.z * 0.98)
                        return 1.0;

                    int sampleCount = (int)_SSAOParams.w;
                    float radius = _SSAOParams.x;
                    float bias = _SSAOParams.z;

                    // Reconstruct the view-space position from the interpolated ray.
                    // Exact for every pixel, including the screen corners.
                    float3 viewPos = input.viewRay * (linearDepth / max(input.viewRay.z, 1e-4));

                    // Camera-facing normal from screen-space derivatives. The uv is
                    // top-origin (y grows downward), so the crossing order must be
                    // ddx x ddy to face the camera (URP uses ddy x ddx only because
                    // it flips uv.y first).
                    float3 normal = normalize(cross(ddx(viewPos), ddy(viewPos)));

                    // Per-pixel hash -> rotate the sample pattern in the tangent plane.
                    float angle = Hash3(uv * _ScaledScreenParams.xy).z * 6.2831853;

                    // Frisvad orthonormal basis, robust for every normal direction.
                    float sgn = normal.z >= 0.0 ? 1.0 : -1.0;
                    float a = -1.0 / (sgn + normal.z);
                    float b = normal.x * normal.y * a;
                    float3 T = float3(1.0 + sgn * normal.x * normal.x * a, sgn * b, -sgn * normal.x);
                    float3 B = float3(b, sgn + normal.y * normal.y * a, -normal.y);

                    float c = cos(angle);
                    float s = sin(angle);
                    float3 rotT = T * c + B * s;
                    float3 rotB = B * c - T * s;

                    float occ = 0.0;

                    for (int i = 0; i < 32; i++)
                    {
                        if (i >= sampleCount)
                            break;

                        // Golden-angle hemisphere in tangent space.
                        float u = (i + 0.5) / (float)sampleCount;
                        float phi = i * 2.39996323;
                        float r = sqrt(1.0 - u * u);
                        float3 dir = float3(cos(phi) * r, sin(phi) * r, u);

                        float sampleDist = radius * lerp(0.1, 1.0, u);
                        float3 samplePos = viewPos + (rotT * dir.x + rotB * dir.y + normal * dir.z) * sampleDist;

                        // Project the sample into screen space. The resulting UV is
                        // top-origin, matching the blit uv used for the depth taps.
                        float4 clipPos = mul(UNITY_MATRIX_P, float4(samplePos, 1.0));
                        if (clipPos.w < 1e-5)
                            continue;

                        float2 ndc = clipPos.xy / clipPos.w;
                        #if UNITY_UV_STARTS_AT_TOP
                        ndc.y = -ndc.y;
                        #endif
                        float2 sampleUV = saturate(ndc * 0.5 + 0.5);

                        float sampleDepth = LinearEyeDepth(SampleSceneDepth(sampleUV), _ZBufferParams);

                        // View-space depth of the sample point (positive in front).
                        float zDist = samplePos.z;
                        float dz = zDist - sampleDepth;

                        // Discard samples that leave the radius (sky samples are at
                        // the far plane, so they fail this range check too).
                        float rangeCheck = 1.0 - smoothstep(0.0, radius, abs(dz));

                        // The surface at the sample location is closer than the
                        // sample point -> the sample is blocked.
                        occ += step(sampleDepth, zDist - bias) * rangeCheck;
                    }

                    float ao = pow(saturate(1.0 - occ / (float)sampleCount), _SSAOParams.y);
                    return ao;
                }
            ENDHLSL
        }

        // =====================================================================
        // Pass 1 / 2 - Separable bilateral blur (direction from _BlurDirection)
        // =====================================================================

        Pass
        {
            Name "VisionFog SSAO Blur"

            HLSLPROGRAM
                #pragma vertex Vert
                #pragma fragment FragmentBlur

                float GaussianWeight(float distanceSq)
                {
                    return exp(-distanceSq * _SSAOBlurParams.x);
                }

                float BilateralDepthWeight(float centerDepth, float sampleDepth)
                {
                    return exp(-abs(centerDepth - sampleDepth) * _SSAOBlurParams.y);
                }

                float4 FragmentBlur(Varyings input) : SV_Target
                {
                    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                    float2 uv = input.uv;
                    float centerAO = SAMPLE_TEXTURE2D_X(_SsaoTex, sampler_LinearClamp, uv).r;
                    float centerDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);

                    int taps = (int)_SSAOBlurParams.w;
                    float2 offset = _SsaoTex_TexelSize.xy * _BlurDirection * _SSAOBlurParams.z;

                    float total = centerAO;
                    float weightSum = 1.0;

                    for (int i = 1; i <= 8; i++)
                    {
                        if (i > taps)
                            break;

                        float2 uvL = uv - offset * (float)i;
                        float2 uvR = uv + offset * (float)i;

                        float aoL = SAMPLE_TEXTURE2D_X(_SsaoTex, sampler_LinearClamp, uvL).r;
                        float aoR = SAMPLE_TEXTURE2D_X(_SsaoTex, sampler_LinearClamp, uvR).r;
                        float depthL = LinearEyeDepth(SampleSceneDepth(uvL), _ZBufferParams);
                        float depthR = LinearEyeDepth(SampleSceneDepth(uvR), _ZBufferParams);

                        float w = GaussianWeight((float)(i * i));
                        float wL = w * BilateralDepthWeight(centerDepth, depthL);
                        float wR = w * BilateralDepthWeight(centerDepth, depthR);

                        total += aoL * wL + aoR * wR;
                        weightSum += wL + wR;
                    }

                    return total / weightSum;
                }
            ENDHLSL
        }

        // =====================================================================
        // Pass 3 - Composite AO into the opaque scene color
        // =====================================================================

        Pass
        {
            Name "VisionFog SSAO Composite"

            HLSLPROGRAM
                #pragma vertex Vert
                #pragma fragment FragmentComposite

                float4 FragmentComposite(Varyings input) : SV_Target
                {
                    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                    float ao = SAMPLE_TEXTURE2D_X(_SsaoTex, sampler_LinearClamp, input.uv).r;
                    float3 color = SampleSceneColor(input.uv);
                    return float4(color * ao, 1.0);
                }
            ENDHLSL
        }
    }
}
