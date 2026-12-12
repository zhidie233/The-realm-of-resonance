using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Resonance.Actors;
using Resonance.Combat;
using Resonance.Core;
using Resonance.Multiplayer;
using Resonance.Multiplayer.Fusion;
using Resonance.UI;
using TMPro;
using UnityEditor.Events;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Resonance.Editor
{
    public static partial class FusionPresentationMigration
    {
        public static void RestoreAuthoredAndBuildWindows()
        {
            RestoreAuthoredPresentation();
            BuildWindows();
        }

        public static void RestoreAuthoredPresentation(string originalMapDirectory = null)
        {
            var config = ProjectConfigRoot.Instance;
            var teamOne = (GameObject)config.factions.Team1PlayerPrefab.editorAsset;
            var teamTwo = (GameObject)config.factions.Team2PlayerPrefab.editorAsset;
            var rigOne = teamOne.GetComponentInChildren<PlayerRig>(true);
            var rigTwo = teamTwo.GetComponentInChildren<PlayerRig>(true);
            StageOriginalMaps(originalMapDirectory ?? Environment.GetEnvironmentVariable("RESONANCE_REPAIR_OUTPUT"));
            FusionMapMigration.Apply();
            ConfigureWeaponAudio(config, teamOne);
            RestoreMouseLook();
            ConfigureMap("Assets/Scenes/Test.unity", config, teamOne);
            ConfigureMap("Assets/Scenes/OldQuarter.unity", config, teamOne);
            RestoreMapCamera("Assets/Scenes/Test.unity", rigOne.playerCamera);
            RestoreMapCamera("Assets/Scenes/OldQuarter.unity", rigOne.playerCamera);
            RestoreWeaponCamera(FusionMapMigration.FirstPersonVisualPaths[0], rigOne);
            RestoreWeaponCamera(FusionMapMigration.FirstPersonVisualPaths[1], rigTwo);
            ConfigureLobby();
            ConfigureHud(AssetDatabase.GetAssetPath(config.matchContent.HudPrefab.editorAsset));
            AssetDatabase.SaveAssets();
        }

        private static void StageOriginalMaps(string directory)
        {
            if (string.IsNullOrEmpty(directory)) return;
            foreach (string name in new[] { "Test", "OldQuarter" })
            {
                string original = Path.Combine(directory, name + "-authored.unity");
                if (!File.Exists(original)) throw new FileNotFoundException("缺少重构前的地图场景。", original);
                string destination = "Assets/Scenes/" + name + ".unity";
                if (EditorSceneManager.GetSceneByPath(destination).isLoaded)
                    EditorSceneManager.OpenScene("Assets/Scenes/FusionSandbox.unity", OpenSceneMode.Single);
                File.Copy(original, Path.GetFullPath(destination), true);
                AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"Git scene restored before Fusion binding: {destination}");
            }
        }

        internal static void RetainAuthoredPostVolume(GameObject[] legacyRoots)
        {
            var post = legacyRoots.SelectMany(root => root.GetComponentsInChildren<Resonance.Actors.PostProcessEffects>(true))
                .FirstOrDefault();
            if (post == null) return;
            var scene = post.gameObject.scene;
            var copy = UnityEngine.Object.Instantiate(post.gameObject);
            EditorSceneManager.MoveGameObjectToScene(copy, scene);
            copy.name = post.gameObject.name;
            copy.transform.SetPositionAndRotation(post.transform.position, post.transform.rotation);
            copy.transform.localScale = post.transform.lossyScale;
            UnityEngine.Object.DestroyImmediate(copy.GetComponent<Resonance.Actors.PostProcessEffects>());
            GetOrAdd<FusionPostEffects>(copy);
            Debug.Log($"Original post process volume retained: {scene.path}");
        }

        private static void RestoreMapCamera(string path, Camera original)
        {
            var scene = EditorSceneManager.GetSceneByPath(path);
            bool alreadyOpen = scene.IsValid() && scene.isLoaded;
            if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var arena = roots.SelectMany(root => root.GetComponentsInChildren<FusionSandboxArena>(true)).Single();
                using var data = new SerializedObject(arena);
                var camera = (Camera)data.FindProperty("arenaCamera").objectReferenceValue;
                RestoreCamera(original, camera);
                BindWeaponHeadMotion(original, camera, data);
                camera.GetComponent<UniversalAdditionalCameraData>().cameraStack.Clear();
                camera.cameraType = CameraType.Game;
                camera.enabled = false;

                foreach (var volume in roots.SelectMany(root => root.GetComponentsInChildren<Volume>(true)))
                {
                    if (volume.sharedProfile == null) continue;
                    GetOrAdd<FusionPostEffects>(volume.gameObject);
                    Debug.Log($"Authored volume: {path} {volume.name} {AssetDatabase.GetAssetPath(volume.sharedProfile)}");
                }

                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException($"Could not save {path}");
                Debug.Log($"Authored camera restored: {path}");
            }
            finally
            {
                if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void RestoreWeaponCamera(string path, PlayerRig player)
        {
            using var prefab = new PrefabUtility.EditPrefabContentsScope(path);
            var root = prefab.prefabContentsRoot;
            var original = player.weaponCamera;
            RestoreCamera(original, root.GetComponent<Camera>());
            BindStride(root, player);
            foreach (var gun in original.GetComponentsInChildren<FirearmController>(true))
            {
                var rig = gun.WeaponAnimation;
                if (rig == null) continue;
                var model = (GameObject)CloneReference(original.gameObject, root, rig.gameObject);
                var receiver = GetOrAdd<FusionWeaponAnimationEvents>(model);
                using var data = new SerializedObject(receiver);
                SetReference(data, "fireAudio", rig.m_Fire);
                SetClips(data.FindProperty("reloadAudio"), new[] { rig.Reload_1, rig.Reload_2, rig.Reload_3 });
                data.FindProperty("particleRate").floatValue = rig.ParticleRate;
                SetParticleReferences(data.FindProperty("particles"), original.gameObject, root, rig.Particles);
                var primary = gun.weaponFX != null ? gun.weaponFX.highFxParticles : new[] { gun.muzzleFlash };
                SetParticleReferences(data.FindProperty("muzzleParticles"), original.gameObject, root, primary);
                if (gun.weaponFX != null)
                    foreach (var particle in gun.weaponFX.lowFxParticles)
                        if (particle != null && CloneReference(original.gameObject, root, particle.gameObject) is GameObject clone)
                            clone.SetActive(false);
                SetReference(data, "shell", CloneReference(original.gameObject, root, gun.shell));
                BindHeldProjectiles(data, original.gameObject, root, gun);
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BindStride(GameObject root, PlayerRig player)
        {
            var original = player.weaponCamera.gameObject;
            var motor = player.PlayerLocomotionController;
            var sway = player.weaponSway;
            using var stride = new SerializedObject(root.GetComponent<FusionStride>());
            SetReference(stride, "pivot", CloneReference(original, root, player.weaponBob.transform));
            SetReference(stride, "settings", player.weaponBob.settings);
            stride.FindProperty("headBob").vector2Value = new Vector2(motor.headVerticalBobMagnitude, motor.headBobMagnitude);
            SetReference(stride, "arms", CloneReference(original, root, sway.transform));
            stride.FindProperty("push").floatValue = sway.pushAmplitude;
            stride.FindProperty("sideAngle").floatValue = sway.sideAngleAmplitude;
            stride.FindProperty("aimMultiplier").floatValue = sway.aimMultiplier;
            stride.FindProperty("pushSpeed").floatValue = sway.Smoothness;
            stride.FindProperty("tiltSpeed").floatValue = sway.m_ReturnSpeed;
            var presets = original.GetComponentsInChildren<SwayPreset>(true);
            var poses = stride.FindProperty("sprintPoses");
            poses.arraySize = presets.Length;
            for (int i = 0; i < presets.Length; i++)
            {
                var source = presets[i];
                var pose = poses.GetArrayElementAtIndex(i);
                pose.FindPropertyRelative("visual").objectReferenceValue = CloneReference(original, root, source.transform);
                pose.FindPropertyRelative("position").vector3Value = source.moveTo;
                pose.FindPropertyRelative("rotation").vector3Value = source.rotateTo;
                pose.FindPropertyRelative("reloadPosition").vector3Value = source.moveToReload;
                pose.FindPropertyRelative("reloadRotation").vector3Value = source.rotateToReload;
                pose.FindPropertyRelative("inSpeed").floatValue = source.InSpeed;
                pose.FindPropertyRelative("outSpeed").floatValue = source.OutSpeed;
                pose.FindPropertyRelative("rotationSpeed").floatValue = source.rotationSpeedMultiplier;
                pose.FindPropertyRelative("acceleration").floatValue = source.accelerationMultiplier;
                pose.FindPropertyRelative("curve").animationCurveValue = source.accelerationCurve;
            }
            stride.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void BindHeldProjectiles(SerializedObject data, GameObject original, GameObject root,
            FirearmController gun)
        {
            var projectiles = data.FindProperty("heldProjectiles");
            projectiles.arraySize = gun.OnAmmoLauncher.Count;
            for (int i = 0; i < projectiles.arraySize; i++)
                projectiles.GetArrayElementAtIndex(i).objectReferenceValue = CloneReference(original, root, gun.OnAmmoLauncher[i]);
        }

        private static void SetParticleReferences(SerializedProperty target, GameObject original, GameObject root,
            ParticleSystem[] source)
        {
            target.arraySize = source?.Length ?? 0;
            for (int i = 0; i < target.arraySize; i++)
                target.GetArrayElementAtIndex(i).objectReferenceValue = CloneReference(original, root, source[i]);
        }

        private static void BindWeaponHeadMotion(Camera original, Camera camera, SerializedObject arena)
        {
            var animator = original.transform.parent.GetComponent<Animator>();
            if (animator == null) return;
            var mouse = (Transform)arena.FindProperty("playerViewRoot").objectReferenceValue;
            if (mouse == null)
            {
                mouse = new GameObject(original.transform.parent.parent.name).transform;
                mouse.SetParent(camera.transform.parent, false);
                mouse.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                var animationPivot = new GameObject(animator.name).transform;
                animationPivot.SetParent(mouse, false);
                EditorUtility.CopySerialized(animator, animationPivot.gameObject.AddComponent<Animator>());
                camera.transform.SetParent(animationPivot, false);
                camera.transform.SetLocalPositionAndRotation(original.transform.localPosition, original.transform.localRotation);
                SetReference(arena, "playerViewRoot", mouse);
                SetReference(arena, "weaponHeadAnimator", animationPivot.GetComponent<Animator>());
                arena.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void RestoreCamera(Camera original, Camera target)
        {
            target.CopyFrom(original);
            target.gameObject.tag = original.gameObject.tag;
            target.gameObject.layer = original.gameObject.layer;
            var originalData = original.GetComponent<UniversalAdditionalCameraData>();
            var targetData = GetOrAdd<UniversalAdditionalCameraData>(target.gameObject);
            EditorUtility.CopySerialized(originalData, targetData);
        }

        private static void RestoreAuthoredMatchUi(GameObject root, MonoBehaviour view)
        {
            var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/UI.prefab");
            CopyAuthoredLayout(original.transform, root.transform);
            var pauseSource = original.GetComponentInChildren<PauseMenu>(true);
            var legacyUi = original.GetComponentInChildren<UIReferences>(true);
            var pause = GetOrAdd<FusionPauseMenu>(root);
            using var pauseData = new SerializedObject(pause);
            using var oldPause = new SerializedObject(pauseSource);
            using var oldUi = new SerializedObject(legacyUi);
            var content = (GameObject)BindToClone(original, root, oldPause, "content", pauseData, "content");
            ActivateAncestors(content.transform, root.transform);
            content.SetActive(false);
            var layoutSource = oldPause.FindProperty("layoutRoots");
            var layouts = pauseData.FindProperty("layoutRoots");
            layouts.arraySize = layoutSource.arraySize;
            for (int i = 0; i < layouts.arraySize; i++)
                layouts.GetArrayElementAtIndex(i).objectReferenceValue =
                    CloneReference(original, root, layoutSource.GetArrayElementAtIndex(i).objectReferenceValue);

            pauseData.FindProperty("firstWindow").stringValue = pauseSource.firstWindow;
            var windows = pauseData.FindProperty("windows");
            windows.arraySize = pauseSource.windows.Count;
            for (int i = 0; i < windows.arraySize; i++)
            {
                var oldWindow = pauseSource.windows[i];
                var window = windows.GetArrayElementAtIndex(i);
                window.FindPropertyRelative("name").stringValue = oldWindow.Name;
                window.FindPropertyRelative("content").objectReferenceValue = CloneReference(original, root, oldWindow.Window);
                var newButton = (Button)CloneReference(original, root, oldWindow.OpenButton);
                window.FindPropertyRelative("button").objectReferenceValue = newButton;
                if (newButton == null) continue;
                ClearClick(newButton);
                UnityEventTools.AddStringPersistentListener(newButton.onClick, pause.OpenWindow, oldWindow.Name);
            }

            BindToClone(original, root, oldUi, "RoomNameText", pauseData, "roomName");
            BindToClone(original, root, oldUi, "GameModeText", pauseData, "modeName");
            BindToClone(original, root, oldUi, "MaxPlayerText", pauseData, "capacity");
            BindToClone(original, root, oldUi, "ChangeTeamButton", pauseData, "changeTeam");
            BindToClone(original, root, oldUi, "SpectatorButton", pauseData, "spectator");
            BindButton(content, "Header/Header Buttons/Resume", pause.Resume);
            BindButton(content, "Footer/Footer Buttons/Leave Room Button", pause.AskToLeave);
            BindButton(content, "Footer/Footer Buttons/Suicide Button", pause.Suicide);
            BindScoreboard(original, root, legacyUi.playerScoreboards, pauseData);
            pauseData.ApplyModifiedPropertiesWithoutUndo();
            BindTeamButtons(original, root);
            BindDamageIndicator(original, root);
            BindKillFeed(original, root);
            BindWorldMarkers(root);
            BindCombatFeedback(original, root);
            BindCameraFeedback(original, root);
            BindWeaponPickupView(original, root);

            using var data = new SerializedObject(view);
            BindToClone(original, root, oldUi, "ReadyPlayersText", data, "waitingForPlayers");
            using var oldRound = new SerializedObject(original.GetComponentInChildren<RoundFinishScreen>(true));
            var round = (GameObject)BindToClone(original, root, oldRound, "content", data, "roundFinish");
            BindToClone(original, root, oldRound, "FinalUIText", data, "finalTitle");
            BindToClone(original, root, oldRound, "FinalWinnerText", data, "winnerText");
            BindToClone(original, root, oldRound, "FinalCountText", data, "nextRoundCount");
            ActivateAncestors(round.transform, root.transform);
            round.SetActive(false);
            using var oldDeath = new SerializedObject(original.GetComponentInChildren<DeathCamUI>(true));
            var death = (GameObject)BindToClone(original, root, oldDeath, "content", data, "deathPanel");
            BindToClone(original, root, oldDeath, "respawnCountdown", data, "deathCountdown");
            BindToClone(original, root, oldDeath, "KillerNameText", data, "killerName");
            BindToClone(original, root, oldDeath, "KillerHealthText", data, "killerHealth");
            BindToClone(original, root, oldDeath, "GunNameText", data, "killerWeapon");
            BindToClone(original, root, oldDeath, "KillCamSpectatingText", data, "spectating");
            BindToClone(original, root, oldDeath, "GunImage", data, "killerWeaponIcon");
            var level = (Image)oldDeath.FindProperty("levelIcon").objectReferenceValue;
            SetReference(data, "killerLevelIcon", CloneReference(original, root, level.gameObject));
            ActivateAncestors(death.transform, root.transform);
            death.SetActive(false);
            using var observer = new SerializedObject(original.GetComponentInChildren<ObserverMode>(true));
            var spectator = (GameObject)BindToClone(original, root, observer, "content", data, "spectatorContent");
            ActivateAncestors(spectator.transform, root.transform);
            spectator.SetActive(false);

            var countdown = original.GetComponentInChildren<Resonance.Match.CountDownHandler>(true);
            using var oldCountdown = new SerializedObject(countdown);
            var prematch = (GameObject)BindToClone(original, root, oldCountdown, "Content", data, "prematchContent");
            BindToClone(original, root, oldCountdown, "CountDownText", data, "prematchText");
            SetReference(data, "prematchSource", CloneReference(original, root, countdown.GetComponent<AudioSource>()));
            SetReference(data, "prematchAudio", countdown.CountAudio);
            ActivateAncestors(prematch.transform, root.transform);
            prematch.SetActive(false);
            data.ApplyModifiedPropertiesWithoutUndo();
            BindMatchSummary(original, root);
            BindMatchChat(original, root);

            var events = root.transform.Find("EventSystem");
            if (events != null) events.gameObject.SetActive(true);
        }

        internal static void BindWeaponPickupView(GameObject original, GameObject root)
        {
            var source = original.GetComponentInChildren<PickUpUI>(true);
            var view = GetOrAdd<FusionWeaponPickupView>(root);
            using var data = new SerializedObject(view);
            var content = (GameObject)CloneReference(original, root, source.content);
            SetReference(data, "content", content);
            SetReference(data, "mainText", CloneReference(original, root, source.mainText));
            SetReference(data, "keyText", CloneReference(original, root, source.keyText));
            SetReference(data, "icon", CloneReference(original, root, source.iconImg));
            foreach (var input in source.content.GetComponentsInChildren<Button>(true))
            {
                for (int i = 0; i < input.onClick.GetPersistentEventCount(); i++)
                {
                    if (input.onClick.GetPersistentMethodName(i) != nameof(PickUpUI.OnPickUpClicked)) continue;
                    var target = (Button)CloneReference(original, root, input);
                    UnityEventTools.RegisterPersistentListener(target.onClick, i, view.PickUp);
                }
            }
            ActivateAncestors(content.transform, root.transform);
            content.SetActive(false);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void BindTeamButtons(GameObject original, GameObject root)
        {
            var oldUi = original.GetComponentInChildren<UIReferences>(true);
            var observer = original.GetComponentInChildren<ObserverMode>(true);
            var pause = root.GetComponent<FusionPauseMenu>();
            using var data = new SerializedObject(pause);
            using var oldObserver = new SerializedObject(observer);
            var observerContent = (GameObject)oldObserver.FindProperty("content").objectReferenceValue;
            var leaveSource = observerContent.GetComponentsInChildren<Button>(true)
                .Single(button => button.onClick.GetPersistentTarget(0) == observer);
            var leave = (Button)CloneReference(original, root, leaveSource);
            var content = (GameObject)data.FindProperty("content").objectReferenceValue;
            var resume = content.GetComponentsInChildren<Button>(true).Single(button => button.name == "Resume");
            SetReference(data, "resume", resume);
            data.FindProperty("leaveSpectatorWithEscape").boolValue = observer.leaveSpectatorWithEscape;

            var scoreboard = oldUi.playerScoreboards;
            BindJoinButton(scoreboard.OneTeamScoreboard, "joinFree");
            BindJoinButton(scoreboard.TwoTeamScoreboards[0], "joinFirst");
            BindJoinButton(scoreboard.TwoTeamScoreboards[1], "joinSecond");
            BindClick(((GameObject)data.FindProperty("changeTeam").objectReferenceValue).GetComponent<Button>(), pause.ChangeTeam);
            BindClick(((GameObject)data.FindProperty("spectator").objectReferenceValue).GetComponent<Button>(), pause.EnterSpectator);
            BindClick(leave, pause.LeaveSpectator);
            BindLeaveConfirmation(original, root, oldUi.leaveRoomConfirmation, data);
            data.ApplyModifiedPropertiesWithoutUndo();

            void BindJoinButton(PlayerScoreboardTable table, string field)
            {
                var button = (Button)CloneReference(original, root, table.joinButton.GetComponent<Button>());
                SetReference(data, field, button);
                ClearClick(button);
                UnityEventTools.AddIntPersistentListener(button.onClick, pause.JoinTeam, (int)table.team);
                EditorUtility.SetDirty(button);
            }

            void BindClick(Button button, UnityEngine.Events.UnityAction action)
            {
                ClearClick(button);
                UnityEventTools.AddPersistentListener(button.onClick, action);
                EditorUtility.SetDirty(button);
            }
        }

        private static void BindLeaveConfirmation(GameObject original, GameObject root, ConfirmationWindow source,
            SerializedObject destination)
        {
            var target = (GameObject)CloneReference(original, root, source.gameObject);
            var confirmation = GetOrAdd<ConfirmationWindow>(target);
            using var data = new SerializedObject(confirmation);
            using var originalData = new SerializedObject(source);
            BindToClone(original, root, originalData, "descriptionText", data, "descriptionText");
            BindToClone(original, root, originalData, "descriptionTextTMP", data, "descriptionTextTMP");
            BindToClone(original, root, originalData, "confirmationTextTMP", data, "confirmationTextTMP");
            BindToClone(original, root, originalData, "content", data, "content");
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (var authoredButton in source.GetComponentsInChildren<Button>(true))
            {
                var button = (Button)CloneReference(original, root, authoredButton);
                ClearClick(button);
                UnityEventTools.AddPersistentListener(button.onClick,
                    authoredButton.onClick.GetPersistentMethodName(0) == nameof(ConfirmationWindow.Confirm)
                        ? confirmation.Confirm : confirmation.Cancel);
                EditorUtility.SetDirty(button);
            }
            SetReference(destination, "leaveConfirmation", confirmation);
        }

        public static void BindDamageIndicator(GameObject original, GameObject root)
        {
            var source = original.GetComponentInChildren<DamageIndicator>(true);
            var target = (GameObject)CloneReference(original, root, source.gameObject);
            var indicator = GetOrAdd<FusionDamageIndicator>(target);
            using var data = new SerializedObject(indicator);
            SetReference(data, "pivot", CloneReference(original, root, source.indicatorPivot));
            SetReference(data, "indicator", CloneReference(original, root, source.indicatorAlpha));
            data.ApplyModifiedPropertiesWithoutUndo();
            target.SetActive(source.gameObject.activeSelf);
            using var hud = new SerializedObject(root.GetComponents<MonoBehaviour>()
                .Single(component => component.GetType().Name == "FusionMatchHud"));
            SetReference(hud, "damageIndicator", indicator);
            hud.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void BindKillFeed(GameObject original, GameObject root)
        {
            var source = original.GetComponentInChildren<KillReportUI>(true);
            var target = (GameObject)CloneReference(original, root, source.gameObject);
            var template = (GameObject)CloneReference(original, root, source.KillfeedPrefab);
            var row = GetOrAdd<FusionKillFeedRow>(template);
            using var oldRow = new SerializedObject(source.KillfeedPrefab.GetComponent<KillReportBinding>());
            using var rowData = new SerializedObject(row);
            BindToClone(original, root, oldRow, "KillerText", rowData, "killer");
            BindToClone(original, root, oldRow, "KilledText", rowData, "victim");
            BindToClone(original, root, oldRow, "WeaponText", rowData, "weaponText");
            BindToClone(original, root, oldRow, "WeaponIconImg", rowData, "weaponIcon");
            BindToClone(original, root, oldRow, "KillTypeImage", rowData, "headshotIcon");
            SetReference(rowData, "opacity", template.GetComponent<CanvasGroup>());
            rowData.ApplyModifiedPropertiesWithoutUndo();
            template.SetActive(false);

            var feed = GetOrAdd<FusionKillFeed>(target);
            using var data = new SerializedObject(feed);
            SetReference(data, "template", row);
            SetReference(data, "panel", CloneReference(original, root, source.KillfeedPanel));
            data.FindProperty("rowCount").intValue = source.numberOfPooledPrefabs;
            data.FindProperty("showKillReport").boolValue = original.GetComponentInChildren<UIReferences>(true)
                .UIMask.HasFlag(Resonance.Foundation.RoomUILayers.KillReport);
            var notifier = original.GetComponentInChildren<KillNotifier>(true);
            ((GameObject)CloneReference(original, root, notifier.gameObject)).SetActive(notifier.gameObject.activeSelf);
            SetReference(data, "personalList", CloneReference(original, root, notifier.multipleNotifierRoot));
            SetReference(data, "personalPanel", CloneReference(original, root, notifier.panelRect));
            SetReference(data, "personalTemplate", BindPersonalNotice(notifier.notificationTemplate.GetComponent<KillNoticeUI>()));
            SetReference(data, "personalQueue", BindPersonalNotice(notifier.staticNotification));
            data.FindProperty("personalDuration").floatValue = notifier.IndividualShowTime;
            data.ApplyModifiedPropertiesWithoutUndo();
            target.SetActive(source.gameObject.activeSelf);
            using var hud = new SerializedObject(root.GetComponents<MonoBehaviour>()
                .Single(component => component.GetType().Name == "FusionMatchHud"));
            SetReference(hud, "killFeed", feed);
            hud.ApplyModifiedPropertiesWithoutUndo();

            FusionKillNotice BindPersonalNotice(KillNoticeUI sourceNotice)
            {
                var targetNotice = (GameObject)CloneReference(original, root, sourceNotice.gameObject);
                var notice = GetOrAdd<FusionKillNotice>(targetNotice);
                using var sourceData = new SerializedObject(sourceNotice);
                using var targetData = new SerializedObject(notice);
                BindToClone(original, root, sourceData, "NameText", targetData, "subject");
                BindToClone(original, root, sourceData, "ValueText", targetData, "value");
                BindToClone(original, root, sourceData, "ExtraText", targetData, "extra");
                BindToClone(original, root, sourceData, "CircleAnim", targetData, "circle");
                SetReference(targetData, "animator", targetNotice.GetComponent<Animator>());
                SetReference(targetData, "opacity", targetNotice.GetComponent<CanvasGroup>());
                targetData.ApplyModifiedPropertiesWithoutUndo();
                targetNotice.SetActive(false);
                return notice;
            }
        }

        public static void BindWorldMarkers(GameObject root)
        {
            var marker = GetOrAdd<FusionMatchMarkers>(root);
            using var data = new SerializedObject(marker);
            var factions = ProjectConfigRoot.Instance.factions;
            var players = new[] { factions.Team1PlayerPrefab, factions.Team2PlayerPrefab, factions.BotTeam1, factions.BotTeam2 };
            var nameplates = data.FindProperty("nameplates");
            nameplates.arraySize = players.Length;
            for (int index = 0; index < players.Length; index++)
            {
                var actor = (GameObject)players[index].editorAsset;
                var original = actor.GetComponentInChildren<PlayerTagDrawer>(true);
                var plate = nameplates.GetArrayElementAtIndex(index);
                plate.FindPropertyRelative("style").objectReferenceValue = original.StylePreset;
                var anchor = actor.transform.InverseTransformPoint(original.positionReference.position);
                if (index < 2) anchor -= actor.GetComponent<CharacterController>().center;
                plate.FindPropertyRelative("anchor").vector3Value = anchor;
                plate.FindPropertyRelative("distanceModifier").floatValue = original.distanceModifier;
                plate.FindPropertyRelative("hideDistance").floatValue = original.hideDistance;
            }

            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GamePlay/GameModes/FlagCapture.prefab")
                .GetComponentInChildren<Resonance.Match.FlagCaptureMode>(true);
            var points = new[] { source.Team1Flag, source.Team2Flag };
            var flags = data.FindProperty("flags");
            flags.arraySize = points.Length;
            for (int index = 0; index < points.Length; index++)
            {
                var flag = points[index];
                var entry = flags.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("icon").objectReferenceValue = flag.FlagIcon;
                entry.FindPropertyRelative("anchor").vector3Value = flag.transform.InverseTransformPoint(flag.IconTarget.position);
                entry.FindPropertyRelative("size").vector2Value = flag.IconSize;
            }
            SetReference(data, "deathIcon", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Instances/DeathIcon.prefab"));
            data.ApplyModifiedPropertiesWithoutUndo();
            using var hud = new SerializedObject(root.GetComponents<MonoBehaviour>()
                .Single(component => component.GetType().Name == "FusionMatchHud"));
            SetReference(hud, "markers", marker);
            hud.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindMatchChat(GameObject original, GameObject root)
        {
            var originalChat = original.GetComponentInChildren<RoomChat>(true);
            var host = (GameObject)CloneReference(original, root, originalChat.gameObject);
            var view = GetOrAdd<FusionMatchChat>(host);
            using var oldData = new SerializedObject(originalChat);
            using var data = new SerializedObject(view);
            var field = (TMP_InputField)BindToClone(original, root, oldData, "chatInputField", data, "chatInputField");
            BindToClone(original, root, oldData, "chatText", data, "chatText");
            data.FindProperty("messageBufferLength").intValue = originalChat.messageBufferLength;
            data.ApplyModifiedPropertiesWithoutUndo();
            var content = (GameObject)CloneReference(original, root, originalChat.chatUIRoot);
            ActivateAncestors(content.transform, root.transform);
            content.SetActive(true);
            BindButton(field.gameObject, "Send Button", view.SubmitInputField);
            field.gameObject.SetActive(false);
        }

        private static void BindMatchSummary(GameObject original, GameObject root)
        {
            var originalSummary = original.GetComponentInChildren<GameFinishHandler>(true);
            var summary = GetOrAdd<FusionMatchSummary>(root);
            using var oldData = new SerializedObject(originalSummary);
            using var data = new SerializedObject(summary);
            foreach (string field in new[]
            {
                "PlayerNameText", "KillsText", "DeathsText", "ScoreText", "KDRText", "TimePlayedText",
                "WinScoreText", "HeadshotsText", "TotalScoreText", "Content"
            })
                BindToClone(original, root, oldData, field, data, field);
            data.ApplyModifiedPropertiesWithoutUndo();
            var content = (GameObject)data.FindProperty("Content").objectReferenceValue;
            ActivateAncestors(content.transform, root.transform);
            BindButton(content, "ToLobbyButton", summary.GoToLobby);
            content.SetActive(false);
        }

        private static void BindReadyRoom(GameObject original, GameObject destination)
        {
            var source = original.GetComponentInChildren<ReadyRoomUI>(true);
            var node = (GameObject)CloneReference(original, destination, source.gameObject);
            var view = GetOrAdd<FusionReadyRoomView>(node);
            using var originalData = new SerializedObject(source);
            using var viewData = new SerializedObject(view);
            foreach (string field in new[]
            {
                "Content", "LoadingMapUI", "StartScreen", "waitingRequiredPlayersUI", "PlayerListPanel",
                "RoomNameText", "MapNameText", "GameModeText", "TimeText", "GoalText", "BotsText",
                "PlayerCountText", "MapPreview"
            })
                BindToClone(original, destination, originalData, field, viewData, field);
            foreach (string field in new[] { "PlayerListHeaders", "readyButtons" })
            {
                var originalList = originalData.FindProperty(field);
                var list = viewData.FindProperty(field);
                list.arraySize = originalList.arraySize;
                for (int i = 0; i < list.arraySize; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = CloneReference(original, destination,
                        originalList.GetArrayElementAtIndex(i).objectReferenceValue);
            }
            var content = (GameObject)viewData.FindProperty("Content").objectReferenceValue;
            BindReadyRoomPlayer(source, content, viewData);
            viewData.ApplyModifiedPropertiesWithoutUndo();
            BindButton(content, "Ready/Client Ready", view.SetLocalReady);
            BindButton(content, "Ready/Master Start", view.MasterStartTheGame);
            BindButton(content, "Ready/Enter As Spectator Button", view.EnterAsSpectator);
            BindButton(content, "Ready/Back", view.LeaveRoom);
            content.SetActive(false);
        }

        private static void BindReadyRoomPlayer(ReadyRoomUI source, GameObject content, SerializedObject viewData)
        {
            var field = viewData.FindProperty("ReadyPlayerPrefab");
            if (field.objectReferenceValue != null) return;
            var original = source.ReadyPlayerPrefab;
            var row = UnityEngine.Object.Instantiate(original, content.transform, false);
            row.name = original.name;
            var view = row.AddComponent<FusionReadyRoomPlayer>();
            using var oldData = new SerializedObject(original.GetComponent<ReadyPlayerUI>());
            using var newData = new SerializedObject(view);
            foreach (string name in new[] { "NameText", "LevelImg", "TeamColorImg", "ReadyUI", "KickButton", "MasterClientUI" })
                BindToClone(original, row, oldData, name, newData, name);
            var kick = (GameObject)newData.FindProperty("KickButton").objectReferenceValue;
            if (kick != null && kick.TryGetComponent<Button>(out var button)) ClearClick(button);
            UnityEngine.Object.DestroyImmediate(row.GetComponent<ReadyPlayerUI>());
            newData.ApplyModifiedPropertiesWithoutUndo();
            row.SetActive(false);
            field.objectReferenceValue = view;
        }

        private static void BindPrivateRoomToggle(GameObject original, GameObject destination)
        {
            var source = original.GetComponentInChildren<LobbyRoomCreatorUI>(true);
            var controller = destination.GetComponentInChildren<LobbyRoomCreatorUI>(true);
            var originalToggle = source.GetComponentsInChildren<Toggle>(true)
                .Single(toggle => toggle.onValueChanged.GetPersistentMethodName(1) == nameof(LobbyRoomCreatorUI.OnChangeRoomPrivate));
            var toggle = (Toggle)CloneReference(original, destination, originalToggle);
            var password = (GameObject)CloneReference(original, destination, originalToggle.onValueChanged.GetPersistentTarget(0));
            for (int i = toggle.onValueChanged.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(toggle.onValueChanged, i);
            UnityEventTools.AddPersistentListener(toggle.onValueChanged, password.SetActive);
            UnityEventTools.AddPersistentListener(toggle.onValueChanged, controller.OnChangeRoomPrivate);
            toggle.SetIsOnWithoutNotify(originalToggle.isOn);
            password.SetActive(originalToggle.isOn);
        }

        private static void BindScoreboard(GameObject original, GameObject root, PlayerScoreboard old, SerializedObject data)
        {
            PlayerScoreboardTable free = old.OneTeamScoreboard;
            PlayerScoreboardTable first = old.TwoTeamScoreboards[0];
            PlayerScoreboardTable second = old.TwoTeamScoreboards[1];
            SetReference(data, "freeTable", CloneReference(original, root, free.gameObject));
            SetReference(data, "firstTable", CloneReference(original, root, first.gameObject));
            SetReference(data, "secondTable", CloneReference(original, root, second.gameObject));
            SetReference(data, "freeRows", CloneReference(original, root, free.panel));
            SetReference(data, "firstRows", CloneReference(original, root, first.panel));
            SetReference(data, "secondRows", CloneReference(original, root, second.panel));

            var rowSource = old.playerscoreboardUIBinding;
            var template = root.transform.Find("Scoreboard Row Template")?.gameObject;
            if (template == null)
            {
                template = UnityEngine.Object.Instantiate(rowSource, root.transform, false);
                template.name = "Scoreboard Row Template";
                if (template.TryGetComponent<PlayerScoreboardUI>(out var oldRow))
                    UnityEngine.Object.DestroyImmediate(oldRow);
            }
            template.SetActive(false);
            var row = GetOrAdd<FusionScoreboardRow>(template);
            using var oldRowData = new SerializedObject(rowSource.GetComponent<PlayerScoreboardUI>());
            using var rowData = new SerializedObject(row);
            BindToClone(rowSource, template, oldRowData, "NameText", rowData, "playerName");
            BindToClone(rowSource, template, oldRowData, "KillsText", rowData, "kills");
            BindToClone(rowSource, template, oldRowData, "DeathsText", rowData, "deaths");
            BindToClone(rowSource, template, oldRowData, "ScoreText", rowData, "score");
            BindToClone(rowSource, template, oldRowData, "localHighlight", rowData, "highlight");
            if (oldRowData.FindProperty("KickButton").objectReferenceValue is GameObject kick)
                ((GameObject)CloneReference(rowSource, template, kick)).SetActive(false);
            if (oldRowData.FindProperty("LevelIcon").objectReferenceValue is Component level)
                ((GameObject)CloneReference(rowSource, template, level.gameObject)).SetActive(false);
            rowData.ApplyModifiedPropertiesWithoutUndo();
            SetReference(data, "rowTemplate", row);
        }

        private static UnityEngine.Object BindToClone(GameObject original, GameObject target,
            SerializedObject source, string sourceField, SerializedObject destination, string destinationField)
        {
            var reference = CloneReference(original, target, source.FindProperty(sourceField).objectReferenceValue);
            SetReference(destination, destinationField, reference);
            return reference;
        }

        private static UnityEngine.Object CloneReference(GameObject original, GameObject target, UnityEngine.Object reference)
        {
            if (reference == null) return null;
            var transform = reference is GameObject node ? node.transform : ((Component)reference).transform;
            var counterpart = FindInPrefab(transform, original.transform, target.transform);
            return reference is GameObject ? counterpart.gameObject : counterpart.GetComponent(reference.GetType());
        }

        private static void ActivateAncestors(Transform node, Transform root)
        {
            for (var parent = node.parent; parent != null && parent != root; parent = parent.parent)
                parent.gameObject.SetActive(true);
        }

        private static void BindButton(GameObject content, string path, UnityEngine.Events.UnityAction action)
        {
            var button = content.transform.Find(path).GetComponent<Button>();
            ClearClick(button);
            UnityEventTools.AddPersistentListener(button.onClick, action);
        }

        private static void ClearClick(Button button)
        {
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
        }

        private static void CopyAuthoredLayout(Transform original, Transform target)
        {
            if (original is RectTransform from && target is RectTransform to)
            {
                to.anchorMin = from.anchorMin;
                to.anchorMax = from.anchorMax;
                to.pivot = from.pivot;
                to.sizeDelta = from.sizeDelta;
                to.anchoredPosition3D = from.anchoredPosition3D;
                to.localScale = from.localScale;
                to.localRotation = from.localRotation;
            }

            if (original.TryGetComponent<TMP_Text>(out var text) && target.TryGetComponent<TMP_Text>(out var copy))
            {
                copy.font = text.font;
                if (text.fontSharedMaterial != null) copy.fontSharedMaterial = text.fontSharedMaterial;
                copy.fontSize = text.fontSize;
                copy.color = text.color;
                copy.enableWordWrapping = text.enableWordWrapping;
                copy.text = text.text;
                copy.alignment = text.alignment;
            }

            var positions = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Transform child in original)
            {
                positions.TryGetValue(child.name, out int occurrence);
                positions[child.name] = occurrence + 1;
                int matches = 0;
                foreach (Transform counterpart in target)
                {
                    if (counterpart.name != child.name || matches++ != occurrence) continue;
                    CopyAuthoredLayout(child, counterpart);
                    break;
                }
            }
        }
    }
}
