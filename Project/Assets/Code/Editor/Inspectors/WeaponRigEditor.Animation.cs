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

    public partial class WeaponRigEditor
    {
        void CreateAnimator()
        {
            string lastFolder = PlayerPrefs.GetString("resonancerealm.wanimator.save", "Assets/");
            string path = EditorUtility.SaveFolderPanel("动画器保存文件夹", lastFolder, script.gameObject.name);
            if (string.IsNullOrEmpty(path)) {  return; }

            PlayerPrefs.SetString("resonancerealm.wanimator.save", path);

            path += string.Format("/{0}.controller", Gun.gameObject.name);
            string relativepath = "Assets" + path.Substring(Application.dataPath.Length);
            string copyName = string.Format("Assets/Prefabs/Weapons/Animators/FPWeapon [{0}].controller", gType.ToString());

            if (AssetDatabase.CopyAsset(copyName, relativepath))
            {
                AnimatorController controller = AssetDatabase.LoadAssetAtPath(relativepath, typeof(AnimatorController)) as AnimatorController;
                var rootStateMachine = controller.layers[0].stateMachine;
                var movementStateMachine = controller.layers[1].stateMachine;

                ChildAnimatorState s = rootStateMachine.states.ToList().Find(x => x.state.name == "Draw");
                s.state.motion = script.DrawName;
                s = rootStateMachine.states.ToList().Find(x => x.state.name == "Hide");
                s.state.motion = script.TakeOut;
                s = rootStateMachine.states.ToList().Find(x => x.state.name == "Fire");
                s.state.motion = script.SoloFireClip;
                if (gType != FirearmType.Knife && gType != FirearmType.Grenade)
                {
                    s = rootStateMachine.states.ToList().Find(x => x.state.name == "AimFire");
                    s.state.motion = script.FireAimAnimation;
                }
                else
                {
                    s = rootStateMachine.states.ToList().Find(x => x.state.name == "QuickFire");
                    s.state.motion = script.QuickFireAnim;
                }
                if (gType == FirearmType.Machinegun || gType == FirearmType.Pistol || gType == FirearmType.Burst || gType == FirearmType.Grenade || gType == FirearmType.Launcher)
                {
                    s = rootStateMachine.states.ToList().Find(x => x.state.name == "Reload");
                    s.state.motion = script.ReloadName;
                }
                else if (gType == FirearmType.Sniper || gType == FirearmType.Shotgun)
                {
                    if (Gun.reloadPer != FirearmController.ReloadPer.Bullet)
                    {
                        s = rootStateMachine.states.ToList().Find(x => x.state.name == "Reload");
                        s.state.motion = script.ReloadName;
                    }
                    else
                    {
                        s = rootStateMachine.states.ToList().Find(x => x.state.name == "StartReload");
                        s.state.motion = script.StartReloadAnim;
                        s = rootStateMachine.states.ToList().Find(x => x.state.name == "Insert");
                        s.state.motion = script.InsertAnim;
                        s = rootStateMachine.states.ToList().Find(x => x.state.name == "EndReload");
                        s.state.motion = script.AfterReloadAnim;
                    }
                }
                s = rootStateMachine.states.ToList().Find(x => x.state.name == "Idle");
                s.state.motion = script.IdleClip;

                if (script.AnimatedMovements)
                {
                     s = rootStateMachine.states.ToList().Find(x => x.state.name == "Run");
                     s.state.motion = RunAnim;

                    s = movementStateMachine.states.ToList().Find(x => x.state.name == "Movement");
                    var moveBlend = (UnityEditor.Animations.BlendTree)s.state.motion;

                    var children = moveBlend.children;
                    children[0].motion = script.IdleClip;
                    children[1].motion = script.IdleClip;
                    children[2].motion = WalkAnim;
                    children[3].motion = RunAnim;
                    moveBlend.children = children;
                }

                EditorUtility.SetDirty(controller);
                _animator.runtimeAnimatorController = controller;
                EditorUtility.SetDirty(_animator);
            }
        }

        void AnimationGUI()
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
                GUILayout.BeginHorizontal("box");
                script.FireAimAnimation = EditorGUILayout.ObjectField("瞄准开火动画", script.FireAimAnimation, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                script.FireSpeed = EditorGUILayout.Slider(script.FireSpeed, 0.1f, 3, GUILayout.Width(125));
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal("box");
                script.ReloadName = EditorGUILayout.ObjectField("换弹动画", script.ReloadName, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                GUILayout.EndHorizontal();
                list.DoLayoutList();
            }
            else if (gType == FirearmType.Shotgun || gType == FirearmType.Sniper)
            {
                GUILayout.BeginHorizontal("box");
                script.FireAimAnimation = EditorGUILayout.ObjectField("瞄准开火动画", script.FireAimAnimation, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
                script.FireSpeed = EditorGUILayout.Slider(script.FireSpeed, 0.1f, 3, GUILayout.Width(125));
                GUILayout.EndHorizontal();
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
                list.DoLayoutList();
            }
            else if (gType == FirearmType.Grenade || gType == FirearmType.Launcher)
            {
                GUILayout.BeginHorizontal("box");
                script.FireAimAnimation = EditorGUILayout.ObjectField("开火动画", script.FireAimAnimation, typeof(AnimationClip), allowSceneObjects) as AnimationClip;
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
        }
    }
}
