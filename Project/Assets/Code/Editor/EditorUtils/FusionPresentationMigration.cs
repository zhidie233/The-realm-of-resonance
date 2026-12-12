using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Resonance.Actors;
using Resonance.Combat;
using Resonance.Core;
using Resonance.Foundation;
using Resonance.Multiplayer.Fusion;
using Resonance.UI;
using Resonance.World;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace Resonance.Editor
{
    public static partial class FusionPresentationMigration
    {
        private const string LobbyPrefab = "Assets/Prefabs/UI/Fusion/Canvas [Default Menu].prefab";

        [MenuItem("项目工具/恢复 Fusion 对局表现与大厅状态栏")]
        public static void Apply()
        {
            var config = ProjectConfigRoot.Instance;
            var teamOne = (GameObject)config.factions.Team1PlayerPrefab.editorAsset;
            var teamTwo = (GameObject)config.factions.Team2PlayerPrefab.editorAsset;
            var robot = (GameObject)config.factions.BotTeam3.editorAsset;
            CopyRagdoll(teamOne, FusionMapMigration.ActorVisualPaths[0]);
            CopyRagdoll(teamTwo, FusionMapMigration.ActorVisualPaths[1]);
            CopyRagdoll(robot, FusionMapMigration.ActorVisualPaths[2]);
            ConfigureWeaponAudio(config, teamOne);
            ConfigureLobby();
            ConfigureHud(AssetDatabase.GetAssetPath(config.matchContent.HudPrefab.editorAsset));
            ConfigureMap("Assets/Scenes/Test.unity", config, teamOne);
            ConfigureMap("Assets/Scenes/OldQuarter.unity", config, teamOne);
            AssetDatabase.SaveAssets();
        }

        private static void CopyRagdoll(GameObject source, string path)
        {
            using var prefab = new PrefabUtility.EditPrefabContentsScope(path);
            var target = prefab.prefabContentsRoot;
            var sourceRoot = source.GetComponentsInChildren<Animator>(true)
                .Where(animator => animator.runtimeAnimatorController != null)
                .OrderByDescending(animator => animator.GetComponentsInChildren<CharacterJoint>(true).Length)
                .First(animator => animator.GetComponentInChildren<SkinnedMeshRenderer>(true) != null).transform;
            var bodies = new Dictionary<Rigidbody, Rigidbody>();
            foreach (var original in sourceRoot.GetComponentsInChildren<Rigidbody>(true))
            {
                var bone = FindInPrefab(original.transform, sourceRoot, target.transform);
                var body = GetOrAdd<Rigidbody>(bone.gameObject);
                body.isKinematic = true;
                body.useGravity = true;
                body.mass = original.mass;
                body.drag = original.drag;
                body.angularDrag = original.angularDrag;
                body.interpolation = original.interpolation;
                body.constraints = original.constraints;
                bodies.Add(original, body);
                foreach (var originalCollider in original.GetComponents<Collider>())
                {
                    var copy = CopyRagdollCollider(originalCollider, bone.gameObject);
                    copy.enabled = false;
                    copy.gameObject.layer = LayerMask.NameToLayer("Player");
                }
            }

            foreach (var original in sourceRoot.GetComponentsInChildren<CharacterJoint>(true))
            {
                var bone = FindInPrefab(original.transform, sourceRoot, target.transform);
                var joint = GetOrAdd<CharacterJoint>(bone.gameObject);
                joint.connectedBody = original.connectedBody != null ? bodies[original.connectedBody] : null;
                joint.autoConfigureConnectedAnchor = false;
                joint.anchor = original.anchor;
                joint.axis = original.axis;
                joint.connectedAnchor = original.connectedAnchor;
                joint.swingAxis = original.swingAxis;
                joint.lowTwistLimit = original.lowTwistLimit;
                joint.highTwistLimit = original.highTwistLimit;
                joint.swing1Limit = original.swing1Limit;
                joint.swing2Limit = original.swing2Limit;
                joint.twistLimitSpring = original.twistLimitSpring;
                joint.swingLimitSpring = original.swingLimitSpring;
                joint.enablePreprocessing = original.enablePreprocessing;
                joint.enableProjection = original.enableProjection;
                joint.projectionDistance = original.projectionDistance;
                joint.projectionAngle = original.projectionAngle;
            }

            Debug.Log($"Fusion ragdoll: {path}, {bodies.Count} bodies");
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component =>
            target.TryGetComponent<T>(out var existing) ? existing : target.AddComponent<T>();

        private static Collider CopyRagdollCollider(Collider original, GameObject target)
        {
            Collider copy;
            switch (original)
            {
                case CapsuleCollider capsule:
                    var newCapsule = GetOrAdd<CapsuleCollider>(target);
                    newCapsule.center = capsule.center;
                    newCapsule.radius = capsule.radius;
                    newCapsule.height = capsule.height;
                    newCapsule.direction = capsule.direction;
                    copy = newCapsule;
                    break;
                case BoxCollider box:
                    var newBox = GetOrAdd<BoxCollider>(target);
                    newBox.center = box.center;
                    newBox.size = box.size;
                    copy = newBox;
                    break;
                case SphereCollider sphere:
                    var newSphere = GetOrAdd<SphereCollider>(target);
                    newSphere.center = sphere.center;
                    newSphere.radius = sphere.radius;
                    copy = newSphere;
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported ragdoll collider {original.GetType().Name}");
            }

            copy.sharedMaterial = original.sharedMaterial;
            return copy;
        }

        private static Transform FindInPrefab(Transform child, Transform source, Transform target)
        {
            var path = AnimationUtility.CalculateTransformPath(child, source);
            var found = string.IsNullOrEmpty(path) ? target : target.Find(path);
            if (found == null) throw new InvalidOperationException($"Missing {path} in {target.name}");
            return found;
        }

        private static void ConfigureWeaponAudio(ProjectConfigRoot config, GameObject source)
        {
            var weapons = source.GetComponentsInChildren<FirearmController>(true);
            for (int index = 0; index < config.weapons.WeaponTable.Count; index++)
            {
                var weapon = config.weapons.WeaponTable[index];
                if (weapon?.Definition == null) continue;
                var original = weapons.FirstOrDefault(item => item.WeaponID == index);
                if (original == null) continue;
                using var data = new SerializedObject(weapon.Definition);
                SetReference(data, "equipAudio", original.TakeSound);
                SetReference(data, "dryFireAudio", original.DryFireSound);
                ConfigureAim(data, original);
                BindShotMotion(data, original, source.GetComponent<PlayerRig>(), weapon.Type);
                BindWeaponAnimations(data, original.WeaponAnimation);
                BindQuickFire(data, original, weapon.Type);
                BindAutoReload(data, original, weapon.Type);
                if (original.reloadPer == FirearmController.ReloadPer.Bullet && original.WeaponAnimation != null)
                {
                    var rig = original.WeaponAnimation;
                    SetReference(data, "startReloadAnimation", rig.StartReloadAnim);
                    SetReference(data, "insertReloadAnimation", rig.InsertAnim);
                    SetReference(data, "finishReloadAnimation", rig.AfterReloadAnim);
                    data.FindProperty("insertReloadSeconds").floatValue = rig.InsertSpeed;
                }
                var reload = new[] { original.ReloadSound, original.ReloadSound2, original.ReloadSound3 };
                data.FindProperty("reloadAudioByAnimation").boolValue = original.SoundReloadByAnim;
                SetClips(data.FindProperty("reloadAudio"), reload.Where(clip => clip != null).ToArray());
                string impact = weapon.Type switch
                {
                    FirearmType.Grenade when weapon.Definition.FireAudio != null &&
                        weapon.Definition.FireAudio.name.IndexOf("molotov", StringComparison.OrdinalIgnoreCase) >= 0 =>
                        "Assets/Models/Weapons/Molotov/Sounds/molotov-explode.ogg",
                    FirearmType.Grenade => "Assets/Models/Weapons/Grenade/Sounds/granade_explosion.mp3",
                    FirearmType.Launcher => "Assets/Sounds/Misc/explosion-sharp.ogg",
                    _ => null,
                };
                if (impact != null) SetReference(data, "impactAudio", LoadClip(impact));
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BindWeaponAnimations(SerializedObject data, WeaponRigHandler rig)
        {
            if (rig == null) return;
            SetReference(data, "drawAnimation", rig.DrawName);
            SetReference(data, "reloadAnimation", rig.ReloadName);
            SetReference(data, "aimFireAnimation", rig.FireAimAnimation);
            var clips = (rig.FireAnimations ?? Array.Empty<AnimationClip>()).Where(clip => clip != null).ToArray();
            if (clips.Length == 0 && rig.FireAimAnimation != null) clips = new[] { rig.FireAimAnimation };
            var property = data.FindProperty("fireAnimations");
            property.arraySize = clips.Length;
            for (int index = 0; index < clips.Length; index++) property.GetArrayElementAtIndex(index).objectReferenceValue = clips[index];
            data.FindProperty("drawAnimationSpeed").floatValue = rig.DrawSpeed;
            data.FindProperty("fireAnimationSpeed").floatValue = rig.FireSpeed;
        }

        internal static void BindQuickFire(SerializedObject data, FirearmController original, FirearmType type)
        {
            if (original.m_AllowQuickFire && type is FirearmType.Knife or FirearmType.Grenade)
                SetReference(data, "quickFireAnimation", original.WeaponAnimation.QuickFireAnim);
        }

        internal static void BindAutoReload(SerializedObject data, FirearmController original, FirearmType type)
        {
            data.FindProperty("autoReload").boolValue = original.AutoReload;
            data.FindProperty("canBeTakenWhenEmpty").boolValue = original.canBeTakenWhenIsEmpty;
            data.FindProperty("emptyReloadDelay").floatValue = type switch
            {
                FirearmType.Grenade => original.WeaponAnimation.FireAimAnimation.length / original.WeaponAnimation.FireSpeed,
                FirearmType.Launcher => 1f,
                FirearmType.Shotgun => original.delayForSecondFireSound + 0.3f,
                FirearmType.Sniper => original.delayForSecondFireSound + 0.2f,
                _ => 0f
            };
        }

        private static void ConfigureAim(SerializedObject data, FirearmController original)
        {
            BindAimMotion(data, original);
            data.FindProperty("aimFieldOfView").floatValue = Mathf.Clamp(original.aimZoom, 1f, 179f);
            data.FindProperty("aimPosition").vector3Value = original.AimPosition;
            data.FindProperty("aimRotation").vector3Value = original.aimRotation;
            data.FindProperty("aimSpreadMultiplier").floatValue = Mathf.Clamp01(original.spreadAimMultiplier);
            data.FindProperty("canAuto").boolValue = original.CanAuto;
            data.FindProperty("canBurst").boolValue = original.CanSemi;
            data.FindProperty("canSingle").boolValue = original.CanSingle;
            data.FindProperty("maximumClips").intValue = original.maxNumberOfClips;
            data.FindProperty("reserveAmmunition").intValue = original.BulletsPerMagazine * original.numberOfClips;
        }

        private static void BindAimMotion(SerializedObject data, FirearmController original)
        {
            data.FindProperty("aimSpeed").floatValue = original.AimSmooth;
            data.FindProperty("smoothAim").boolValue = original.useSmooth;
            data.FindProperty("blockAimFieldOfView").boolValue = original.BlockAimFoV;
        }

        internal static void BindShotMotion(SerializedObject data, FirearmController original, PlayerRig player,
            FirearmType type)
        {
            data.FindProperty("selectableFireMode").boolValue =
                type == FirearmType.Machinegun || type == FirearmType.Burst || type == FirearmType.Pistol;
            data.FindProperty("recoil").floatValue = original.RecoilAmount;
            data.FindProperty("recoilSpeed").floatValue = original.RecoilSpeed;
            data.FindProperty("aimSpreadMultiplier").floatValue = original.spreadAimMultiplier;
            data.FindProperty("spreadRange").vector2Value = original.spreadMinMax;
            data.FindProperty("initialSpread").floatValue = original.spread;
            data.FindProperty("spreadGrowth").floatValue = original.spreadPerSecond;
            data.FindProperty("spreadRecovery").floatValue = original.decreaseSpreadPerSec;
            data.FindProperty("bulletSpeed").floatValue = original.BulletSpeed;
            data.FindProperty("bulletDropFactor").floatValue = original.bulletDropFactor;
            var movement = player.PlayerLocomotionController;
            float standing = movement.CameraRoot.localPosition.y;
            data.FindProperty("maximumRecoil").floatValue = player.recoil.MaxRecoil;
            data.FindProperty("standingShotHeight").floatValue = standing;
            data.FindProperty("crouchedShotHeight").floatValue =
                standing - (player.characterController.height - movement.crouchHeight);
            if (type == FirearmType.Knife) return;
            if (type == FirearmType.Grenade || type == FirearmType.Launcher)
                BindThrownWeapon(data, original, type);

            var camera = player.playerCamera.transform;
            var weapon = original.transform;
            var muzzle = original.muzzlePoint.position;
            data.FindProperty("muzzlePosition").vector3Value = camera.InverseTransformPoint(muzzle);
            var localMuzzle = Vector3.Scale(weapon.localScale, weapon.InverseTransformPoint(muzzle));
            var aimed = original.AimPosition + Quaternion.Euler(original.aimRotation) * localMuzzle;
            data.FindProperty("aimedMuzzlePosition").vector3Value =
                camera.InverseTransformPoint(weapon.parent.TransformPoint(aimed));
        }

        internal static void BindThrownWeapon(SerializedObject data, FirearmController original, FirearmType type)
        {
            bool thrown = type == FirearmType.Grenade;
            var gun = new SerializedObject(original);
            GameObject prefab = thrown
                ? (GameObject)gun.FindProperty("grenade").objectReferenceValue
                : original.bulletPrefab;
            if (!thrown && original.bulletInstanceMethod == FirearmController.ShotInstanceMethod.Pooled)
            {
                var manager = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Network/Managers/GameManager.prefab");
                var recycler = new SerializedObject(manager.GetComponentInChildren<ObjectRecycler>(true));
                var pools = recycler.FindProperty("pooledPrefabs");
                var pool = Enumerable.Range(0, pools.arraySize).Select(pools.GetArrayElementAtIndex)
                    .Single(row => row.FindPropertyRelative("Name").stringValue == original.BulletName);
                string guid = pool.FindPropertyRelative("AddressablePrefab").FindPropertyRelative("m_AssetGUID").stringValue;
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            }

            var definition = new WeaponDefinition.ThrowSettings();
            if (thrown)
            {
                var body = prefab.GetComponent<ProjectileBody>();
                definition.effect = body.explosion;
                definition.fuse = body.explosionMethod == ProjectileBody.ExplosionMethod.Timer ? body.TimeToExploit : 0;
                definition.releaseDelay = original.ThrowByAnimation
                    ? AnimationUtility.GetAnimationEvents(original.WeaponAnimation.FireAimAnimation)
                        .Single(item => item.functionName is "PlayThrow" or "ThrowProjectile").time / original.WeaponAnimation.FireSpeed
                    : original.DelayFire;
                definition.trailDelay = 0.2f;
            }
            else
            {
                definition.effect = prefab.GetComponent<LauncherProjectile>().explosionPrefab;
                definition.blastRadius = original.customWeapon.explosionRadius;
            }

            if (definition.effect.TryGetComponent<DamageArea>(out var fire))
            {
                var fade = definition.effect.GetComponent<ParticleFade>();
                definition.fireDamage = fire.Damage;
                definition.fireEmission = fade.Emission;
                definition.fadeAfter = fade.DestroyTime;
                definition.effectDuration = fade.DestroyTime + fade.Emission / 7f +
                    definition.effect.GetComponent<ParticleSystem>().main.startLifetime.constant;
            }
            else
            {
                var blast = definition.effect.GetComponent<ExplosionDamage>();
                if (thrown) definition.blastRadius = blast.explosionRadius;
                definition.blastLayers = blast.detectLayers;
                definition.blastShake = blast.shakerPreset;
                definition.effectDuration = Mathf.Min(blast.DisappearIn / 2f,
                    definition.effect.GetComponent<TimedDestroyer>().destroyAfter);
            }

            data.FindProperty("projectile").boxedValue = definition;
            data.FindProperty("projectileVisual").FindPropertyRelative("m_AssetGUID").stringValue =
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
        }

        public static void RestoreAimMotion()
        {
            var config = ProjectConfigRoot.Instance;
            var source = (GameObject)config.factions.Team1PlayerPrefab.editorAsset;
            var guns = source.GetComponentsInChildren<FirearmController>(true);
            for (int index = 0; index < config.weapons.WeaponTable.Count; index++)
            {
                using var data = new SerializedObject(config.weapons.WeaponTable[index].Definition);
                BindAimMotion(data, guns.Single(gun => gun.WeaponID == index));
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureMap(string path, ProjectConfigRoot config, GameObject source)
        {
            var scene = EditorSceneManager.GetSceneByPath(path);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var arena = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<FusionSandboxArena>(true)).Single();
                var movement = source.GetComponentInChildren<PlayerLocomotionController>(true);
                var health = source.GetComponentInChildren<PlayerHealthManager>(true);
                using var originalHealth = new SerializedObject(health);
                var injuries = originalHealth.FindProperty("InjuredSounds");
                using var data = new SerializedObject(arena);
                SetReference(data, "footsteps", AssetDatabase.LoadAssetAtPath<FootstepSet>("Assets/Config/Audio/FootstepLibrary.asset"));
                SetReference(data, "jumpAudio", movement.jumpSound ?? LoadClip("Assets/Sounds/Player/jump-2.ogg"));
                SetReference(data, "landAudio", movement.landSound ?? LoadClip("Assets/Sounds/Player/land.wav"));
                SetReference(data, "slideAudio", movement.slideSound ?? LoadClip("Assets/Sounds/Player/soldier-slide.wav"));
                SetClips(data.FindProperty("hitAudio"), (health.HitsSound ?? Array.Empty<AudioClip>()).Where(c => c != null).ToArray());
                var injuryClips = Enumerable.Range(0, injuries.arraySize)
                    .Select(i => injuries.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip).Where(c => c != null).ToArray();
                SetClips(data.FindProperty("injuryAudio"), injuryClips);
                SetReference(data, "hitConfirmationAudio", LoadClip("Assets/Sounds/Hits/body-hit.wav"));
                SetReference(data, "supplyAudio", LoadClip("Assets/Sounds/Misc/Pickup.wav"));
                data.FindProperty("remoteFootsteps").boolValue = config.syncRemoteFootsteps;
                data.FindProperty("botNameFormat").stringValue = config.botTagFormat;
                var names = data.FindProperty("botNames");
                names.arraySize = GameTexts.RandomNames.Length;
                for (int i = 0; i < names.arraySize; i++) names.GetArrayElementAtIndex(i).stringValue = GameTexts.RandomNames[i];
                data.FindProperty("autoHealthRecovery").boolValue = config.autoHealthRecovery;
                data.FindProperty("regenerateUpTo").intValue = health.RegenerateUpTo;
                data.FindProperty("startRegenerateIn").floatValue = health.StartRegenerateIn;
                data.FindProperty("regenerationSpeed").floatValue = health.RegenerationSpeed;
                data.FindProperty("healthGradient").gradientValue = health.HealthColorGradient;
                data.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException($"Could not save {path}");
            }
            finally
            {
                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void ConfigureHud(string path)
        {
            using var prefab = new PrefabUtility.EditPrefabContentsScope(path);
            var root = prefab.prefabContentsRoot;
            RemoveExtraPostEffects(root);
            var view = root.GetComponentsInChildren<MonoBehaviour>(true).Single(component =>
                component != null && component.GetType().FullName == "Resonance.UI.FusionMatchHud");
            RestoreAuthoredMatchUi(root, view);
        }

        private static void ConfigureLobby()
        {
            using var prefab = new PrefabUtility.EditPrefabContentsScope(LobbyPrefab);
            RemoveExtraPostEffects(prefab.prefabContentsRoot);
            var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Canvas [Default Menu].prefab");
            CopyAuthoredLayout(original.transform, prefab.prefabContentsRoot.transform);
            BindReadyRoom(original, prefab.prefabContentsRoot);
            BindPrivateRoomToggle(original, prefab.prefabContentsRoot);
            var lobby = prefab.prefabContentsRoot.GetComponentInChildren<LobbyUI>(true);
            using var lobbyData = new SerializedObject(lobby);
            if (lobbyData.FindProperty("ServersDropdown").objectReferenceValue is Component serverSelector)
                serverSelector.gameObject.SetActive(false);
            var target = lobby.PhotonStatisticsUI;
            var labels = target.GetComponentsInChildren<TMP_Text>(true);

            TMP_Text FindLabel(string name) => labels.Single(label => label.name == name);

            var view = GetOrAdd<FusionLobbyStatisticsView>(target);
            using var data = new SerializedObject(view);
            SetReference(data, "rooms", FindLabel("RoomsCreated"));
            var online = FindLabel("PlayersOnline");
            SetReference(data, "online", online);
            SetReference(data, "inRooms", FindLabel("PlayersPlaying"));
            SetReference(data, "inLobby", FindLabel("PlayersInLobby"));
            var ping = FindLabel("PingText");
            SetReference(data, "ping", ping);
            var images = target.GetComponentsInChildren<Image>(true);
            var indicator = images.FirstOrDefault(image => image.name == "PingImage") ??
                images.Single(image => image.type == Image.Type.Filled);
            SetReference(data, "pingIndicator", indicator);
            data.ApplyModifiedPropertiesWithoutUndo();
            target.SetActive(true);
        }

        private static void RemoveExtraPostEffects(GameObject root)
        {
            if (root.TryGetComponent<FusionPostEffects>(out var fallback))
                UnityEngine.Object.DestroyImmediate(fallback);
        }

        private static void SetClips(SerializedProperty property, IReadOnlyList<AudioClip> clips)
        {
            property.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }

        private static void SetReference(SerializedObject data, string field, UnityEngine.Object reference) =>
            data.FindProperty(field).objectReferenceValue = reference;

        private static AudioClip LoadClip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        public static void ApplyAndBuildWindows()
        {
            Apply();
            BuildWindows();
        }

        public static void ApplyLobbyAndBuildWindows()
        {
            ConfigureLobby();
            AssetDatabase.SaveAssets();
            BuildWindows();
        }

        public static void ApplyReviewFixesAndBuildWindows()
        {
            var config = ProjectConfigRoot.Instance;
            var teamOne = (GameObject)config.factions.Team1PlayerPrefab.editorAsset;
            ConfigureWeaponAudio(config, teamOne);
            ConfigureLobby();
            ConfigureHud(AssetDatabase.GetAssetPath(config.matchContent.HudPrefab.editorAsset));
            AssetDatabase.SaveAssets();
            BuildWindows();
        }

        public static void InspectAuthoredPresentation()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/UI.prefab");
            var matchContent = ProjectConfigRoot.Instance.matchContent;
            var target = (GameObject)matchContent.HudPrefab.editorAsset;
            var pause = source.GetComponentInChildren<PauseMenu>(true);
            var actor = (GameObject)ProjectConfigRoot.Instance.factions.Team1PlayerPrefab.editorAsset;
            var rig = actor.GetComponentInChildren<PlayerRig>(true);
            Debug.Log($"PRESENTATION player camera {rig.playerCamera.name}, fov {rig.playerCamera.fieldOfView}, mask {rig.playerCamera.cullingMask}");
            foreach (var camera in actor.GetComponentsInChildren<Camera>(true))
            {
                var urp = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                Debug.Log($"PRESENTATION camera {camera.name}, URP {urp?.renderType}, post {urp?.renderPostProcessing}, color {camera.backgroundColor}");
            }

            foreach (var volume in actor.GetComponentsInChildren<Volume>(true))
                Debug.Log($"PRESENTATION player volume {volume.name}, {AssetDatabase.GetAssetPath(volume.sharedProfile)}, {volume.priority}");

            using var pauseData = new SerializedObject(pause);
            var content = (GameObject)pauseData.FindProperty("content").objectReferenceValue;
            Debug.Log($"PRESENTATION pause {AnimationUtility.CalculateTransformPath(content.transform, source.transform)}, default {pause.firstWindow}");
            foreach (var window in pause.windows)
                Debug.Log($"PRESENTATION pause window {window.Name} {window.Window?.name} button {window.OpenButton?.name}");
            foreach (var button in content.GetComponentsInChildren<Button>(true))
            {
                string calls = string.Join(",", Enumerable.Range(0, button.onClick.GetPersistentEventCount())
                    .Select(i => $"{button.onClick.GetPersistentTarget(i)?.GetType().Name}.{button.onClick.GetPersistentMethodName(i)}"));
                Debug.Log($"PRESENTATION button {AnimationUtility.CalculateTransformPath(button.transform, content.transform)} => {calls}");
            }

            foreach (var current in new MonoBehaviour[] { pause, source.GetComponentInChildren<RoundFinishScreen>(true),
                source.GetComponentInChildren<DeathCamUI>(true), source.GetComponentInChildren<UIReferences>(true) })
            {
                if (current == null) continue;
                using var data = new SerializedObject(current);
                var fields = data.GetIterator();
                for (bool first = true; fields.NextVisible(first); first = false)
                {
                    if (fields.propertyType != SerializedPropertyType.ObjectReference || fields.name == "m_Script") continue;
                    var reference = fields.objectReferenceValue;
                    var referenceTransform = reference is GameObject node ? node.transform : (reference as Component)?.transform;
                    if (referenceTransform == null) continue;
                    string path = AnimationUtility.CalculateTransformPath(referenceTransform, source.transform);
                    Debug.Log($"PRESENTATION {current.GetType().Name}.{fields.name} {path} target={target.transform.Find(path) != null}");
                }
            }

            Debug.Log($"PRESENTATION match HUD {AssetDatabase.GetAssetPath(target)}");
            foreach (var transform in target.GetComponentsInChildren<Transform>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(transform, target.transform);
                if (path.EndsWith("EventSystem") || transform.name.IndexOf("Settings", StringComparison.OrdinalIgnoreCase) >= 0)
                    Debug.Log($"PRESENTATION match {path}");
            }
        }

        private static void BuildWindows()
        {
            string output = Environment.GetEnvironmentVariable("RESONANCE_REPAIR_OUTPUT");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("RESONANCE_REPAIR_OUTPUT is required.");
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            using var data = new SerializedObject(settings);
            var contentPath = data.FindProperty("m_ContentStateBuildPath");
            var customPath = data.FindProperty("m_CustomContentStateBuildPath");
            string previousContentPath = contentPath.stringValue;
            string previousCustomPath = customPath.stringValue;
            var buildOption = settings.BuildAddressablesWithPlayerBuild;
            try
            {
                settings.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
                settings.ContentStateBuildPath = Path.Combine(output, "AddressablesContentState");
                string exe = Path.Combine(output, "Windows", "Resonance.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(exe));
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = exe,
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException($"Windows build: {report.summary.result} ({report.summary.totalErrors} errors)");
                Debug.Log($"Resonance Windows build: {exe}");
            }
            finally
            {
                settings.BuildAddressablesWithPlayerBuild = buildOption;
                data.Update();
                contentPath.stringValue = previousContentPath;
                customPath.stringValue = previousCustomPath;
                data.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }
    }
}
