using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Combat;
using Resonance.Actors;
using Resonance.Multiplayer;
using Resonance.World;
namespace Resonance.Editor
{

    public partial class FirearmControllerEditor
    {
        void DrawGlobalSettings()
        {
            EditorGUILayout.BeginVertical("box");
            GUILayout.BeginHorizontal();
            GUILayout.Label("武器信息", EditorStyles.toolbarButton);
            if (playerReferences != null)
            {
                GUILayout.Space(2);
                if (GUILayout.Button("游戏数据", EditorStyles.toolbarButton, GUILayout.Width(70)))
                {
                    Selection.activeObject = ProjectConfigRoot.Instance;
                    EditorGUIUtility.PingObject(ProjectConfigRoot.Instance);
                }
            }
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();
            script.WeaponID = EditorGUILayout.Popup("武器 ID ", script.WeaponID, GameData.WeaponStringList());
            if (oldID != script.WeaponID)
            {
                script.Info = null;
                oldID = script.WeaponID;
            }
            script.Info.Type = ProjectConfigRoot.Instance.GetWeapon(script.WeaponID).Type;
            FirearmType t = script.Info.Type;
            if (t == FirearmType.Machinegun || t == FirearmType.Pistol || t == FirearmType.Burst)
            {
                EditorGUILayout.BeginHorizontal("box");
                int w = ((int)EditorGUIUtility.currentViewWidth / 3) - 25;
                GUI.enabled = t != FirearmType.Machinegun;
                script.CanAuto = EditorGUILayout.ToggleLeft("Auto", script.CanAuto, GUILayout.Width(w));
                GUI.enabled = t != FirearmType.Burst;
                script.CanSemi = EditorGUILayout.ToggleLeft("Semi", script.CanSemi, GUILayout.Width(w));
                GUI.enabled = t != FirearmType.Pistol;
                script.CanSingle = EditorGUILayout.ToggleLeft("Single", script.CanSingle, GUILayout.Width(w));
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
            }
            script.CrossHairScale = EditorGUILayout.Slider("准星缩放： ", script.CrossHairScale, 1, 30);
            EditorGUILayout.EndVertical();
        }

        void DrawAimSettings()
        {
            EditorGUILayout.BeginVertical("box");
            GUILayout.BeginHorizontal();
            script.AimPosition = EditorGUILayout.Vector3Field("瞄准位置", script.AimPosition);
            if (AimReference != null && script.gameObject.activeSelf)
            {
                EditorStyles.toolbarButton.richText = true;
                Color ac = (AimReference.activeSelf) ? Color.red : Color.yellow;
                GUI.color = ac;
                if (GUILayout.Button(new GUIContent(aimIcon, "模拟瞄准"), EditorStyles.toolbarButton, GUILayout.Width(25)))
                {
                    AimReference.SetActive(!AimReference.activeSelf);
                    if (AimReference.activeSelf)
                    {
                        script._defaultPosition = script.transform.localPosition;
                        script._defaultRotation = script.transform.localEulerAngles;
                        script.transform.localPosition = script.AimPosition;
                        script.transform.localEulerAngles = script.aimRotation;
                        script._aimRecord = true;
                        ActiveEditorTracker.sharedTracker.isLocked = true;
                    }
                    else if (script._aimRecord)
                    {
                        script.AimPosition = script.transform.localPosition;
                        script.aimRotation = script.transform.localEulerAngles;
                        script.transform.localPosition = script._defaultPosition;
                        script.transform.localEulerAngles = script._defaultRotation;
                        script._aimRecord = false;
                        serializedObject.ApplyModifiedProperties();
                        EditorUtility.SetDirty(target);
                        ActiveEditorTracker.sharedTracker.isLocked = false;
                    }
                }
            }
            GUI.color = Color.white;
            GUILayout.EndHorizontal();
            script.aimRotation = EditorGUILayout.Vector3Field("瞄准旋转", script.aimRotation);
            GUILayout.Space(2);
            script.useSmooth = EditorGUILayout.ToggleLeft("平滑瞄准", script.useSmooth, EditorStyles.toolbarButton);
            GUILayout.Space(2);
            script.aimZoom = EditorGUILayout.Slider("瞄准视野 变焦", script.aimZoom, 0.0f, 179);
            script.AimSmooth = EditorGUILayout.Slider("瞄准平滑", script.AimSmooth, 0.01f, 30f);
            EditorGUILayout.EndVertical();
        }

        void DrawWeaponBinding()
        {
            GUILayout.BeginVertical("box");
            script.customWeapon = EditorGUILayout.ObjectField("自定义武器逻辑", script.customWeapon, typeof(LauncherFirearm), true) as LauncherFirearm;
            GUILayout.EndVertical();
        }

        void DrawBullet()
        {
            script.bulletInstanceMethod = (FirearmController.ShotInstanceMethod)EditorGUILayout.EnumPopup("投射物实例化方式", script.bulletInstanceMethod, EditorStyles.toolbarDropDown);
            GUILayout.Space(2);
            if (script.bulletInstanceMethod == FirearmController.ShotInstanceMethod.Pooled)
            {
                script.BulletName = EditorGUILayout.TextField("子弹", script.BulletName, EditorStyles.helpBox);
            }
            else
            {
                script.bulletPrefab = EditorGUILayout.ObjectField("子弹预制体", script.bulletPrefab, typeof(GameObject), false) as GameObject;
            }
        }

