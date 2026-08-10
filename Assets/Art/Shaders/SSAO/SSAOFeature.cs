using UnityEngine;

using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// A custom screen-space ambient occlusion renderer feature for URP.
///
/// The pipeline copies the opaque scene into _CameraOpaqueTexture and the depth
/// into _CameraDepthTexture before this pass runs, so the AO pass can estimate
/// occlusion and the composite pass can darken the opaque scene color before
/// the transparents are drawn.
///
/// The view ray is interpolated from the far-plane clip corners of the
/// fullscreen triangle (see SSAO.shader), which keeps the AO correct all the
/// way to the screen corners and edges, unlike the built-in SSAO.
///
/// Setup:
///     1. Add this component to the URP Renderer asset's feature list.
///     2. Make sure the URP asset has Depth Texture and Opaque Texture enabled
///        (both are already enabled on PC_RPAsset.asset).
/// </summary>
public sealed class SSAOFeature : ScriptableRendererFeature
{
    // ========================================================================
    // SETTINGS
    // ========================================================================

    [System.Serializable]
    public sealed class Settings
    {
        [Header("Ambient Occlusion")]

        [Tooltip("World-space radius of the occlusion samples.")]
        [Min(0.0f)]
        public float radius = 0.5f;

        [Tooltip("Multiplier applied to the final AO value.")]
        [Min(0.0f)]
        public float intensity = 1.5f;

        [Tooltip("Depth bias that reduces self-shadowing noise.")]
        [Range(0.0f, 0.1f)]
        public float bias = 0.02f;

        [Tooltip("Number of occlusion samples per pixel.")]
        [Range(4, 32)]
        public int sampleCount = 12;

        [Tooltip("AO buffer resolution divisor (2 = half resolution).")]
        [Range(1, 4)]
        public int downsample = 2;

        [Header("Blur")]

        public bool blurEnabled = true;

        [Tooltip("Number of horizontal + vertical blur pairs.")]
        [Range(1, 4)]
        public int blurPasses = 2;

        [Tooltip("Number of taps in each blur direction.")]
        [Range(1, 5)]
        public int blurTaps = 2;

        [Tooltip("Distance between blur taps in texels.")]
        [Range(0.1f, 4.0f)]
        public float blurSpread = 1.5f;

        [Tooltip("Bilateral depth weight: higher keeps edges sharper.")]
        [Range(0.0f, 10.0f)]
        public float blurSharpness = 3.0f;
    }


    // ========================================================================
    // FEATURE
    // ========================================================================

    [SerializeField]
    private Settings settings = new Settings();

    private SSAOPass pass;


    public override void Create()
    {
        pass = new SSAOPass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (pass == null || !pass.Setup(ref renderingData, settings))
            return;

        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        if (pass != null)
        {
            pass.Release();
            pass = null;
        }

        base.Dispose(disposing);
    }


    // ========================================================================
    // PASS
    // ========================================================================

    private sealed class SSAOPass : ScriptableRenderPass
    {
        private const string ShaderName = "Hidden/VisionFog/SSAO";

        private const int PassAO = 0;
        private const int PassBlur = 1;
        private const int PassComposite = 2;

        private static readonly int SsaoTexID = Shader.PropertyToID("_SsaoTex");
        private static readonly int SSAOParamsID = Shader.PropertyToID("_SSAOParams");
        private static readonly int SSAOBlurParamsID = Shader.PropertyToID("_SSAOBlurParams");
        private static readonly int BlurDirectionID = Shader.PropertyToID("_BlurDirection");

        private static readonly ProfilingSampler ProfilingSampler =
            new ProfilingSampler("VisionFog SSAO");

        private Material material;
        private Settings settings;


        public SSAOPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        }

