using System.Linq;
using Resonance.Actors;
using Resonance.Combat;
using Resonance.Core;
using Resonance.Foundation;
using Resonance.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Resonance.Editor
{
    public static partial class FusionPresentationMigration
    {
        public static void RestoreMouseLook()
        {
            var config = ProjectConfigRoot.Instance;
            var actor = (GameObject)config.factions.Team1PlayerPrefab.editorAsset;
            using var source = new SerializedObject(actor.GetComponentInChildren<PlayerLocomotionController>(true));
            var look = source.FindProperty("mouseLook");
            using var settings = new SerializedObject(config.mouseLookSettings);
            settings.FindProperty("clampPitch").boolValue = look.FindPropertyRelative("clampVerticalRotation").boolValue;
            settings.FindProperty("pitchLimits").vector2Value = new Vector2(
                look.FindPropertyRelative("MinimumX").floatValue, look.FindPropertyRelative("MaximumX").floatValue);
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        public static void BindCameraFeedback(GameObject original, GameObject root)
        {
            var config = ProjectConfigRoot.Instance;
            var actor = (GameObject)config.factions.Team1PlayerPrefab.editorAsset;
            var motion = actor.GetComponentInChildren<CameraMotionRig>(true);
            var locomotion = actor.GetComponentInChildren<PlayerLocomotionController>(true);
            var scope = actor.GetComponentInChildren<SniperScopeOverlay>(true);
            var overlay = original.GetComponentInChildren<ScopeOverlay>(true);
            var target = (GameObject)CloneReference(original, root, overlay.gameObject);
            target.SetActive(overlay.gameObject.activeSelf);
            var feedback = GetOrAdd<FusionCameraFeedback>(root);
            using var data = new SerializedObject(feedback);
            SetReference(data, "motion", motion.motionSettings);
            float height = locomotion.CameraRoot.localPosition.y;
            data.FindProperty("standingHeight").floatValue = height;
            data.FindProperty("crouchedHeight").floatValue =
                height - (actor.GetComponent<CharacterController>().height - locomotion.crouchHeight);
            data.FindProperty("crouchDuration").floatValue = locomotion.crouchTransitionSpeed;
            data.FindProperty("slideTilt").floatValue = locomotion.slideCameraTiltAngle;
            SetReference(data, "scopeTexture", scope.ScopeTexture);
            SetReference(data, "scopeAlpha", CloneReference(original, root, overlay.scopeAlpha));
            SetReference(data, "scopeContent", CloneReference(original, root, overlay.content));
            SetReference(data, "scopeImage", CloneReference(original, root, overlay.scopeImage));
            data.FindProperty("scopedWeapon").intValue = scope.GetComponent<FirearmController>().WeaponID;
            data.FindProperty("scopeDuration").floatValue = scope.transitionDuration;
            data.FindProperty("scopeDelay").floatValue = scope.fadeInDelay;
            data.FindProperty("breathingAmplitude").floatValue = scope.breathingAmplitude;
            data.FindProperty("scopeCurve").animationCurveValue = overlay.transitionCurve;
            data.ApplyModifiedPropertiesWithoutUndo();
            using var hud = new SerializedObject(root.GetComponents<MonoBehaviour>()
                .Single(component => component.GetType().Name == "FusionMatchHud"));
            SetReference(hud, "cameraFeedback", feedback);
            hud.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void BindCombatFeedback(GameObject original, GameObject root)
        {
            var painter = original.GetComponentInChildren<ReticlePainter>(true);
            var playerUi = original.GetComponentInChildren<PlayerUIBank>(true);
            var feedback = GetOrAdd<FusionCombatFeedback>(root);
            using var source = new SerializedObject(painter);
            using var data = new SerializedObject(feedback);
            SetReference(data, "playerCanvas", CloneReference(original, root, playerUi.PlayerUICanvas));
            var rect = (RectTransform)BindToClone(original, root, source, "RootContent", data, "crosshairRect");
            SetReference(data, "crosshair", rect.GetComponent<CanvasGroup>());

            var hit = (RectTransform)BindToClone(original, root, source, "HitMarkerRoot", data, "hitMarker");
            var hitGroup = hit.GetComponent<CanvasGroup>();
            SetReference(data, "hitAlpha", hitGroup);
            hitGroup.alpha = 0;
            hit.gameObject.SetActive(true);
            foreach (var graphic in hit.GetComponentsInChildren<Graphic>(true))
                graphic.color = painter.HitMarkerColor;
            data.FindProperty("hitDuration").floatValue = painter.Duration;
            data.FindProperty("hitSize").floatValue = painter.IncreaseAmount;
            data.FindProperty("hitScaleCurve").animationCurveValue = painter.hitScaleCurve;
            data.FindProperty("hitAlphaCurve").animationCurveValue = painter.hitAlphaCurve;

            var damage = (CanvasGroup)CloneReference(original, root, playerUi.DamageAlpha);
            damage.gameObject.SetActive(true);
            damage.alpha = 0;
            SetReference(data, "damageScreen", damage);
            data.FindProperty("fadeOnAim").boolValue = painter.fadeOnAim;
            data.FindProperty("scaleLerp").floatValue = painter.ScaleLerp;
            data.FindProperty("onFireScaleRate").floatValue = painter.OnFireScaleRate;
            data.FindProperty("onCrouchReduce").floatValue = painter.OnCrouchReduce;

            var authored = source.FindProperty("weaponCrosshairs");
            var reticles = data.FindProperty("reticles");
            reticles.arraySize = authored.arraySize + 1;
            SetReticle(0, FirearmType.None, (ReticleInfo)source.FindProperty("genericCrosshair").objectReferenceValue);
            for (int i = 0; i < authored.arraySize; i++)
            {
                var entry = authored.GetArrayElementAtIndex(i);
                SetReticle(i + 1, (FirearmType)entry.FindPropertyRelative("gunType").intValue,
                    (ReticleInfo)entry.FindPropertyRelative("crosshair").objectReferenceValue);
            }

            var config = ProjectConfigRoot.Instance;
            var actor = (GameObject)config.factions.Team1PlayerPrefab.editorAsset;
            var locomotion = actor.GetComponentInChildren<PlayerLocomotionController>(true);
            SetReference(data, "stanceIcon", CloneReference(original, root, playerUi.PlayerStateIcon));
            SetReference(data, "standIcon", locomotion.StandIcon);
            SetReference(data, "crouchIcon", locomotion.CrouchIcon);
            var weapons = actor.GetComponentsInChildren<FirearmController>(true);
            var scales = data.FindProperty("weaponScales");
            scales.arraySize = config.weapons.WeaponTable.Count;
            for (int i = 0; i < scales.arraySize; i++)
                scales.GetArrayElementAtIndex(i).floatValue = weapons.Single(gun => gun.WeaponID == i).CrossHairScale;
            data.ApplyModifiedPropertiesWithoutUndo();
            using var hud = new SerializedObject(root.GetComponents<MonoBehaviour>()
                .Single(component => component.GetType().Name == "FusionMatchHud"));
            SetReference(hud, "combatFeedback", feedback);
            hud.ApplyModifiedPropertiesWithoutUndo();

            void SetReticle(int index, FirearmType type, ReticleInfo info)
            {
                var entry = reticles.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("type").intValue = (int)type;
                entry.FindPropertyRelative("visual").objectReferenceValue = CloneReference(original, root, info.gameObject);
                entry.FindPropertyRelative("isStatic").boolValue = info.isStatic;
                entry.FindPropertyRelative("aimSize").floatValue = info.OnAimScaleAmount;
                entry.FindPropertyRelative("fireSize").floatValue = info.OnFireScaleAmount;
            }
        }
    }
}
