using Resonance.Anomaly;
using Resonance.Combat;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Resonance.Multiplayer.Fusion
{
    public sealed partial class FusionSandboxArena
    {
        [SerializeField] private AssetReferenceT<ResonanceConfig> resonanceRulesReference;
        [SerializeField] private AssetReferenceT<GravityConfig> gravityRulesReference;
        [SerializeField] private AssetReferenceT<GroundFireConfig> groundFireRulesReference;
        [SerializeField] private AssetReferenceT<RobotConfig> robotRulesReference;
        [SerializeField] private AssetReferenceT<SupplyConfig> supplyRulesReference;
        [SerializeField] private AssetReferenceT<MeteoriteConfig> meteoriteRulesReference;
        [SerializeField] private AssetReferenceT<WeaponDefinition> primaryWeaponReference;
        private IFusionMatchRuntime matchRuntime;

        private void BindConfigurations()
        {
            matchRuntime = Runner.GetComponent<FusionRunnerMatchRules>()?.Runtime;
            resonanceRules = FindConfiguration(resonanceRulesReference);
            gravityRules = FindConfiguration(gravityRulesReference);
            groundFireRules = FindConfiguration(groundFireRulesReference);
            robotRules = FindConfiguration(robotRulesReference);
            supplyRules = FindConfiguration(supplyRulesReference);
            meteoriteRules = FindConfiguration(meteoriteRulesReference);
            if (UsesMap)
            {
                BindMeteorite();
                BindBotCovers();
            }
            primaryWeapon = FindConfiguration(primaryWeaponReference);
        }

        private T FindConfiguration<T>(AssetReferenceT<T> reference) where T : ScriptableObject =>
            reference == null ? null : matchRuntime?.FindConfiguration<T>(reference.AssetGUID);
    }
}
