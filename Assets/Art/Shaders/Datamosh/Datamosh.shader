Shader "Hidden/Datamosh"
{
    Properties
    {
        _BlitTexture("Source", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "Datamosh"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BlitTexture);
            SAMPLER(sampler_BlitTexture);

            TEXTURE2D(_CameraMotionVectorsTexture);
            SAMPLER(sampler_CameraMotionVectorsTexture);

            TEXTURE2D(_PreviousFrameTex);
            SAMPLER(sampler_PreviousFrameTex);

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
                float _BlockSize;
                float _NoiseScale;
                float _NoiseSpeed;
                float _SmearThreshold;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                output.uv = float2((vertexID << 1) & 2, vertexID & 2);
                output.positionCS = float4(output.uv * 2.0 - 1.0, 0.0, 1.0);
                return output;
            }

            float Hash(float2 p)
            {
                float h = dot(p, float2(127.1, 311.7));
                return frac(sin(h) * 43758.5453123);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half4 currentColor = SAMPLE_TEXTURE2D(_BlitTexture, sampler_BlitTexture, uv);

                float2 motionVec = SAMPLE_TEXTURE2D(
                    _CameraMotionVectorsTexture,
                    sampler_CameraMotionVectorsTexture,
                    uv
                ).rg;

                float motionLength = length(motionVec);
                float shouldSmear = step(_SmearThreshold, motionLength);

                float2 blockSize = float2(_BlockSize, _BlockSize);
                float2 blockCoord = floor(uv * _ScreenParams.xy / blockSize);

                float2 blockMotion = motionVec * shouldSmear * _Intensity;

                float2 noiseOffset = float2(
                    Hash(blockCoord + _Time.y * _NoiseSpeed * 0.7) - 0.5,
                    Hash(blockCoord + _Time.y * _NoiseSpeed * 0.7 + 31.7) - 0.5
                ) * _NoiseScale * shouldSmear * 2.0;

                float2 warpedUV = uv - blockMotion * 0.5 + noiseOffset;
                warpedUV = clamp(warpedUV, 0.001, 0.999);

                half4 previousColor = SAMPLE_TEXTURE2D(_PreviousFrameTex, sampler_PreviousFrameTex, warpedUV);

                float blendFactor = _Intensity * shouldSmear;
                half4 result = lerp(currentColor, previousColor, blendFactor);

                result.rgb *= 1.0 + shouldSmear * 0.03 * (1.0 - _Intensity * 0.5);

                return result;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Copy"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragCopy

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BlitTexture);
            SAMPLER(sampler_BlitTexture);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                output.uv = float2((vertexID << 1) & 2, vertexID & 2);
                output.positionCS = float4(output.uv * 2.0 - 1.0, 0.0, 1.0);
                return output;
            }

            half4 FragCopy(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D(_BlitTexture, sampler_BlitTexture, input.uv);
            }
            ENDHLSL
        }
    }
}
