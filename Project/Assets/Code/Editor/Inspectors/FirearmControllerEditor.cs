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

    [CustomEditor(typeof(FirearmController))]
    public partial class FirearmControllerEditor : UnityEditor.Editor
    {

        private ReorderableList list;
        private ProjectConfigRoot GameData;
        private FirearmController script;
        bool allowSceneObjects;
        private GameObject AimReference;
        PlayerRig playerReferences;
        FirearmInventory GunManager;
        Texture2D aimIcon;
        private int oldID = -1;

        private void OnEnable()
        {
            list = new ReorderableList(serializedObject, serializedObject.FindProperty("OnAmmoLauncher"), true, true, true, true);
            list.drawElementCallback = (Rect rect, int index, bool isActive, bool isFocused) =>
            {
                var element = list.serializedProperty.GetArrayElementAtIndex(index);
                rect.y += 2;
                EditorGUI.PropertyField(new Rect(rect.x, rect.y, rect.width, EditorGUIUtility.singleLineHeight), element, GUIContent.none);
            };
            list.drawHeaderCallback = (Rect rect) => { EditorGUI.LabelField(rect, "无弹药时禁用"); };
            GameData = ProjectConfigRoot.Instance;
            script = (FirearmController)target;
            playerReferences = script.transform.GetComponentInParent<PlayerRig>();
            if (playerReferences != null) { AimReference = playerReferences.playerSettings.AimPositionReference; }
            aimIcon = EditorGUIUtility.IconContent("ViewToolZoom").image as Texture2D;
            if (script != null)
            {
                GunManager = script.transform.parent.GetComponent<FirearmInventory>();
                script.weaponRenderers = script.transform.GetComponentsInChildren<Renderer>();
                if (script.playerSettings == null) { script.playerSettings = script.transform.root.GetComponent<PlayerConfig>(); }
            }

            SceneView.duringSceneGui -= this.OnSceneGUI;
            SceneView.duringSceneGui += this.OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= this.OnSceneGUI;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.UpdateIfRequiredOrScript();
            allowSceneObjects = !EditorUtility.IsPersistent(script);
            EditorGUI.BeginChangeCheck();
            DrawGlobalSettings();
            EditorGUILayout.BeginVertical("box");
            if (script.Info.Type == FirearmType.Machinegun || script.Info.Type == FirearmType.Pistol || script.Info.Type == FirearmType.Sniper)
            {
                DrawSeparator("瞄准设置");
                DrawAimSettings();
                EditorGUILayout.Space();
                DrawSeparator("References");
                EditorGUILayout.BeginVertical("box");
                script.muzzlePoint = EditorGUILayout.ObjectField("开火点", script.muzzlePoint, typeof(UnityEngine.Transform), allowSceneObjects) as UnityEngine.Transform;
                script.weaponFX = EditorGUILayout.ObjectField("武器特效", script.weaponFX, typeof(WeaponEffects), true) as WeaponEffects;
                if (script.weaponFX == null)
                {
                    script.muzzleFlash = EditorGUILayout.ObjectField("枪口火焰", script.muzzleFlash, typeof(ParticleSystem), allowSceneObjects) as UnityEngine.ParticleSystem;
                    script.shell = EditorGUILayout.ObjectField("弹壳", script.shell, typeof(ParticleSystem), allowSceneObjects) as ParticleSystem;
                }
                EditorGUILayout.EndVertical();

                DrawSeparator("Settings");
                EditorGUILayout.BeginVertical("box");
                script.BulletName = EditorGUILayout.TextField("子弹", script.BulletName, EditorStyles.helpBox);
                script.bulletSpeed = EditorGUILayout.FloatField("子弹速度", script.bulletSpeed);
                script.bulletDropFactor = EditorGUILayout.Slider("子弹下坠系数", script.bulletDropFactor, 0, 10);
                script.impactForce = EditorGUILayout.IntSlider("冲击力", script.impactForce, 0, 30);
                script.delayFireOnSprinting = EditorGUILayout.Slider("冲刺后首发延迟", script.delayFireOnSprinting, 0, 1);
                EditorGUILayout.Space();
                DrawRecoil();
                EditorGUILayout.Space();
                DrawAmmoSettings();
                EditorGUILayout.Space();
                DrawSpreadSettings();
                EditorGUILayout.EndVertical();

                DrawAudioSettings();

            }
            else
            if (script.Info.Type == FirearmType.Burst)
            {
                DrawSeparator("枪械设置");
                DrawAimSettings();
                DrawSeparator("References");
                script.muzzlePoint = EditorGUILayout.ObjectField("开火点", script.muzzlePoint, typeof(UnityEngine.Transform), allowSceneObjects) as UnityEngine.Transform;
                script.weaponFX = EditorGUILayout.ObjectField("武器特效", script.weaponFX, typeof(WeaponEffects), true) as WeaponEffects;
                if (script.weaponFX == null)
                {
                    script.muzzleFlash = EditorGUILayout.ObjectField("枪口火焰", script.muzzleFlash, typeof(ParticleSystem), allowSceneObjects) as ParticleSystem;
                    script.shell = EditorGUILayout.ObjectField("弹壳", script.shell, typeof(ParticleSystem), allowSceneObjects) as ParticleSystem;
                }
                DrawSeparator("Settings");
                script.BulletName = EditorGUILayout.TextField("子弹", script.BulletName, EditorStyles.helpBox);
                script.roundsPerBurst = EditorGUILayout.IntSlider("每轮点射发数", script.roundsPerBurst, 1, 10);
                script.lagBetweenBurst = EditorGUILayout.Slider("点射间隔", script.lagBetweenBurst, 0.01f, 5.0f);
                script.bulletSpeed = EditorGUILayout.FloatField("子弹速度", script.bulletSpeed);
                script.bulletDropFactor = EditorGUILayout.Slider("子弹下坠系数", script.bulletDropFactor, 0, 10);
                script.impactForce = EditorGUILayout.IntField("冲击力", script.impactForce);
                script.delayFireOnSprinting = EditorGUILayout.Slider("冲刺后首发延迟", script.delayFireOnSprinting, 0, 1);
                EditorGUILayout.Space();
                DrawRecoil();
                EditorGUILayout.Space();
                DrawAmmoSettings();
                EditorGUILayout.Space();
                DrawSpreadSettings();
                DrawAudioSettings();
            }
            else
            if (script.Info.Type == FirearmType.Shotgun)
            {
                DrawSeparator("霰弹枪设置");
                DrawAimSettings();
                DrawSeparator("References");
                script.muzzlePoint = EditorGUILayout.ObjectField("开火点", script.muzzlePoint, typeof(UnityEngine.Transform), allowSceneObjects) as UnityEngine.Transform;
                script.weaponFX = EditorGUILayout.ObjectField("武器特效", script.weaponFX, typeof(WeaponEffects), true) as WeaponEffects;
                if (script.weaponFX == null)
                {
                    script.muzzleFlash = EditorGUILayout.ObjectField("枪口火焰", script.muzzleFlash, typeof(ParticleSystem), allowSceneObjects) as ParticleSystem;
                    script.shell = EditorGUILayout.ObjectField("弹壳", script.shell, typeof(ParticleSystem), allowSceneObjects) as ParticleSystem;
                }
                DrawSeparator("Settings");
                script.BulletName = EditorGUILayout.TextField("子弹", script.BulletName, EditorStyles.helpBox);
                script.pelletsPerShot = EditorGUILayout.IntSlider("每次射击弹丸数", script.pelletsPerShot, 1, 10);
                script.bulletSpeed = EditorGUILayout.FloatField("子弹速度", script.bulletSpeed);
                script.impactForce = EditorGUILayout.IntField("冲击力", script.impactForce);
                script.delayFireOnSprinting = EditorGUILayout.Slider("冲刺后首发延迟", script.delayFireOnSprinting, 0, 1);
                EditorGUILayout.Space();
                DrawRecoil();
                EditorGUILayout.Space();
                DrawAmmoSettings();
                EditorGUILayout.Space();
                DrawSpreadSettings();
                DrawAudioSettings();
            }
            else
            if (script.Info.Type == FirearmType.Grenade)
            {
                DrawSeparator("手雷设置");
                EditorGUILayout.Space();
                script.grenade = EditorGUILayout.ObjectField("手雷", script.grenade, typeof(UnityEngine.GameObject), allowSceneObjects) as UnityEngine.GameObject;
                script.muzzlePoint = EditorGUILayout.ObjectField("开火点", script.muzzlePoint, typeof(UnityEngine.Transform), allowSceneObjects) as UnityEngine.Transform;
                DrawSeparator("Settings");
                script.ThrowByAnimation = EditorGUILayout.ToggleLeft("按动画事件投掷", script.ThrowByAnimation, EditorStyles.toolbarButton);
                script.canBeTakenWhenIsEmpty = EditorGUILayout.ToggleLeft("空仓时可被拾取", script.canBeTakenWhenIsEmpty, EditorStyles.toolbarButton);
                GUILayout.Space(2);
                if (!script.ThrowByAnimation)
                {
                    script.DelayFire = EditorGUILayout.FloatField("开火延迟", script.DelayFire);
                }
                script.bulletSpeed = EditorGUILayout.FloatField("投射物速度", script.bulletSpeed);
                script.bulletDropFactor = EditorGUILayout.FloatField("向上力度", script.bulletDropFactor);
                script.impactForce = EditorGUILayout.IntField("冲击力", script.impactForce);
                script.m_AllowQuickFire = EditorGUILayout.ToggleLeft("允许快速开火", script.m_AllowQuickFire, EditorStyles.toolbarButton);
                EditorGUILayout.Space();
                DrawRecoil();
                EditorGUILayout.Space();
                DrawAmmoSettings();
                EditorGUILayout.Space();
                list.DoLayoutList();
                DrawAudioSettings();

            }
            else if (script.Info.Type == FirearmType.Launcher)
            {
                DrawAimSettings();
                DrawSeparator("发射器设置");
                DrawWeaponBinding();
                EditorGUILayout.Space();
                DrawBullet();
                script.muzzlePoint = EditorGUILayout.ObjectField("开火点", script.muzzlePoint, typeof(UnityEngine.Transform), allowSceneObjects) as UnityEngine.Transform;
                script.weaponFX = EditorGUILayout.ObjectField("武器特效", script.weaponFX, typeof(WeaponEffects), true) as WeaponEffects;
                if (script.weaponFX == null)
                {
                    script.muzzleFlash = EditorGUILayout.ObjectField("开火特效", script.muzzleFlash, typeof(ParticleSystem), true) as ParticleSystem;
                }
                script.bulletSpeed = EditorGUILayout.FloatField("投射物力度", script.bulletSpeed);
                script.impactForce = EditorGUILayout.IntField("冲击力", script.impactForce);
                script.delayFireOnSprinting = EditorGUILayout.Slider("冲刺后首发延迟", script.delayFireOnSprinting, 0, 1);
                script.m_AllowQuickFire = EditorGUILayout.ToggleLeft("允许快速开火", script.m_AllowQuickFire, EditorStyles.toolbarButton);
                EditorGUILayout.Space();
                DrawAmmoSettings();
                EditorGUILayout.Space();
                DrawRecoil();
                EditorGUILayout.Space();
                DrawAudioSettings();
            }
            if (script.Info.Type == FirearmType.Knife)
            {
                DrawSeparator("匕首设置");
                EditorGUILayout.Space();
                script.BulletName = EditorGUILayout.TextField("子弹", script.BulletName, EditorStyles.helpBox);
                script.impactEffect = EditorGUILayout.ObjectField("命中特效", script.impactEffect, typeof(UnityEngine.GameObject), allowSceneObjects) as UnityEngine.GameObject;
                DrawSeparator("Settings");
                script.bulletSpeed = EditorGUILayout.FloatField("射线速度", script.bulletSpeed);
                script.impactForce = EditorGUILayout.IntSlider("冲击力", script.impactForce, 0, 30);
                script.m_AllowQuickFire = EditorGUILayout.ToggleLeft("允许快速开火", script.m_AllowQuickFire, EditorStyles.toolbarButton);
                EditorGUILayout.Space();
                DrawSeparator("音频设置");
                EditorGUILayout.BeginVertical("box");
                script.FireSound = EditorGUILayout.ObjectField("开火音效", script.FireSound, typeof(UnityEngine.AudioClip), allowSceneObjects) as UnityEngine.AudioClip;
                script.TakeSound = EditorGUILayout.ObjectField("拾取音效", script.TakeSound, typeof(UnityEngine.AudioClip), allowSceneObjects) as UnityEngine.AudioClip;
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndVertical();

            if (GunManager != null && !GunManager.AllGuns.Contains(script))
            {
                EditorGUILayout.BeginVertical();
                EditorGUILayout.HelpBox("这把武器尚未加入 FirearmInventory 列表，现在添加？", MessageType.Info);
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("添加到列表", EditorStyles.toolbarButton))
                {
                    if (GunManager != null)
                    {
                        GunManager.AllGuns.Add(script);
                        EditorUtility.SetDirty(GunManager);
                    }
                }
                GUILayout.Space(20);
                GUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }
    }
}
