using System;
using System.Collections.Generic;
using System.Linq;
using Resonance.Actors;
using Resonance.Anomaly;
using Resonance.Bots;
using Resonance.Combat;
using Resonance.Core;
using Resonance.World;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Resonance.Editor
{
    public static class MatchContentMigration
    {
        private const string CatalogPath = "Assets/Config/Modules/MatchContent.asset";
        internal const string ItemManagerPrefab = "Assets/Prefabs/Network/Managers/ItemManager.prefab";
        private const string ManagerPrefab = "Assets/Prefabs/Network/Managers/GameManager.prefab";
        private static readonly string[] LegacyEffectPaths =
        {
            "Assets/Prefabs/Facility/Meteorite.prefab",
            "Assets/Prefabs/Level/Particles/Prefabs/Explosions/Explosion.prefab",
        };

        internal static void BindWeaponPickups(SerializedObject contents, ProjectConfigRoot config)
        {
            var teamOne = ((GameObject)config.factions.Team1PlayerPrefab.editorAsset).GetComponentInChildren<PlayerRig>(true);
            var teamTwo = ((GameObject)config.factions.Team2PlayerPrefab.editorAsset).GetComponentInChildren<PlayerRig>(true);
            var view = teamOne.cameraRay;
            var pickup = ((GameObject)config.GetWeapon(0).WorldPrefabReference.editorAsset).GetComponent<FirearmPickUp>();
            contents.FindProperty("weaponPickups").boxedValue = new MatchContentCatalog.WeaponPickups
            {
                throwForce = 350f,
                lifetime = pickup.DestroyIn,
                layers = view.DetectLayers,
                range = view.DistanceCheck,
                halfExtents = view.boxDimension,
                scanFrames = view.CheckFrameRate,
                switchDelay = teamOne.gunManager.PickUpTime,
                teamOneDropOffset = teamOne.transform.InverseTransformPoint(teamOne.playerNetwork.NetGunsRoot.position),
                teamTwoDropOffset = teamTwo.transform.InverseTransformPoint(teamTwo.playerNetwork.NetGunsRoot.position)
            };
        }

        [MenuItem("项目工具/迁移对局预加载资产")]
        public static void Apply()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var config = ProjectConfigRoot.Instance;
            if (settings == null || config == null)
                throw new InvalidOperationException("需要 Addressables 设置和项目主配置。");

            var sharedGroup = settings.FindGroup("Match Content") ?? settings.CreateGroup(
                "Match Content", false, false, false, settings.DefaultGroup.Schemas);
            var catalog = AssetDatabase.LoadAssetAtPath<MatchContentCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<MatchContentCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var prefabs = new SortedSet<string>(AssetDatabase.FindAssets("t:Prefab", new[]
            {
                "Assets/Prefabs/Weapons", "Assets/Prefabs/Effect", "Assets/Prefabs/Facility",
            }), StringComparer.Ordinal);
            ApplyPoolReferences(prefabs);
            foreach (string path in FusionMapMigration.ActorVisualPaths.Concat(FusionMapMigration.FirstPersonVisualPaths))
                prefabs.Add(AssetDatabase.AssetPathToGUID(path));
            var items = AssetDatabase.LoadAssetAtPath<GameObject>(ItemManagerPrefab);
            var dispatcher = items.GetComponentInChildren<LootDispatcher>(true);
            BindDropAssets(config, dispatcher);
            BindBotProfile(config);
            foreach (var pack in dispatcher.AvailablePacks)
                prefabs.Add(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(pack.Prefab)));
            foreach (var weapon in config.WeaponTable)
                AddReference(prefabs, weapon?.Definition?.ProjectileVisual);
            AddReference(prefabs, config.groundFireConfig?.fireVisualReference);
            AddReference(prefabs, config.meteoriteConfig?.meteoriteVisualReference);
            AddReference(prefabs, config.meteoriteConfig?.arrowMarkerPrefabReference);
            var legacyReferences = new SortedSet<string>(
                LegacyEffectPaths.Select(AssetDatabase.AssetPathToGUID), StringComparer.Ordinal);
            AddReference(legacyReferences, config.groundFireConfig?.fireEffectPrefabReference);
            var legacyPrefabs = new HashSet<string>(legacyReferences, StringComparer.Ordinal)
            {
                AssetDatabase.AssetPathToGUID(FusionMapMigration.LegacyGravityPrefabPath),
            };
            prefabs.ExceptWith(legacyPrefabs);
            var archivedGroup = settings.FindGroup("Match Actors");
            foreach (var guid in legacyReferences)
                settings.CreateOrMoveEntry(guid, archivedGroup).address = AssetDatabase.GUIDToAssetPath(guid);
            foreach (var guid in prefabs)
                Register(settings, sharedGroup, guid);

            var contents = new SerializedObject(catalog);
            BindWeaponPickups(contents, config);
            var archivedEffects = contents.FindProperty("legacyEffects");
            archivedEffects.arraySize = legacyReferences.Count;
            int archivedIndex = 0;
            foreach (var guid in legacyReferences)
                archivedEffects.GetArrayElementAtIndex(archivedIndex++).FindPropertyRelative("m_AssetGUID").stringValue = guid;
            var entries = contents.FindProperty("entries");
            var known = new HashSet<string>(StringComparer.Ordinal);
            for (int index = entries.arraySize - 1; index >= 0; index--)
            {
                var entry = entries.GetArrayElementAtIndex(index);
                var existing = entry.FindPropertyRelative("prefab").FindPropertyRelative("m_AssetGUID").stringValue;
                if (legacyPrefabs.Contains(existing))
                {
                    entries.DeleteArrayElementAtIndex(index);
                    continue;
                }
                known.Add(existing);
            }
            foreach (var guid in prefabs.Where(item => !known.Contains(item)))
            {
                int index = entries.arraySize;
                entries.InsertArrayElementAtIndex(index);
                var entry = entries.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("prefab").FindPropertyRelative("m_AssetGUID").stringValue = guid;
                entry.FindPropertyRelative("prefab").FindPropertyRelative("m_SubObjectName").stringValue = "";
                entry.FindPropertyRelative("scene").stringValue = "";
                entry.FindPropertyRelative("modes").arraySize = 0;
            }
            var configurations = new ScriptableObject[]
            {
                config.resonanceConfig, config.gravityConfig, config.groundFireConfig, config.robotConfig,
                config.supplyConfig, config.meteoriteConfig,
            }.Concat(config.WeaponTable.Select(weapon => weapon?.Definition))
                .Where(asset => asset != null).Distinct().ToArray();
            var configurationEntries = contents.FindProperty("configurations");
            configurationEntries.arraySize = configurations.Length;
            for (int index = 0; index < configurations.Length; index++)
            {
                var reference = configurationEntries.GetArrayElementAtIndex(index);
                reference.FindPropertyRelative("m_AssetGUID").stringValue =
                    AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(configurations[index]));
            }
            if (contents.ApplyModifiedPropertiesWithoutUndo())
                EditorUtility.SetDirty(catalog);
            BindRoundEffects(settings, sharedGroup, catalog);

            if (config.matchContent != catalog)
            {
                Undo.RecordObject(config, "选择对局预加载目录");
                config.matchContent = catalog;
                EditorUtility.SetDirty(config);
            }

            foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Config" }))
                Register(settings, settings.DefaultGroup, guid);
            AssetDatabase.SaveAssets();
            AssetDatabase.SaveAssetIfDirty(catalog);
            Debug.Log($"已登记 {prefabs.Count} 个对局预加载预制体。");
        }

        public static void BindRoundEffects()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var group = settings.FindGroup("Match Content");
            var catalog = AssetDatabase.LoadAssetAtPath<MatchContentCatalog>(CatalogPath);
            BindRoundEffects(settings, group, catalog);
            AssetDatabase.SaveAssets();
        }

        private static void BindRoundEffects(AddressableAssetSettings settings, AddressableAssetGroup group,
            MatchContentCatalog catalog)
        {
            var manager = AssetDatabase.LoadAssetAtPath<GameObject>(ManagerPrefab);
            var recycler = manager.GetComponentInChildren<ObjectRecycler>(true);
            var markManager = manager.GetComponentInChildren<BulletMarkManager>(true);
            var rows = new SerializedObject(recycler).FindProperty("pooledPrefabs");
            var pools = Enumerable.Range(0, rows.arraySize)
                .Select(rows.GetArrayElementAtIndex)
                .ToDictionary(row => row.FindPropertyRelative("Name").stringValue);

            MatchContentCatalog.ImpactEffect BindImpact(string key)
            {
                var pool = pools[key];
                string guid = pool.FindPropertyRelative("AddressablePrefab").FindPropertyRelative("m_AssetGUID").stringValue;
                Register(settings, group, guid);
                return new MatchContentCatalog.ImpactEffect
                {
                    prefab = new AssetReferenceGameObject(guid),
                    capacity = pool.FindPropertyRelative("Length").intValue
                };
            }

            string tracer = pools["bullet"].FindPropertyRelative("AddressablePrefab").FindPropertyRelative("m_AssetGUID").stringValue;
            settings.CreateOrMoveEntry(tracer, group).address = AssetDatabase.GUIDToAssetPath(tracer);
            string mark = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(markManager.decalPrefab));
            string surfaces = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(markManager.decalList));
            Register(settings, group, mark);
            Register(settings, group, surfaces);
            catalog.SetRoundEffects(new MatchContentCatalog.RoundEffects
            {
                tracer = new AssetReferenceGameObject(tracer),
                impacts = new[] { "decal", "decalc", "decalw", "decalm", "decals", "decalwt", "blood" }.Select(BindImpact).ToArray(),
                mark = new AssetReferenceGameObject(mark),
                marksBySurface = new AssetReferenceT<ScriptableObject>(surfaces),
                markCapacity = markManager.maxDecalInstances
            });
            EditorUtility.SetDirty(catalog);
        }

        internal static void BindDropAssets(ProjectConfigRoot config, LootDispatcher dispatcher)
        {
            var supply = config.supplyConfig;
            supply.deliveryPrefab = dispatcher.DropDeliveryPrefab;
            supply.deliverySeconds = dispatcher.DeliveryTime;
            supply.packs = dispatcher.AvailablePacks.Select(entry =>
            {
                var item = entry.Prefab;
                var pack = new SupplyConfig.Pack
                {
                    prefab = new AssetReferenceGameObject(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(item)))
                };
                if (item.TryGetComponent<MedicalKit>(out var health)) pack.health = health.health;
                if (item.TryGetComponent<AmmoBox>(out var ammo))
                {
                    pack.ammunition = ammo.Bullets;
                    pack.projectiles = ammo.Projectiles;
                    pack.weaponId = ammo.isGlobal ? -1 : ammo.ForGun;
                }
                return pack;
            }).ToArray();
            EditorUtility.SetDirty(supply);

            var meteorite = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Facility/Meteorite.prefab");
            var explosion = meteorite.GetComponent<MeteoriteProjectile>().explosionPrefab;
            config.meteoriteConfig.launchVisual = meteorite;
            config.meteoriteConfig.impactVisual = explosion;
            config.meteoriteConfig.impactVisualSeconds = explosion.GetComponent<ExplosionDamage>().DisappearIn / 2f;
            EditorUtility.SetDirty(config.meteoriteConfig);
        }

        internal static void BindBotProfile(ProjectConfigRoot config)
        {
            var bot = (GameObject)config.factions.BotTeam1.editorAsset;
            var agent = bot.GetComponent<AIBotAgent>();
            var profile = agent.soldierSettings;
            var robots = config.robotConfig;
            robots.botSearchRange = profile.mediumRange;
            robots.botLimitRange = profile.limitRange;
            robots.botCloseRange = profile.closeRange;
            robots.botWalkSpeed = profile.walkSpeed;
            robots.botRunSpeed = profile.runSpeed;
            robots.botCrouchSpeed = profile.crouchSpeed;
            robots.botTurnSpeed = profile.rotationSmoothing;
            robots.coverCooldown = agent.behaviorSettings.coverColdDown;
            robots.maxCoverTime = agent.behaviorSettings.maxCoverTime;
            robots.weaponAccuracy = agent.behaviorSettings.weaponAccuracy;
            robots.behavior = agent.behaviorSettings.agentBehavior;
            robots.outOfRangeBehavior = agent.behaviorSettings.targetOutRangeBehavior;
            robots.randomTargetOnStart = agent.behaviorSettings.GetRandomTargetOnStart;
            robots.checkCloserTargets = agent.behaviorSettings.checkEnemiesWhenHaveATarget;
            robots.roomWeapons = BindBotWeapons(config, bot);
            robots.neutralWeapons = BindBotWeapons(config, (GameObject)config.factions.BotTeam3.editorAsset);
            EditorUtility.SetDirty(robots);
        }

        private static RobotConfig.Weapon[] BindBotWeapons(ProjectConfigRoot config, GameObject bot) =>
            bot.GetComponent<AIBotAttack>().aiWeapons.Select(weapon => new RobotConfig.Weapon
            {
                definition = new AssetReference(AssetDatabase.AssetPathToGUID(
                    AssetDatabase.GetAssetPath(config.GetWeapon(weapon.WeaponID).Definition))),
                magazine = weapon.Bullets,
                pellets = weapon.bulletsPerShot,
                shotsBeforePause = weapon.maxFollowingShots,
                muzzle = bot.transform.InverseTransformPoint(weapon.FirePoint.position),
                fire = weapon.fireSound,
                reload = weapon.reloadSounds
            }).ToArray();

        private static void AddReference(ISet<string> prefabs, UnityEngine.AddressableAssets.AssetReferenceGameObject reference)
        {
            if (reference != null && reference.RuntimeKeyIsValid())
                prefabs.Add(reference.AssetGUID);
        }

        private static void ApplyPoolReferences(ISet<string> prefabs)
        {
            var root = PrefabUtility.LoadPrefabContents(ManagerPrefab);
            try
            {
                var recycle = root.GetComponentInChildren<ObjectRecycler>(true);
                var serialized = new SerializedObject(recycle);
                var rows = serialized.FindProperty("pooledPrefabs");
                for (int index = 0; index < rows.arraySize; index++)
                {
                    var row = rows.GetArrayElementAtIndex(index);
                    var reference = row.FindPropertyRelative("AddressablePrefab").FindPropertyRelative("m_AssetGUID");
                    var legacy = row.FindPropertyRelative("Prefab");
                    if (legacy.objectReferenceValue != null)
                    {
                        string path = AssetDatabase.GetAssetPath(legacy.objectReferenceValue);
                        string guid = AssetDatabase.AssetPathToGUID(path);
                        if (string.IsNullOrEmpty(guid))
                            throw new InvalidOperationException($"找不到池条目 {index} 的预制体 GUID。");
                        reference.stringValue = guid;
                        legacy.objectReferenceValue = null;
                    }
                    if (!string.IsNullOrEmpty(reference.stringValue)) prefabs.Add(reference.stringValue);
                }

                if (serialized.ApplyModifiedPropertiesWithoutUndo())
                    PrefabUtility.SaveAsPrefabAsset(root, ManagerPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Register(AddressableAssetSettings settings, AddressableAssetGroup group, string guid)
        {
            if (settings.FindAssetEntry(guid) != null) return;
            var entry = settings.CreateOrMoveEntry(guid, group);
            entry.address = AssetDatabase.GUIDToAssetPath(guid);
        }
    }
}
