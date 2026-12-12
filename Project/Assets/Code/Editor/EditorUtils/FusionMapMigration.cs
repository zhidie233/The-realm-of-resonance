using System;
using System.Linq;
using Resonance.Core;
using Resonance.Bots;
using Resonance.Combat;
using Resonance.Anomaly;
using Resonance.Multiplayer;
using Resonance.Multiplayer.Fusion;
using Resonance.Match;
using Resonance.UI;
using Resonance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Resonance.Editor
{
    public static partial class FusionMapMigration
    {
        private const string SandboxPath = "Assets/Scenes/FusionSandbox.unity";
        internal const string LegacyGravityPrefabPath = "Assets/Prefabs/Effect/Earth.prefab";
        private static readonly string[] LegacyPrefabPaths =
        {
            "Assets/Prefabs/Network/Managers/GameManager.prefab",
            "Assets/Prefabs/Network/Managers/AIManager.prefab",
            "Assets/Prefabs/Network/Managers/ItemManager.prefab",
            "Assets/Prefabs/UI/UI.prefab",
            "Assets/Prefabs/GamePlay/GameModes/GameModes.prefab",
            LegacyGravityPrefabPath,
        };

        [MenuItem("项目工具/配置 Fusion 地图入口")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var openScenes = EditorSceneManager.GetSceneManagerSetup();
            var sandbox = EditorSceneManager.OpenScene(SandboxPath, OpenSceneMode.Single);
            try
            {
                var templateArena = sandbox.GetRootGameObjects()
                    .Select(root => root.GetComponent<FusionSandboxArena>()).First(arena => arena != null);
                var templateCamera = sandbox.GetRootGameObjects()
                    .Select(root => root.GetComponent<Camera>()).First(camera => camera != null);
                RemoveSceneReturn(templateArena);
                ConfigureRuleReferences(templateArena, authoredMap: false);
                EditorSceneManager.SaveScene(sandbox);
                Configure("Assets/Scenes/Test.unity", templateArena, templateCamera);
                Configure("Assets/Scenes/OldQuarter.unity", templateArena, templateCamera);
            }
            finally
            {
                if (openScenes.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(openScenes);
            }
        }

        private static void Configure(string path, FusionSandboxArena templateArena, Camera templateCamera)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var originalRoots = scene.GetRootGameObjects();
                BindBotCovers(scene, originalRoots);
                var existingGate = originalRoots.Select(root => root.GetComponent<FusionMapSceneGate>())
                    .FirstOrDefault(gate => gate != null);
                var legacyRoots = originalRoots
                    .Select(root => (Root: root, Path: PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root)))
                    .Where(item => LegacyPrefabPaths.Contains(item.Path))
                    .OrderBy(item => item.Path == LegacyPrefabPaths[3] ? 0 : Array.IndexOf(LegacyPrefabPaths, item.Path) + 1)
                    .Select(item => item.Root).ToArray();
                if (existingGate != null)
                {
                    var match = existingGate.GetComponentInChildren<FusionSandboxArena>(true);
                    RemoveSceneReturn(match);
                    ConfigureRuleReferences(match, authoredMap: true);
                    ConfigureCaptureFlags(match, originalRoots);
                    ConfigureGroundFire(match, originalRoots);
                    ConfigureSupplies(match, originalRoots);
                    ConfigureNativePickups(match, originalRoots);
                    ConfigureGravityVisual(match, originalRoots);
                    ConfigureAnomalySurfaces(match, originalRoots);
                    ConfigureLoadouts(match);
                    ConfigureMovement(match, originalRoots);
                    ConfigureSpectatorCamera(match, originalRoots);
                    ConfigureDeathCamera(match, originalRoots);
                    ConfigureActorVisuals(match);
                    RemoveLegacyMatchObjects(legacyRoots);
                    EditorSceneManager.SaveScene(scene);
                    return;
                }

                var points = originalRoots.SelectMany(root => root.GetComponentsInChildren<SpawnLocation>(true))
                    .Where(point => point.gameObject.activeInHierarchy).OrderBy(point => point.transform.position.x)
                    .Select(point => point.transform).ToArray();
                if (legacyRoots.Length < LegacyPrefabPaths.Length || points.Length < 2)
                    throw new InvalidOperationException($"地图缺少管理对象或出生点。{path}");

                var gateObject = new GameObject("Match Scene Gate");
                SceneManager.MoveGameObjectToScene(gateObject, scene);
                var gate = gateObject.AddComponent<FusionMapSceneGate>();
                var fusionRoot = new GameObject("Fusion Match Objects");
                SceneManager.MoveGameObjectToScene(fusionRoot, scene);
                fusionRoot.transform.SetParent(gateObject.transform, false);

                var camera = UnityEngine.Object.Instantiate(templateCamera, fusionRoot.transform);
                camera.gameObject.name = "Fusion Player Camera";
                camera.orthographic = false;
                camera.fieldOfView = 75;

                var arena = UnityEngine.Object.Instantiate(templateArena, fusionRoot.transform);
                arena.gameObject.name = "Fusion Match";
                var arenaData = new SerializedObject(arena);
                arenaData.FindProperty("arenaCamera").objectReferenceValue = camera;
                arenaData.FindProperty("worldCollision").intValue =
                    ProjectConfigRoot.TagsAndLayerSettings.EnvironmentOnly.value;
                var inputs = arenaData.FindProperty("spawnPoints");
                inputs.arraySize = points.Length;
                for (int index = 0; index < points.Length; index++)
                    inputs.GetArrayElementAtIndex(index).objectReferenceValue = points[index];
                arenaData.ApplyModifiedPropertiesWithoutUndo();

                var gateData = new SerializedObject(gate);
                gateData.FindProperty("fusionRoot").objectReferenceValue = fusionRoot;
                gateData.ApplyModifiedPropertiesWithoutUndo();
                ConfigureRuleReferences(arena, authoredMap: true);
                ConfigureCaptureFlags(arena, originalRoots);
                ConfigureGroundFire(arena, originalRoots);
                ConfigureSupplies(arena, originalRoots);
                ConfigureNativePickups(arena, originalRoots);
                ConfigureGravityVisual(arena, originalRoots);
                ConfigureAnomalySurfaces(arena, originalRoots);
                ConfigureLoadouts(arena);
                ConfigureMovement(arena, originalRoots);
                ConfigureSpectatorCamera(arena, originalRoots);
                ConfigureDeathCamera(arena, originalRoots);
                ConfigureActorVisuals(arena);
                RemoveLegacyMatchObjects(legacyRoots);

                fusionRoot.SetActive(false);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException($"无法保存 Fusion 地图。{path}");
                Debug.Log($"Fusion map configured: {path}, spawn points: {points.Length}");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
        private static bool RemoveSceneReturn(FusionSandboxArena arena)
        {
            if (!arena.TryGetComponent<FusionSandboxReturn>(out var sceneReturn)) return false;
            UnityEngine.Object.DestroyImmediate(sceneReturn);
            return true;
        }

        private static void ConfigureCaptureFlags(FusionSandboxArena arena, GameObject[] roots)
        {
            var data = new SerializedObject(arena);
            var points = data.FindProperty("flagBases");
            var visuals = data.FindProperty("flagVisuals");
            var triggers = data.FindProperty("flagTriggers");
            var rotations = data.FindProperty("flagHomeRotations");
            var flags = roots.SelectMany(root => root.GetComponentsInChildren<FlagPoint>(true))
                .OrderBy(flag => (int)flag.flagTeam).ToArray();
            if (flags.Length != 2 && points.arraySize == 2 && visuals.arraySize == 2) return;
            if (flags.Length != 2)
                throw new InvalidOperationException($"地图需要两个原有队伍旗帜。{arena.gameObject.scene.path}");

            points.arraySize = 2;
            visuals.arraySize = 2;
            var rules = roots.SelectMany(root => root.GetComponentsInChildren<FlagCaptureMode>(true)).FirstOrDefault();
            if (rules != null)
            {
                data.FindProperty("captureAreaRange").floatValue = rules.captureAreaRange;
                data.FindProperty("flagCaptureScore").intValue = rules.scorePerCapture;
                data.FindProperty("flagRecoverScore").intValue = rules.scorePerRecover;
            }
            var timers = data.FindProperty("flagReturnSeconds");
            var carriers = data.FindProperty("flagCarrierPoses");
            timers.arraySize = triggers.arraySize = carriers.arraySize = rotations.arraySize = 2;
            var factions = ProjectConfigRoot.Instance.factions;
            var players = new[] { factions.Team1PlayerPrefab, factions.Team2PlayerPrefab };
            for (int index = 0; index < flags.Length; index++)
            {
                var flag = flags[index];
                points.GetArrayElementAtIndex(index).vector3Value = flag.transform.position;
                rotations.GetArrayElementAtIndex(index).quaternionValue = flag.transform.rotation;
                timers.GetArrayElementAtIndex(index).floatValue = flag.ReturnTime;

                var player = ((GameObject)players[index].editorAsset).GetComponent<PlayerConfig>();
                var anchor = rules != null && rules.moveFlagWithCarrierMotion && player.carrierPoint != null
                    ? player.carrierPoint : player.FlagPosition;
                var carrier = carriers.GetArrayElementAtIndex(index);
                carrier.FindPropertyRelative("position").vector3Value = player.transform.InverseTransformPoint(anchor.position);
                carrier.FindPropertyRelative("rotation").quaternionValue = Quaternion.Inverse(player.transform.rotation) * anchor.rotation;

                if (triggers.GetArrayElementAtIndex(index).objectReferenceValue != null) continue;
                var visual = UnityEngine.Object.Instantiate(flag.gameObject, arena.transform);
                visual.name = flag.name;
                visual.transform.SetPositionAndRotation(flag.transform.position, flag.transform.rotation);
                visual.transform.localScale = flag.transform.lossyScale;
                UnityEngine.Object.DestroyImmediate(visual.GetComponent<FlagPoint>());
                var trigger = visual.GetComponent<SphereCollider>();
                if (trigger == null) throw new InvalidOperationException($"原旗帜缺少触发碰撞体。{flag.name}");
                triggers.GetArrayElementAtIndex(index).objectReferenceValue = trigger;
                visual.SetActive(false);
                visuals.GetArrayElementAtIndex(index).objectReferenceValue = visual.transform;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureGravityVisual(FusionSandboxArena arena, GameObject[] roots)
        {
            if (arena.transform.Find("Gravity Facility Visual") != null) return;
            var original = roots.FirstOrDefault(root =>
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) == LegacyGravityPrefabPath);
            if (original == null) return;
            var gravity = original.GetComponentInChildren<GravityFacility>(true);
            if (gravity == null) return;

            var visual = new GameObject("Gravity Facility Visual");
            visual.transform.SetParent(arena.transform, false);
            visual.transform.SetPositionAndRotation(gravity.transform.position, gravity.transform.rotation);
            var copy = visual.AddComponent<GravityFacility>();
            EditorUtility.CopySerialized(gravity, copy);
            CopyMeshVisuals(original, visual.transform);
        }

        private static void ConfigureLoadouts(FusionSandboxArena match)
        {
            var config = ProjectConfigRoot.Instance;
            var actor = (GameObject)config.factions.Team1PlayerPrefab.editorAsset;
            var inventory = actor.GetComponentInChildren<FirearmInventory>(true);
            var presets = new[]
            {
                inventory.m_VanguardClass, inventory.m_PathfinderClass, inventory.m_GuardianClass, inventory.m_ArtificerClass,
            };

            var data = new SerializedObject(match);
            var loadouts = data.FindProperty("loadouts");
            loadouts.arraySize = presets.Length;
            for (int index = 0; index < presets.Length; index++)
            {
                var preset = presets[index];
                var weapons = new[] { preset.Primary, preset.Secondary, preset.Lethal, preset.Perks };
                var entry = loadouts.GetArrayElementAtIndex(index);
                var slots = entry.FindPropertyRelative("slots");
                slots.arraySize = weapons.Length;
                for (int slot = 0; slot < weapons.Length; slot++)
                    SetAssetReference(slots.GetArrayElementAtIndex(slot), config.GetWeapon(weapons[slot]).Definition);

                var source = new SerializedObject(preset).FindProperty("passiveModifiers");
                var destination = entry.FindPropertyRelative("passiveModifiers");
                destination.arraySize = source.arraySize;
                for (int item = 0; item < source.arraySize; item++)
                {
                    var original = source.GetArrayElementAtIndex(item);
                    var modifier = destination.GetArrayElementAtIndex(item);
                    modifier.FindPropertyRelative("attribute").intValue = original.FindPropertyRelative("attribute").intValue;
                    modifier.FindPropertyRelative("operation").intValue = original.FindPropertyRelative("operation").intValue;
                    modifier.FindPropertyRelative("value").floatValue = original.FindPropertyRelative("value").floatValue;
                }
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureAnomalySurfaces(FusionSandboxArena arena, GameObject[] roots)
        {
            var arenaData = new SerializedObject(arena);
            var config = ProjectConfigRoot.Instance;
            arenaData.FindProperty("spawnProtectionSeconds").floatValue = config.spawnShieldTime;
            arenaData.FindProperty("respawnDelaySeconds").floatValue = config.respawnDelay;
            arenaData.ApplyModifiedPropertiesWithoutUndo();
            var planet = arena.transform.Find("Gravity Facility Visual");
            foreach (var facility in roots.SelectMany(root => root.GetComponentsInChildren<ResonanceFacility>(true)))
            {
                var data = new SerializedObject(facility);
                int trigger = data.FindProperty("trigger").intValue;
                GameObject target = facility is MeteoriteFacility && planet != null ? planet.gameObject : facility.gameObject;
                if (!target.TryGetComponent<FusionAnomalySurface>(out var surface))
                    surface = target.AddComponent<FusionAnomalySurface>();
                var targetData = new SerializedObject(surface);
                targetData.FindProperty("trigger").intValue = trigger;
                targetData.ApplyModifiedPropertiesWithoutUndo();
                if (target == facility.gameObject || target.GetComponentInChildren<MeshCollider>() != null) continue;
                foreach (var mesh in target.GetComponentsInChildren<MeshFilter>())
                {
                    mesh.gameObject.layer = 0;
                    mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
                }
            }
        }

        private static void CopyMeshVisuals(GameObject source, Transform visualRoot)
        {
            foreach (var original in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!original.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var part = new GameObject(original.name);
                part.transform.SetParent(visualRoot, false);
                part.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
                part.transform.localScale = original.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = original.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }
        }

        private static void ConfigureGroundFire(FusionSandboxArena arena, GameObject[] roots)
        {
            var zones = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(item => item.CompareTag("GroundFire"));
            if (zones == null) return;
            using var data = new SerializedObject(arena);
            var triggers = data.FindProperty("groundFireZones");
            if (triggers.arraySize > 0) return;
            var config = ProjectConfigRoot.Instance.groundFireConfig;
            var original = config.fireEffectPrefabReference.editorAsset as GameObject ?? config.fireEffectPrefab;
            var box = original.GetComponent<BoxCollider>();
            var points = zones.GetComponentsInChildren<Transform>().Where(zone => zone != zones).ToArray();
            triggers.arraySize = points.Length;
            for (int index = 0; index < points.Length; index++)
            {
                var point = points[index];
                var area = new GameObject(original.name) { layer = original.layer };
                area.transform.SetParent(point, false);
                area.transform.SetPositionAndRotation(point.position, Quaternion.identity);
                var trigger = area.AddComponent<BoxCollider>();
                EditorUtility.CopySerialized(box, trigger);
                trigger.enabled = false;
                triggers.GetArrayElementAtIndex(index).objectReferenceValue = trigger;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureSupplies(FusionSandboxArena arena, GameObject[] roots)
        {
            var area = roots.SelectMany(root => root.GetComponentsInChildren<BoxCollider>(true))
                .FirstOrDefault(box => box.CompareTag(WorldDropZone.DropAreaTag));
            if (area == null) return;
            var data = new SerializedObject(arena);
            data.FindProperty("supplyDropArea").objectReferenceValue = area;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindBotCovers(Scene scene, GameObject[] roots)
        {
            var spots = roots.SelectMany(root => root.GetComponentsInChildren<AICoverSpot>(true)).ToArray();
            if (spots.Length == 0) return;
            var manager = roots.SelectMany(root => root.GetComponentsInChildren<AICoverSpotManager>(true)).Single();
            var config = ProjectConfigRoot.Instance.robotConfig;
            var map = new RobotConfig.CoverMap
            {
                scene = scene.name,
                maxDistance = manager.MaxDistance,
                usageTime = manager.UsageTime,
                singleUser = manager.onlyAllowOneBotPerCover,
                spots = spots.Select(spot => new RobotConfig.CoverSpot
                {
                    position = spot.Position,
                    crouch = spot.Crouch,
                    neighbors = spot.NeighborPoints.Where(neighbor => neighbor != null)
                        .Select(neighbor => Array.IndexOf(spots, neighbor)).ToArray()
                }).ToArray()
            };
            config.coverMaps = config.coverMaps.Where(existing => existing.scene != scene.name).Append(map).ToArray();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
        }
        private static void RemoveLegacyMatchObjects(GameObject[] legacyRoots)
        {
            FusionPresentationMigration.RetainAuthoredPostVolume(legacyRoots);
            foreach (var root in legacyRoots) UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
