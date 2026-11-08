Shader "Verdge/Gradient Skybox"
{
    // ============================================================================
    // Gradient Skybox
    //
    // Keeps the normal sky color overhead, then darkens toward the bottom of
    // the world. This lets the existing dither fog fade objects into the sky
    // color while also creating a dark, fading-in effect when looking down.
    //
    // SETUP
    // 1. Create a Material using this shader.
    // 2. Assign it to Lighting > Environment > Skybox Material.
    // 3. Make sure the camera Clear Flags is set to Skybox.
    // ============================================================================

    Properties
    {
        [Header(Sky Gradient)]
        _TopColor("Top / Normal Sky Color", Color) = (0.2547, 0.2547, 0.2547, 1)
        _BottomColor("Bottom Dark Color", Color) = (0.02, 0.02, 0.02, 1)

        _HorizonStart("Horizon Start", Range(-1, 1)) = -0.5
        _HorizonEnd("Horizon End", Range(-1, 1)) = 0.5
        _Falloff("Gradient Falloff", Range(0.1, 8)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }

        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TopColor;
                float4 _BottomColor;
                float _HorizonStart;
                float _HorizonEnd;
                float _Falloff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;

                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS =
                    TransformObjectToHClip(input.positionOS.xyz);

                output.direction =
                    input.positionOS.xyz;

                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 direction =
                    normalize(input.direction);

                float start =
                    min(_HorizonStart, _HorizonEnd);

                float end =
                    max(_HorizonStart, _HorizonEnd);


                // 0 = bottom color, 1 = top color.
                float height =
                    saturate(
                        (direction.y - start) /
                        max(end - start, 0.0001)
                    );


                // Smooth the horizon transition, then bias it if needed.
                height =
                    smoothstep(0.0, 1.0, height);

                height =
                    pow(height, _Falloff);


                float3 color =
                    lerp(
                        _BottomColor.rgb,
                        _TopColor.rgb,
                        height
                    );

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
