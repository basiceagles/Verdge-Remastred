Shader "Verdge/Volumetric Cloud Plane"
{
    // ============================================================================
    // Volumetric Cloud Plane
    //
    // SETUP
    // 1. Create a large horizontal Plane (or a Quad rotated to lie flat).
    // 2. Place it above the player. The plane is the BOTTOM of the cloud layer.
    // 3. Keep the camera below the plane.
    // 4. Assign a material using this shader.
    //
    // The shader marches upward from the plane into a cloud volume. It uses
    // the project's shared Bayer dithering and optional Distance Dither Fog.
    //
    // Requires the URP camera depth texture (PC_RPAsset has it enabled).
    // ============================================================================

    Properties
    {
        // ------------------------------------------------------------
        // Cloud appearance
        // ------------------------------------------------------------

        [Header(Clouds)]
        _CloudColor("Cloud Color", Color) = (0.82, 0.87, 0.95, 1)
        _CloudShadowColor("Cloud Shadow Color", Color) = (0.34, 0.40, 0.52, 1)
        _Opacity("Opacity", Range(0, 1)) = 1
        _Density("Density", Range(0, 1)) = 0.15
        _Haze("Haze", Range(0, 1)) = 0.04
        _Coverage("Coverage", Range(0, 1)) = 0.4
        _Softness("Edge Softness", Range(0.001, 1)) = 0.35
        _NoiseScale("Noise Scale", Float) = 0.07


        // ------------------------------------------------------------
        // Volume
        // ------------------------------------------------------------

        [Header(Volume)]
        _CloudHeight("Cloud Height (World Units)", Float) = 25
        _StepCount("Ray Steps", Range(4, 24)) = 12
        _MaxDistance("Max March Distance (World Units)", Float) = 200
        _EdgeSoftness("Vertical Edge Softness", Range(0.01, 0.5)) = 0.2


        // ------------------------------------------------------------
        // Wind
        // ------------------------------------------------------------

        [Header(Wind)]
        _WindDirection("Wind Direction", Vector) = (1, 0, 0.35, 0)
        _WindSpeed("Wind Speed (World Units per Second)", Float) = 2


        // ------------------------------------------------------------
        // Depth
        // ------------------------------------------------------------

        [Header(Depth)]
        _DepthFadeDistance("Depth Fade Distance (World Units)", Range(0.01, 100)) = 5


        // ------------------------------------------------------------
        // Dither
        // ------------------------------------------------------------

        [Header(Dither)]
        _DitherStrength("Cloud Dither Strength", Range(0, 0.5)) = 0.08
        _DitherScale("Cloud Dither Scale", Range(1, 4)) = 1


        // ------------------------------------------------------------
        // Distance dither fog
        // ------------------------------------------------------------

        [Header(Distance Fog)]
        [Toggle]
        _DistanceFogEnabled("Distance Fog Enabled", Float) = 1

        _DistanceFogDitherScale("Distance Fog Dither Scale", Range(1, 4)) = 1
        _DistanceFogDitherBias("Distance Fog Dither Bias", Float) = 0
    }


    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "UniversalMaterialType" = "Unlit"
        }

        LOD 300


        Pass
        {
            Name "VolumetricClouds"

            Tags
            {
                "LightMode" = "UniversalForward"
            }

            // Premultiplied alpha: cloud color is already weighted by coverage.
            Blend One OneMinusSrcAlpha

            ZWrite Off
            ZTest LEqual
            Cull Off


            HLSLPROGRAM

            #pragma target 4.5

            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile_instancing


            // ------------------------------------------------------------
            // URP
            // ------------------------------------------------------------

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"


            // ------------------------------------------------------------
            // Shared Distance Dither Fog libraries
            // ------------------------------------------------------------

            #include "CommonFog.hlsl"

            #include "Bayer4x4.hlsl"


            // ------------------------------------------------------------
            // Material
            // ------------------------------------------------------------

            CBUFFER_START(UnityPerMaterial)

                float4 _CloudColor;
                float4 _CloudShadowColor;
                float _Opacity;
                float _Density;
                float _Haze;
                float _Coverage;
                float _Softness;
                float _NoiseScale;

                float _CloudHeight;
                float _StepCount;
                float _MaxDistance;
                float _EdgeSoftness;

                float4 _WindDirection;
                float _WindSpeed;

                float _DepthFadeDistance;

                float _DitherStrength;
                float _DitherScale;
                float _DistanceFogEnabled;
                float _DistanceFogDitherScale;
                float _DistanceFogDitherBias;

            CBUFFER_END


            // ------------------------------------------------------------
            // Structures
            // ------------------------------------------------------------

            struct Attributes
            {
                float4 positionOS : POSITION;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };


            struct Varyings
            {
                float4 positionCS : SV_POSITION;

                float3 positionWS : TEXCOORD0;

                float4 screenPosition : TEXCOORD1;

                UNITY_VERTEX_INPUT_INSTANCE_ID

                UNITY_VERTEX_OUTPUT_STEREO
            };


            // ------------------------------------------------------------
            // Vertex
            // ------------------------------------------------------------

            Varyings Vert(Attributes input)
            {
                Varyings output;

                UNITY_SETUP_INSTANCE_ID(input);

                UNITY_TRANSFER_INSTANCE_ID(input, output);

                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);


                float3 positionWS =
                    TransformObjectToWorld(
                        input.positionOS.xyz
                    );


                output.positionWS =
                    positionWS;


                output.positionCS =
                    TransformWorldToHClip(
                        positionWS
                    );


                output.screenPosition =
                    ComputeScreenPos(
                        output.positionCS
                    );


                return output;
            }


            // ------------------------------------------------------------
            // Procedural 3D noise
            // ------------------------------------------------------------

            float CloudHash31(float3 p)
            {
                p = frac(p * 0.1031);

                p += dot(
                    p,
                    p.yzx + 33.33
                );

                return frac(
                    (p.x + p.y) * p.z
                );
            }


            float CloudValueNoise3D(float3 p)
            {
                float3 cell =
                    floor(p);

                float3 localPos =
                    frac(p);


                localPos =
                    localPos * localPos *
                    (3.0 - 2.0 * localPos);


                float n000 = CloudHash31(cell + float3(0.0, 0.0, 0.0));
                float n100 = CloudHash31(cell + float3(1.0, 0.0, 0.0));
                float n010 = CloudHash31(cell + float3(0.0, 1.0, 0.0));
                float n110 = CloudHash31(cell + float3(1.0, 1.0, 0.0));

                float n001 = CloudHash31(cell + float3(0.0, 0.0, 1.0));
                float n101 = CloudHash31(cell + float3(1.0, 0.0, 1.0));
                float n011 = CloudHash31(cell + float3(0.0, 1.0, 1.0));
                float n111 = CloudHash31(cell + float3(1.0, 1.0, 1.0));


                float nx00 = lerp(n000, n100, localPos.x);
                float nx10 = lerp(n010, n110, localPos.x);
                float nx01 = lerp(n001, n101, localPos.x);
                float nx11 = lerp(n011, n111, localPos.x);

                float nxy0 = lerp(nx00, nx10, localPos.y);
                float nxy1 = lerp(nx01, nx11, localPos.y);


                return lerp(
                    nxy0,
                    nxy1,
                    localPos.z
                );
            }


            float CloudFBM(float3 p)
            {
                float value = 0.0;

                float amplitude = 0.5;


                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    value +=
                        amplitude *
                        CloudValueNoise3D(p);


                    p =
                        p * 2.03 +
                        float3(17.1, 9.2, 13.7);


                    amplitude *= 0.5;
                }


                // Total amplitude is 0.5 + 0.25 + 0.125 = 0.875.
                return value / 0.875;
            }


            // ------------------------------------------------------------
            // Depth fade
            // ------------------------------------------------------------

            float CloudDepthFade(float4 screenPosition)
            {
                float2 screenUV =
                    screenPosition.xy /
                    screenPosition.w;


                float sceneDepth =
                    SampleSceneDepth(
                        screenUV
                    );


                float sceneEyeDepth =
                    LinearEyeDepth(
                        sceneDepth,
                        _ZBufferParams
                    );


                float surfaceEyeDepth =
                    LinearEyeDepth(
                        screenPosition.z /
                        screenPosition.w,
                        _ZBufferParams
                    );


                float depthDifference =
                    max(
                        sceneEyeDepth -
                        surfaceEyeDepth,
                        0.0
                    );


                return saturate(
                    depthDifference /
                    max(_DepthFadeDistance, 0.001)
                );
            }


            // ------------------------------------------------------------
            // Fragment
            // ------------------------------------------------------------

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(
                    input
                );


                // ----------------------------------------------------
                // Soft intersection fade.
                // ----------------------------------------------------

                float depthFade =
                    CloudDepthFade(
                        input.screenPosition
                    );


                if (depthFade <= 0.0001)
                {
                    return half4(0, 0, 0, 0);
                }


                // ----------------------------------------------------
                // Optional shared distance fog dither.
                //
                // The fog globals are only valid when a
                // DistanceFogController is present. If it is absent,
                // start and end are both zero, so the effect is skipped.
                // ----------------------------------------------------

                float distanceFogEnabled =
                    _DistanceFogEnabled *
                    step(
                        _DistanceFogStart + 0.001,
                        _DistanceFogEnd
                    );


                ApplyDistanceFogDither(
                    input.positionWS,
                    input.positionCS,
                    distanceFogEnabled,
                    _DistanceFogDitherScale,
                    _DistanceFogDitherBias
                );


                // ----------------------------------------------------
                // View ray.
                // ----------------------------------------------------

                float3 cameraPositionWS =
                    GetCameraPositionWS();


                float3 toSurface =
                    input.positionWS -
                    cameraPositionWS;


                float distanceToSurface =
                    length(toSurface);


                float3 rayDirection =
                    toSurface /
                    max(distanceToSurface, 0.0001);


                // The cloud volume is above the plane. If the camera
                // is above it, or looking down, there is nothing to draw.
                if (rayDirection.y <= 0.001)
                {
                    return half4(0, 0, 0, 0);
                }


                // ----------------------------------------------------
                // Screen-space dither.
                //
                // Reuses the same Bayer helper as the project's fog
                // shaders. A small amount is added to the cloud coverage
                // so the layer matches the dithered fog style.
                // ----------------------------------------------------

                float bayer =
                    DistanceFog_Bayer4x4Scaled(
                        input.positionCS.xy,
                        _DitherScale
                    );


                float coverage =
                    min(
                        saturate(
                            _Coverage +
                            (bayer - 0.5) *
                            _DitherStrength
                        ),
                        0.9998
                    );


                float coverageEnd =
                    min(
                        coverage +
                        max(_Softness, 0.001),
                        0.9999
                    );


                // ----------------------------------------------------
                // Ray march.
                // ----------------------------------------------------

                int steps =
                    (int)clamp(
                        _StepCount,
                        4.0,
                        24.0
                    );


                float cloudHeight =
                    max(_CloudHeight, 0.001);


                float maxMarchDistance =
                    max(_MaxDistance, 0.001);


                float marchDistance =
                    min(
                        maxMarchDistance,
                        cloudHeight /
                        max(rayDirection.y, 0.001)
                    );


                float stepLength =
                    marchDistance /
                    steps;


                // Per-pixel offset hides visible marching bands.
                float rayOffset =
                    bayer *
                    stepLength;


                float baseY =
                    input.positionWS.y;


                float3 windOffset =
                    _WindDirection.xyz *
                    (_Time.y * _WindSpeed);


                float edgeSoftness =
                    clamp(
                        _EdgeSoftness,
                        0.001,
                        0.5
                    );


                float transmittance = 1.0;

                float3 scatteredLight = 0.0;


                [loop]
                for (int i = 0; i < 24; i++)
                {
                    if (i >= steps || transmittance < 0.01)
                    {
                        break;
                    }


                    float t =
                        rayOffset +
                        (i + 0.5) *
                        stepLength;


                    float3 samplePosition =
                        input.positionWS +
                        rayDirection * t;


                    float height01 =
                        saturate(
                            (samplePosition.y - baseY) /
                            cloudHeight
                        );


                    float verticalFade =
                        smoothstep(
                            0.0,
                            edgeSoftness,
                            height01
                        )
                        *
                        (
                            1.0 -
                            smoothstep(
                                1.0 - edgeSoftness,
                                1.0,
                                height01
                            )
                        );


                    float3 noisePosition =
                        (samplePosition + windOffset) *
                        _NoiseScale;


                    float noise =
                        CloudFBM(noisePosition);


                    float cloudDensity =
                        smoothstep(
                            coverage,
                            coverageEnd,
                            noise
                        );


                    float density =
                        (_Haze + cloudDensity) *
                        verticalFade;


                    // Fade out near the max march distance so grazing
                    // rays do not end on a hard volume cut.
                    density *=
                        1.0 -
                        smoothstep(
                            maxMarchDistance * 0.8,
                            maxMarchDistance,
                            t
                        );


                    if (density <= 0.0001)
                    {
                        continue;
                    }


                    float extinction =
                        density *
                        _Density;


                    float stepTransmittance =
                        exp(
                            -extinction *
                            stepLength
                        );


                    // Darker at the bottom, brighter toward the top.
                    float light =
                        saturate(
                            0.15 +
                            height01 * 0.65 +
                            noise * 0.2
                        );


                    float3 cloudColor =
                        lerp(
                            _CloudShadowColor.rgb,
                            _CloudColor.rgb,
                            light
                        );


                    scatteredLight +=
                        transmittance *
                        (1.0 - stepTransmittance) *
                        cloudColor;


                    transmittance *=
                        stepTransmittance;
                }


                float alpha =
                    (1.0 - transmittance) *
                    depthFade *
                    _Opacity;


                scatteredLight *=
                    depthFade *
                    _Opacity;


                return half4(
                    scatteredLight,
                    saturate(alpha)
                );
            }

            ENDHLSL
        }
    }

    FallBack Off
}
