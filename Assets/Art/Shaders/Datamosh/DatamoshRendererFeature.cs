using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

public class DatamoshRendererFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class Settings
    {
        public RenderPassEvent renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

        [Range(0f, 1f)]
        public float intensity = 0.5f;

        [Range(4f, 64f)]
        public float blockSize = 16f;

        [Range(0.001f, 0.1f)]
        public float noiseScale = 0.02f;

        [Range(0f, 5f)]
        public float noiseSpeed = 1.0f;

        [Range(0f, 1f)]
        public float smearThreshold = 0.1f;
    }

    public Settings settings = new Settings();
    private DatamoshPass _pass;

    public override void Create()
    {
        if (_pass == null || _pass.Material == null)
        {
            _pass = new DatamoshPass(settings);
        }
        _pass.renderPassEvent = settings.renderPassEvent;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_pass.Material == null) return;
        if (renderingData.cameraData.cameraType == CameraType.Preview) return;

        _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Motion);
        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        _pass?.Cleanup();
    }

    class DatamoshPass : ScriptableRenderPass
    {
        private const int k_DatamoshPass = 0;
        private const int k_CopyPass = 1;

        private static readonly int s_Intensity = Shader.PropertyToID("_Intensity");
        private static readonly int s_BlockSize = Shader.PropertyToID("_BlockSize");
        private static readonly int s_NoiseScale = Shader.PropertyToID("_NoiseScale");
        private static readonly int s_NoiseSpeed = Shader.PropertyToID("_NoiseSpeed");
        private static readonly int s_SmearThreshold = Shader.PropertyToID("_SmearThreshold");
        private static readonly int s_PrevFrame = Shader.PropertyToID("_PreviousFrameTex");

        private readonly Settings _settings;
        private readonly ProfilingSampler _profilingSampler;

        private Material _material;
        private RTHandle _prevFrameRT;
        private int _cachedWidth;
        private int _cachedHeight;
        private bool _hasPreviousFrame;

        public Material Material => _material;

        public DatamoshPass(Settings settings)
        {
            _settings = settings;
            _profilingSampler = new ProfilingSampler("Datamosh");
            EnsureMaterial();
        }

        private void EnsureMaterial()
        {
            if (_material != null) return;
            var shader = Shader.Find("Hidden/Datamosh");
            if (shader != null)
                _material = CoreUtils.CreateEngineMaterial(shader);
        }

        private void EnsurePrevFrame(int width, int height)
        {
            if (_prevFrameRT != null && _cachedWidth == width && _cachedHeight == height)
                return;

            _prevFrameRT?.Release();

            var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGBHalf, 0)
            { sRGB = false, enableRandomWrite = false };

            _prevFrameRT = RTHandles.Alloc(desc, name: "_DatamoshPrev");
            _ = _prevFrameRT.rt;
            _cachedWidth = width;
            _cachedHeight = height;
            _hasPreviousFrame = false;
        }

        public override void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescriptor)
        {
            EnsureMaterial();
            var desc = cameraTextureDescriptor;
            desc.depthBufferBits = 0;
            desc.colorFormat = RenderTextureFormat.ARGBHalf;
            EnsurePrevFrame(desc.width, desc.height);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (_material == null) return;
            if (!Input.GetKey(KeyCode.T)) return;

            var resourceData = frameData.Get<UniversalResourceData>();
            var source = resourceData.activeColorTexture;
            var desc = source.GetDescriptor(renderGraph);

            var prevFrameHandle = renderGraph.ImportTexture(_prevFrameRT);

            if (!_hasPreviousFrame)
            {
                _hasPreviousFrame = true;

                _material.SetTexture(s_PrevFrame, (Texture)_prevFrameRT);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>(
                    "Datamosh Seed Prev Frame", out var passData))
                {
                    builder.SetRenderAttachment(prevFrameHandle, 0, AccessFlags.ReadWrite);
                    builder.UseTexture(source, AccessFlags.Read);
                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, source,
                            new Vector4(1f, 1f, 0f, 0f), _material, k_CopyPass);
                    });
                }
                return;
            }

            var tempDesc = new TextureDesc(desc.width, desc.height, false)
            {
                colorFormat = desc.colorFormat,
                name = "_DatamoshTemp",
                clearBuffer = false,
                msaaSamples = MSAASamples.None,
            };
            var tempHandle = renderGraph.CreateTexture(tempDesc);

            _material.SetFloat(s_Intensity, _settings.intensity);
            _material.SetFloat(s_BlockSize, _settings.blockSize);
            _material.SetFloat(s_NoiseScale, _settings.noiseScale);
            _material.SetFloat(s_NoiseSpeed, _settings.noiseSpeed);
            _material.SetFloat(s_SmearThreshold, _settings.smearThreshold);
            _material.SetTexture(s_PrevFrame, (Texture)_prevFrameRT);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>(
                "Datamosh Effect", out var datamoshData, _profilingSampler))
            {
                builder.SetRenderAttachment(tempHandle, 0, AccessFlags.ReadWrite);
                builder.UseTexture(source, AccessFlags.Read);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                {
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, _material,
                        k_DatamoshPass, MeshTopology.Triangles, 3, 0, null);
                });
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>(
                "Datamosh Blit To Screen", out var copyData))
            {
                builder.SetRenderAttachment(source, 0, AccessFlags.ReadWrite);
                builder.UseTexture(tempHandle, AccessFlags.Read);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                {
                    Blitter.BlitTexture(ctx.cmd, tempHandle,
                        new Vector4(1f, 1f, 0f, 0f), _material, k_CopyPass);
                });
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>(
                "Datamosh Save Previous Frame", out var prevData))
            {
                builder.SetRenderAttachment(prevFrameHandle, 0, AccessFlags.ReadWrite);
                builder.UseTexture(tempHandle, AccessFlags.Read);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                {
                    Blitter.BlitTexture(ctx.cmd, tempHandle,
                        new Vector4(1f, 1f, 0f, 0f), _material, k_CopyPass);
                });
            }
        }

        public void Cleanup()
        {
            _prevFrameRT?.Release();
            _prevFrameRT = null;
            CoreUtils.Destroy(_material);
            _material = null;
        }

        class PassData { }
    }
}
