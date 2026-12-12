using System.Reflection;
using Resonance.Core;
using Resonance.Foundation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VContainer;

namespace Resonance.UI
{
    [RequireComponent(typeof(Volume))]
    public sealed class FusionPostEffects : MonoBehaviour
    {
        private static readonly FieldInfo RendererData = typeof(UniversalRenderPipelineAsset)
            .GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);
        private Volume volume;

        private void OnEnable()
        {
            volume = GetComponent<Volume>();
            EventBus.Subscribe<PostEffectChangedEvent>(Apply);
            var settings = RuntimeScope.Root.Container.Resolve<ProjectConfigRoot>().RuntimeSettings;
            if (settings == null) return;
            bool Enabled(string key) => settings.GetSettingOf(key) is true;
            Apply(new PostEffectChangedEvent(Enabled("CrAberration"), false, Enabled("Bloom"),
                Enabled("SSAO"), Enabled("动态模糊")));
        }

        private void OnDisable() => EventBus.Unsubscribe<PostEffectChangedEvent>(Apply);

        private void Apply(PostEffectChangedEvent settings)
        {
            if (volume.sharedProfile != null)
            {
                var profile = volume.profile;
                if (profile.TryGet<Bloom>(out var bloom)) bloom.active = settings.Bloom;
                if (profile.TryGet<ChromaticAberration>(out var chroma)) chroma.active = settings.ChromaticAberration;
                if (profile.TryGet<MotionBlur>(out var motion)) motion.active = settings.MotionBlur;
            }

            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline) ||
                !(RendererData?.GetValue(pipeline) is ScriptableRendererData[] renderers)) return;

            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                foreach (var feature in renderer.rendererFeatures)
                {
                    if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion" ||
                        feature.isActive == settings.Ssao) continue;
                    feature.SetActive(settings.Ssao);
                    renderer.SetDirty();
                }
            }
        }
    }
}
