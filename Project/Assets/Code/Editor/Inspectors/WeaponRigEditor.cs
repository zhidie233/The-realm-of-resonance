using UnityEngine;
using UnityEditor;
using UnityEditorInternal;
using UnityEditor.Animations;
using AnimatorController = UnityEditor.Animations.AnimatorController;
using System.Linq;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Combat;
namespace Resonance.Editor
{

    [CustomEditor(typeof(WeaponRigHandler))]
    public partial class WeaponRigEditor : UnityEditor.Editor
    {
        private FirearmController Gun;
        FirearmType gType;
        private ReorderableList list;
        private Animator _animator;
        WeaponRigHandler script;
        bool allowSceneObjects = false;
        AnimationClip WalkAnim;
        AnimationClip RunAnim;

        private void OnEnable()
        {
            script = (WeaponRigHandler)target;
            Gun = script.transform.parent.GetComponent<FirearmController>();
            gType = ProjectConfigRoot.Instance.GetWeapon(Gun.WeaponID).Type;
            if (script.m_AnimationType == WeaponRigHandler.AnimationType.Animator)
            {
                _animator = script.GetComponent<Animator>();
            }
            list = new ReorderableList(serializedObject, serializedObject.FindProperty("FireAnimations"), true, true, true, true);
            list.drawElementCallback = (Rect rect, int index, bool isActive, bool isFocused) =>
            {
                var element = list.serializedProperty.GetArrayElementAtIndex(index);
                rect.y += 2;
                EditorGUI.PropertyField(new Rect(rect.x, rect.y, rect.width, EditorGUIUtility.singleLineHeight), element, GUIContent.none);
            };
            list.drawHeaderCallback = (Rect rect) => { EditorGUI.LabelField(rect, "开火动画");  };
        }

        public override void OnInspectorGUI()
        {
            if(script == null) { script = (WeaponRigHandler)target; }
            EditorGUI.BeginChangeCheck();
            serializedObject.Update();
            allowSceneObjects = !EditorUtility.IsPersistent(script);

            GUILayout.BeginVertical("box");

            GUILayout.BeginVertical("box");
            script.m_AnimationType = (WeaponRigHandler.AnimationType)EditorGUILayout.EnumPopup("动画类型", script.m_AnimationType);
            GUILayout.EndVertical();

            if (script.m_AnimationType == WeaponRigHandler.AnimationType.Animation)
            {
                AnimationGUI();
            }
            else
            {
                AnimatorGUI();
            }
            GUILayout.EndVertical();
            if (Gun.SoundReloadByAnim && gType != FirearmType.Knife)
            {
                GUILayout.BeginVertical("box");
                script.Reload_1 = EditorGUILayout.ObjectField("卸弹音效", script.Reload_1, typeof(AudioClip), allowSceneObjects) as AudioClip;
                script.Reload_2 = EditorGUILayout.ObjectField("装弹音效", script.Reload_2, typeof(AudioClip), allowSceneObjects) as AudioClip;
                script.Reload_3 = EditorGUILayout.ObjectField("滑套音效", script.Reload_3, typeof(AudioClip), allowSceneObjects) as AudioClip;
                GUILayout.EndVertical();
            }
            EditorGUI.EndChangeCheck();
            if (GUI.changed)
            {
                EditorUtility.SetDirty(target);
            }
            serializedObject.ApplyModifiedProperties();
        }