        void DrawAmmoSettings()
        {
            script.AutoReload = EditorGUILayout.ToggleLeft("自动装弹", script.AutoReload, EditorStyles.toolbarButton);
            GUILayout.Space(2);
            if (script.Info.Type == FirearmType.Sniper || script.Info.Type == FirearmType.Shotgun)
            {
                script.reloadPer = (FirearmController.ReloadPer)EditorGUILayout.EnumPopup("换弹间隔", script.reloadPer, EditorStyles.toolbarPopup);
                GUILayout.Space(2);
            }
            else
            {
                script.reloadPer = FirearmController.ReloadPer.Magazine;
            }
            script.bulletsPerClip = EditorGUILayout.IntField("每弹匣弹药", script.bulletsPerClip);
            script.numberOfClips = EditorGUILayout.IntSlider("弹匣数量", script.numberOfClips, 0, script.maxNumberOfClips);
            script.maxNumberOfClips = EditorGUILayout.IntField("最大弹匣数", script.maxNumberOfClips);
        }

        void DrawRecoil()
        {
            script.shakerPreset = EditorGUILayout.ObjectField("震动程度", script.shakerPreset, typeof(ShakePreset), false) as ShakePreset;
            script.RecoilAmount = EditorGUILayout.Slider("Recoil", script.RecoilAmount, 0.1f, 10);
            script.RecoilSpeed = EditorGUILayout.Slider("后坐力速度", script.RecoilSpeed, 1, 10);
        }

        void DrawSpreadSettings()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("散布范围", GUILayout.Width(EditorGUIUtility.labelWidth - 10));
                script.spreadMinMax.x = EditorGUILayout.FloatField(script.spreadMinMax.x, GUILayout.Width(30));
                EditorGUILayout.MinMaxSlider(ref script.spreadMinMax.x, ref script.spreadMinMax.y, 0, 7);
                script.spreadMinMax.y = EditorGUILayout.FloatField(script.spreadMinMax.y, GUILayout.Width(30));
            }
            script.spreadAimMultiplier = EditorGUILayout.Slider("瞄准散布倍率", script.spreadAimMultiplier, 0, 1);
            script.spreadPerSecond = EditorGUILayout.Slider("每秒散布增量", script.spreadPerSecond, 0, 1);
            script.decreaseSpreadPerSec = EditorGUILayout.Slider("每秒散布衰减", script.decreaseSpreadPerSec, 0, 1);
        }

        void DrawAudioSettings()
        {
            DrawSeparator("音频设置");
            EditorGUILayout.BeginVertical("box");
            script.FireSound = EditorGUILayout.ObjectField("开火音效", script.FireSound, typeof(AudioClip), allowSceneObjects) as AudioClip;
            if (script.Info.Type != FirearmType.Grenade)
            {
                script.DryFireSound = EditorGUILayout.ObjectField("空仓开火音效", script.DryFireSound, typeof(UnityEngine.AudioClip), allowSceneObjects) as UnityEngine.AudioClip;
            }
            if (script.Info.Type == FirearmType.Sniper)
            {
                script.delayForSecondFireSound = EditorGUILayout.Slider("二次开火音效延迟", script.delayForSecondFireSound, 0.0f, 2.0f);
                script.DelaySource = EditorGUILayout.ObjectField("第二音源", script.DelaySource, typeof(UnityEngine.AudioSource), allowSceneObjects) as UnityEngine.AudioSource;
            }
            script.TakeSound = EditorGUILayout.ObjectField("拾取武器音效", script.TakeSound, typeof(UnityEngine.AudioClip), allowSceneObjects) as UnityEngine.AudioClip;
            script.SoundReloadByAnim = EditorGUILayout.ToggleLeft("按动画播放装弹音效", script.SoundReloadByAnim, EditorStyles.toolbarButton);
            if (!script.SoundReloadByAnim)
            {
                script.ReloadSound = EditorGUILayout.ObjectField("换弹开始", script.ReloadSound, typeof(UnityEngine.AudioClip), allowSceneObjects) as UnityEngine.AudioClip;
                script.ReloadSound2 = EditorGUILayout.ObjectField("换弹中段", script.ReloadSound2, typeof(UnityEngine.AudioClip), allowSceneObjects) as UnityEngine.AudioClip;
                script.ReloadSound3 = EditorGUILayout.ObjectField("换弹结束", script.ReloadSound3, typeof(UnityEngine.AudioClip), allowSceneObjects) as UnityEngine.AudioClip;
            }
            EditorGUILayout.EndVertical();
        }

        void OnSceneGUI(SceneView sceneView)
        {
            if (!script._aimRecord || playerReferences == null || playerReferences.playerCamera == null) return;

            Vector3 origin = playerReferences.playerCamera.transform.position;
            Vector3 target = playerReferences.playerCamera.transform.position + (playerReferences.playerCamera.transform.forward * 25);

            Handles.color = Color.yellow;
            Handles.CircleHandleCap(0, origin, Quaternion.identity, 0.2f, EventType.Repaint);
            Handles.DrawDottedLine(origin, target, 3f);
            Handles.color = Color.white;
        }

        void DrawSeparator(string title)
        {
            GUILayout.Label(title, EditorStyles.toolbarButton);
        }
    }
}