        /// <summary>
        /// Returns true when the pass should be enqueued for this camera.
        /// </summary>
        public bool Setup(ref RenderingData renderingData, Settings settings)
        {
            this.settings = settings;

            if (settings.radius <= 0.0f || settings.intensity <= 0.0f)
                return false;

            Camera camera = renderingData.cameraData.camera;

            // Only for gameplay and editor scene-view cameras, and only
            // perspective (the view-ray reconstruction in SSAO.shader assumes a
            // perspective projection). SceneView is allowed so the AO can be
            // inspected while iterating in the editor.
            if (camera.cameraType != CameraType.Game &&
                camera.cameraType != CameraType.SceneView)
                return false;

            if (camera.orthographic)
                return false;

            if (material == null)
            {
                Shader shader = Shader.Find(ShaderName);
                if (shader == null)
                    return false;

                material = CoreUtils.CreateEngineMaterial(shader);
            }

            return true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            TextureHandle depthTexture = resourceData.cameraDepthTexture;
            TextureHandle opaqueTexture = resourceData.cameraOpaqueTexture;
            TextureHandle colorTexture = resourceData.activeColorTexture;

            if (!cameraData.requiresDepthTexture || !cameraData.requiresOpaqueTexture)
                return;

            if (!depthTexture.IsValid() || !opaqueTexture.IsValid() || !colorTexture.IsValid())
                return;

            int downsample = Mathf.Max(1, settings.downsample);
            int sampleCount = Mathf.Clamp(settings.sampleCount, 4, 32);
            int blurPasses = Mathf.Clamp(settings.blurPasses, 1, 4);
            int blurTaps = Mathf.Clamp(settings.blurTaps, 1, 5);

            // AO + blur buffers at a reduced resolution.
            TextureDesc aoDesc = renderGraph.GetTextureDesc(colorTexture);
            aoDesc.name = "VisionFog SSAO AO";
            aoDesc.width = Mathf.Max(1, aoDesc.width / downsample);
            aoDesc.height = Mathf.Max(1, aoDesc.height / downsample);
            aoDesc.depthBufferBits = DepthBits.None;
            aoDesc.msaaSamples = MSAASamples.None;
            aoDesc.format = GraphicsFormat.R16_SFloat;
            aoDesc.clearBuffer = false;

            TextureHandle aoTexture = renderGraph.CreateTexture(aoDesc);

            TextureDesc blurDesc = aoDesc;
            blurDesc.name = "VisionFog SSAO Blur";
            TextureHandle blurTexture = renderGraph.CreateTexture(blurDesc);

            // Upload settings for this camera (multi-camera safe).
            material.SetVector(SSAOParamsID,
                new Vector4(settings.radius, settings.intensity, settings.bias, sampleCount));
            material.SetVector(SSAOBlurParamsID,
                new Vector4(1.0f / 8.0f, settings.blurSharpness, settings.blurSpread, blurTaps));

            using (IUnsafeRenderGraphBuilder builder = renderGraph.AddUnsafePass<PassData>(
                       "VisionFog SSAO", out PassData passData, ProfilingSampler))
            {
                builder.AllowGlobalStateModification(true);
                builder.AllowPassCulling(false);

                passData.material = material;
                passData.aoTexture = aoTexture;
                passData.blurTexture = blurTexture;
                passData.depthTexture = depthTexture;
                passData.opaqueTexture = opaqueTexture;
                passData.colorTexture = colorTexture;
                passData.blurEnabled = settings.blurEnabled;
                passData.blurPasses = blurPasses;

                builder.UseTexture(aoTexture, AccessFlags.ReadWrite);
                builder.UseTexture(blurTexture, AccessFlags.ReadWrite);
                builder.UseTexture(depthTexture, AccessFlags.Read);
                builder.UseTexture(opaqueTexture, AccessFlags.Read);
                builder.UseTexture(colorTexture, AccessFlags.Write);

                builder.SetRenderFunc(static (PassData data, UnsafeGraphContext context) =>
                {
                    CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);

                    // Estimate AO into the downsampled buffer.
                    Blitter.BlitCameraTexture(cmd, data.aoTexture, data.aoTexture,
                        RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store,
                        data.material, PassAO);

                    // Ping-pong the bilateral blur over the AO buffer. Every blur
                    // blit samples _SsaoTex, so the global must point at the blit's
                    // source texture (ao for H, blur for V).
                    cmd.SetGlobalTexture(SsaoTexID, data.aoTexture);

                    if (data.blurEnabled)
                    {
                        for (int i = 0; i < data.blurPasses; i++)
                        {
                            data.material.SetVector(BlurDirectionID, new Vector2(1.0f, 0.0f));
                            Blitter.BlitCameraTexture(cmd, data.aoTexture, data.blurTexture,
                                RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store,
                                data.material, PassBlur);

                            data.material.SetVector(BlurDirectionID, new Vector2(0.0f, 1.0f));
                            cmd.SetGlobalTexture(SsaoTexID, data.blurTexture);
                            Blitter.BlitCameraTexture(cmd, data.blurTexture, data.aoTexture,
                                RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store,
                                data.material, PassBlur);
                        }

                        cmd.SetGlobalTexture(SsaoTexID, data.aoTexture);
                    }

                    // Composite the AO into the opaque scene color.
                    Blitter.BlitCameraTexture(cmd, data.aoTexture, data.colorTexture,
                        RenderBufferLoadAction.Load, RenderBufferStoreAction.Store,
                        data.material, PassComposite);
                });
            }
        }

        public void Release()
        {
            if (material != null)
            {
                CoreUtils.Destroy(material);
                material = null;
            }
        }

        private sealed class PassData
        {
            public Material material;
            public TextureHandle aoTexture;
            public TextureHandle blurTexture;
            public TextureHandle depthTexture;
            public TextureHandle opaqueTexture;
            public TextureHandle colorTexture;
            public bool blurEnabled;
            public int blurPasses;
        }
    }
}