        void AnimatorGUI()
        {
            if (_animator == null)
            {
                _animator = script.GetComponent<Animator>();
                if (_animator == null)
                {
                    EditorGUILayout.HelpBox("该武器没有 Animator 组件！", MessageType.Warning);
                    return;
                }
            }
            if (_animator.runtimeAnimatorController == null)
            {
                EditorGUILayout.HelpBox("该武器的动画器尚未指定。若你已有动画器，请在 Animator 组件中指定；否则可在此创建，" +
                    "把动画片段拖入下方对应字段，然后点击 SetUp 按钮", MessageType.Info);

                GUILayout.BeginVertical("box");
                script.DrawName = EditorGUILayout.ObjectField("掏枪动画", script.DrawName, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                script.TakeOut = EditorGUILayout.ObjectField("收枪动画", script.TakeOut, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                script.SoloFireClip = EditorGUILayout.ObjectField("开火动画", script.SoloFireClip, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                script.FireAimAnimation = EditorGUILayout.ObjectField("瞄准开火动画", script.FireAimAnimation, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                if (gType != FirearmType.Knife)
                {
                    if (Gun.reloadPer == FirearmController.ReloadPer.Bullet)
                    {
                        script.StartReloadAnim = EditorGUILayout.ObjectField("开始换弹", script.StartReloadAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                        script.InsertAnim = EditorGUILayout.ObjectField("插入子弹", script.InsertAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                        script.AfterReloadAnim = EditorGUILayout.ObjectField("换弹后", script.AfterReloadAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    }
                    else
                    {
                        script.ReloadName = EditorGUILayout.ObjectField("换弹动画", script.ReloadName, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    }
                }
                else
                {
                    script.QuickFireAnim = EditorGUILayout.ObjectField("快速开火动画", script.QuickFireAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                }
                if (gType == FirearmType.Grenade || gType == FirearmType.Launcher)
                {
                    script.QuickFireAnim = EditorGUILayout.ObjectField("快速开火动画", script.QuickFireAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                }
                script.IdleClip = EditorGUILayout.ObjectField("待机动画", script.IdleClip, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                script.AnimatedMovements = EditorGUILayout.ToggleLeft("动作自定义动画", script.AnimatedMovements, EditorStyles.toolbarButton);
                GUILayout.Space(4);
                if (script.AnimatedMovements)
                {
                    WalkAnim = EditorGUILayout.ObjectField("行走动画", WalkAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    RunAnim = EditorGUILayout.ObjectField("奔跑动画", RunAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                }
                if (GUILayout.Button("设置", EditorStyles.toolbarButton))
                {
                    CreateAnimator();
                }
                GUILayout.EndVertical();
            }
            else
            {
                GUILayout.BeginHorizontal("box");
                script.DrawName = EditorGUILayout.ObjectField("掏枪动画", script.DrawName, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                script.DrawSpeed = EditorGUILayout.Slider(script.DrawSpeed, 0.1f, 3, GUILayout.Width(125));
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal("box");
                script.TakeOut = EditorGUILayout.ObjectField("收枪动画", script.TakeOut, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                script.HideSpeed = EditorGUILayout.Slider(script.HideSpeed, 0.1f, 3, GUILayout.Width(125));
                GUILayout.EndHorizontal();
                if (gType == FirearmType.Machinegun || gType == FirearmType.Pistol || gType == FirearmType.Burst)
                {
                    script.fireBlendMethod = (WeaponRigHandler.FireBlendMethod)EditorGUILayout.EnumPopup("开火融合方式", script.fireBlendMethod);
                    GUILayout.BeginHorizontal("box");
                    script.SoloFireClip = EditorGUILayout.ObjectField("开火动画", script.SoloFireClip, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    if(script.fireBlendMethod == WeaponRigHandler.FireBlendMethod.FireSpeed || script.fireBlendMethod == WeaponRigHandler.FireBlendMethod.FireSpeedCrossFade)
                    script.FireSpeed = EditorGUILayout.Slider(script.FireSpeed, 0.1f, 3, GUILayout.Width(125));
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal("box");
                    script.FireAimAnimation = EditorGUILayout.ObjectField("瞄准开火动画", script.FireAimAnimation, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal("box");
                    script.ReloadName = EditorGUILayout.ObjectField("换弹动画", script.ReloadName, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    GUILayout.EndHorizontal();
                }
                else if (gType == FirearmType.Shotgun || gType == FirearmType.Sniper)
                {
                    GUILayout.BeginHorizontal("box");
                    script.SoloFireClip = EditorGUILayout.ObjectField("开火动画", script.SoloFireClip, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    script.FireSpeed = EditorGUILayout.Slider(script.FireSpeed, 0.1f, 3, GUILayout.Width(125));
                    GUILayout.EndHorizontal();
                    script.FireAimAnimation = EditorGUILayout.ObjectField("瞄准开火动画", script.FireAimAnimation, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    if (Gun.reloadPer == FirearmController.ReloadPer.Bullet)
                    {
                        GUILayout.BeginHorizontal("box");
                        script.StartReloadAnim = EditorGUILayout.ObjectField("开始换弹", script.StartReloadAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                        GUILayout.EndHorizontal();
                        GUILayout.BeginHorizontal("box");
                        script.InsertAnim = EditorGUILayout.ObjectField("插入子弹", script.InsertAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                        script.InsertSpeed = EditorGUILayout.Slider(script.InsertSpeed, 0.1f, 3, GUILayout.Width(125));
                        GUILayout.EndHorizontal();
                        GUILayout.BeginHorizontal("box");
                        script.AfterReloadAnim = EditorGUILayout.ObjectField("结束换弹", script.AfterReloadAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                        GUILayout.EndHorizontal();
                    }
                    else
                    {
                        GUILayout.BeginHorizontal("box");
                        script.ReloadName = EditorGUILayout.ObjectField("换弹动画", script.ReloadName, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                        GUILayout.EndHorizontal();
                    }
                }
                else if (gType == FirearmType.Grenade || gType == FirearmType.Launcher)
                {
                    GUILayout.BeginHorizontal("box");
                    script.SoloFireClip = EditorGUILayout.ObjectField("开火动画", script.SoloFireClip, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    script.FireSpeed = EditorGUILayout.Slider(script.FireSpeed, 0.1f, 3, GUILayout.Width(125));
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal("box");
                    script.QuickFireAnim = EditorGUILayout.ObjectField("快速开火动画", script.QuickFireAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal("box");
                    script.ReloadName = EditorGUILayout.ObjectField("换弹动画", script.ReloadName, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    GUILayout.EndHorizontal();
                    script.HasParticles = EditorGUILayout.ToggleLeft("使用粒子", script.HasParticles, EditorStyles.toolbarPopup);
                    if (script.HasParticles)
                    {
                        script.ParticleRate = EditorGUILayout.Slider("粒子生成速率", script.ParticleRate, 0.1f, 10);
                        var prop = serializedObject.FindProperty("Particles");
                        serializedObject.Update();
                        EditorGUILayout.PropertyField(prop, true);
                        serializedObject.ApplyModifiedProperties();
                    }
                    GUILayout.Space(2);
                    script.DrawAfterFire = EditorGUILayout.ToggleLeft("开火后绘制", script.DrawAfterFire, EditorStyles.toolbarButton);
                }
                else if (gType == FirearmType.Knife)
                {
                    GUILayout.BeginHorizontal("box");
                    script.FireAimAnimation = EditorGUILayout.ObjectField("开火动画", script.FireAimAnimation, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    script.FireSpeed = EditorGUILayout.Slider(script.FireSpeed, 0.1f, 3, GUILayout.Width(125));
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal("box");
                    script.QuickFireAnim = EditorGUILayout.ObjectField("快速开火动画", script.QuickFireAnim, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                    GUILayout.EndHorizontal();
                }
                GUILayout.BeginHorizontal("box");
                script.IdleClip = EditorGUILayout.ObjectField("待机动画", script.IdleClip, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal("box");
                script.AnimatedMovements = EditorGUILayout.ToggleLeft("动作自定义动画", script.AnimatedMovements, EditorStyles.toolbarButton);
                GUILayout.EndHorizontal();
            }
        }
    }
}
