using System.Linq;
using Resonance.Actors;
using Resonance.Core;
using Resonance.Multiplayer.Fusion;
using Resonance.UI;
using Resonance.World;
using UnityEditor;
using UnityEngine;

namespace Resonance.Editor
{
    public static partial class FusionMapMigration
    {
        private static void ConfigureSpectatorCamera(FusionSandboxArena arena, GameObject[] roots)
        {
            using var arenaData = new SerializedObject(arena);
            var target = arenaData.FindProperty("spectatorCamera");
            if (target.objectReferenceValue != null) return;
            var source = roots.SelectMany(root => root.GetComponentsInChildren<LobbyCamera>(true)).FirstOrDefault();
            if (source == null) return;
            var camera = UnityEngine.Object.Instantiate(source.gameObject, arena.transform);
            camera.name = source.name;
            camera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            UnityEngine.Object.DestroyImmediate(camera.GetComponent<LobbyCamera>());
            var animation = camera.AddComponent<FusionSpectatorCamera>();
            using var data = new SerializedObject(animation);
            using var original = new SerializedObject(source);
            data.FindProperty("arena").objectReferenceValue = arena;
            foreach (string field in new[] { "cameraSensitivity", "climbSpeed", "normalMoveSpeed", "slowMoveFactor", "fastMoveFactor" })
                data.FindProperty(field).floatValue = original.FindProperty(field).floatValue;
            data.ApplyModifiedPropertiesWithoutUndo();
            camera.SetActive(false);
            target.objectReferenceValue = camera.GetComponent<Camera>();
            arenaData.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureDeathCamera(FusionSandboxArena arena, GameObject[] roots)
        {
            using var data = new SerializedObject(arena);
            var target = data.FindProperty("deathCamera");
            if (target.objectReferenceValue != null) return;
            var source = roots.SelectMany(root => root.GetComponentsInChildren<DeathCam>(true)).FirstOrDefault();
            if (source == null)
            {
                var gameManager = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Network/Managers/GameManager.prefab");
                source = gameManager.GetComponentInChildren<DeathCam>(true);
            }
            var view = UnityEngine.Object.Instantiate(source.gameObject, arena.transform);
            view.name = source.name;
            UnityEngine.Object.DestroyImmediate(view.GetComponent<DeathCam>());
            view.SetActive(false);
            target.objectReferenceValue = view.GetComponent<Camera>();
            data.FindProperty("deathCameraLayers").intValue = source.layers.value;
            data.FindProperty("deathOrbitDistance").floatValue = source.distance;
            data.FindProperty("deathOrbitSpeed").vector2Value = new Vector2(source.xSpeed, source.ySpeed);
            data.FindProperty("deathOrbitPitch").vector2Value = new Vector2(source.yMinLimit, source.yMaxLimit);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureMovement(FusionSandboxArena arena, GameObject[] roots)
        {
            var prefab = (GameObject)ProjectConfigRoot.Instance.factions.Team1PlayerPrefab.editorAsset;
            var controller = prefab.GetComponentInChildren<PlayerLocomotionController>(true);
            var capsule = prefab.GetComponentInChildren<CharacterController>(true);
            var data = new SerializedObject(arena);
            var profile = data.FindProperty("movement");
            profile.FindPropertyRelative("walk").floatValue = controller.WalkSpeed;
            profile.FindPropertyRelative("sprint").floatValue = controller.runSpeed;
            profile.FindPropertyRelative("crouch").floatValue = controller.crouchSpeed;
            profile.FindPropertyRelative("slide").floatValue = controller.slideSpeed;
            profile.FindPropertyRelative("stealth").floatValue = controller.stealthSpeed;
            profile.FindPropertyRelative("canStealth").boolValue = controller.canStealthMode;
            profile.FindPropertyRelative("climb").floatValue = controller.climbSpeed;
            profile.FindPropertyRelative("stepOffset").floatValue = capsule.stepOffset;
            profile.FindPropertyRelative("airControl").floatValue = controller.AirControlMultiplier;
            profile.FindPropertyRelative("jumpMomentum").floatValue = controller.jumpMomentumBooster;
            profile.FindPropertyRelative("momentumDecay").floatValue = controller.momentumDecaySpeed;
            profile.FindPropertyRelative("sprintFov").floatValue = controller.RunFovEffect ? controller.runFOVAmount : 0f;
            profile.FindPropertyRelative("standingHeight").floatValue = capsule.height * 0.5f;
            profile.FindPropertyRelative("crouchHeight").floatValue = controller.crouchHeight * 0.5f;
            profile.FindPropertyRelative("canSlide").boolValue = controller.canSlide;
            profile.FindPropertyRelative("slideTime").floatValue = controller.slideTime;
            profile.FindPropertyRelative("slideCooldown").floatValue = controller.slideTime * controller.slideCoolDown;
            profile.FindPropertyRelative("fallDamage").boolValue = controller.FallDamage && ProjectConfigRoot.Instance.fallDamageEnabled;
            profile.FindPropertyRelative("safeFallDistance").floatValue = controller.SafeFallDistance;
            profile.FindPropertyRelative("deathFallDistance").floatValue = controller.DeathFallDistance;

            var authoredLadders = roots.SelectMany(root => root.GetComponentsInChildren<ClimbableLadder>(true))
                .Select(ladder =>
                {
                    var source = new SerializedObject(ladder);
                    var top = source.FindProperty("TopCollider").objectReferenceValue as BoxCollider;
                    var bottom = source.FindProperty("BottomCollider").objectReferenceValue as BoxCollider;
                    var offset = -ladder.transform.InverseTransformDirection(ladder.climbOffset);
                    offset.y = 0;
                    return (Top: top, Bottom: bottom, Offset: offset, Source: ladder);
                })
                .Where(ladder => ladder.Top != null && ladder.Bottom != null)
                .ToArray();
            var routes = data.FindProperty("ladders");
            routes.arraySize = authoredLadders.Length;
            for (int index = 0; index < authoredLadders.Length; index++)
            {
                var ladder = authoredLadders[index];
                var route = routes.GetArrayElementAtIndex(index);
                route.FindPropertyRelative("top").objectReferenceValue = ladder.Top;
                route.FindPropertyRelative("bottom").objectReferenceValue = ladder.Bottom;
                route.FindPropertyRelative("offset").vector3Value = ladder.Offset;
                route.FindPropertyRelative("hideWeapons").boolValue = ladder.Source.hideWeapons;
                route.FindPropertyRelative("facing").vector3Value = ladder.Source.GetLookDirection();
            }
            var points = data.FindProperty("spawnPoints");
            var settings = data.FindProperty("spawnSettings");
            settings.arraySize = points.arraySize;
            for (int index = 0; index < points.arraySize; index++)
            {
                var point = ((Transform)points.GetArrayElementAtIndex(index).objectReferenceValue).GetComponent<SpawnLocation>();
                if (point == null) continue;
                var entry = settings.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("team").intValue = (int)point.team;
                entry.FindPropertyRelative("dome").boolValue = point.shape == SpawnLocation.Shape.Dome;
                entry.FindPropertyRelative("spread").floatValue = point.SpawnSpace;
                entry.FindPropertyRelative("groundSnap").floatValue = point.groundSnapLimit;
                entry.FindPropertyRelative("randomRotation").boolValue = point.randomRotation;
            }
            var manager = roots.SelectMany(root => root.GetComponentsInChildren<SpawnPointManager>(true)).FirstOrDefault();
            if (manager != null) data.FindProperty("sequentialSpawns").boolValue = manager.spawnMode == SpawnPointManager.SpawnMode.Sequential;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
