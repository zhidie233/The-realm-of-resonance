using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
namespace Resonance.Combat
{
    public partial class WeaponRigHandler
    {
        public void Reload(float ReloadTime)
        {
            if (ReloadName == null)
                return;

            if (m_AnimationType == AnimationType.Animation)
            {
                Anim.Stop(ReloadName.name);
                Anim[ReloadName.name].wrapMode = WrapMode.Once;
                Anim[ReloadName.name].speed = (ReloadName.length / ReloadTime);
                Anim.Play(ReloadName.name);
            }
            else
            {
                animator.SetFloat("ReloadSpeed", ReloadName.length / ReloadTime);
                animator.Play("Reload", 0, 0);
            }
        }
        public void FireAudio()
        {
            if (m_source != null && m_Fire != null)
            {
                m_source.clip = m_Fire;
                m_source.pitch = UnityEngine.Random.Range(1, 1.5f);
                m_source.Play();
            }
        }

        public void SplitReload(float ReloadTime, int bulletsToAdd)
        {
            if (animationTasks != null) StartShotgunReload(animationTasks.Token).Forget();
            async UniTask StartShotgunReload(CancellationToken cancellationToken)
            {
                if (m_AnimationType == AnimationType.Animation)
                {
                    Anim.CrossFade(StartReloadAnim.name, 0.2f);
                    ParentGun.PlayReloadAudio(0);
                    await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, StartReloadAnim.length)), cancellationToken: cancellationToken);
                    for (int i = 0; i < bulletsToAdd; i++)
                    {
                        Anim[InsertAnim.name].wrapMode = WrapMode.Loop;
                        float speed = Anim[InsertAnim.name].length / InsertSpeed;
                        Anim[InsertAnim.name].speed = speed;
                        Anim.CrossFade(InsertAnim.name);
                        GunManager.HeadAnimation(3, speed);
                        ParentGun.PlayReloadAudio(1);
                        await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, InsertAnim.length / speed)), cancellationToken: cancellationToken);
                        ParentGun.AddBullet(1);
                        if (cancelReload)
                        {
                            Anim.CrossFade(AfterReloadAnim.name, 0.2f);
                            GunManager.HeadAnimation(0, AfterReloadAnim.length);
                            await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, AfterReloadAnim.length)), cancellationToken: cancellationToken);
                            ParentGun.FinishReload();
                            cancelReload = false;
                            return;
                        }
                    }
                    Anim.CrossFade(AfterReloadAnim.name, 0.2f);
                    GunManager.HeadAnimation(0, AfterReloadAnim.length);
                    ParentGun.PlayReloadAudio(2);
                    await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, AfterReloadAnim.length)), cancellationToken: cancellationToken);
                    ParentGun.FinishReload();
                }
                else
                {
                    animator.speed = 1;
                    animator.Play("StartReload", 0, 0);
                    ParentGun.PlayReloadAudio(0);
                    await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, StartReloadAnim.length)), cancellationToken: cancellationToken);
                    for (int i = 0; i < bulletsToAdd; i++)
                    {
                        float speed = InsertAnim.length / InsertSpeed;
                        animator.SetFloat("ReloadSpeed", InsertSpeed);
                        animator.Play("Insert", 0, 0);
                        GunManager.HeadAnimation(3, speed);
                        ParentGun.PlayReloadAudio(1);
                        await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, speed)), cancellationToken: cancellationToken);
                        ParentGun.AddBullet(1);
                        if (cancelReload)
                        {
                            animator.CrossFade("EndReload", 0.32f, 0);
                            GunManager.HeadAnimation(0, AfterReloadAnim.length);
                            await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, AfterReloadAnim.length)), cancellationToken: cancellationToken);
                            ParentGun.FinishReload();
                            cancelReload = false;
                            return;
                        }
                    }
                    animator.Play("EndReload", 0, 0);
                    GunManager.HeadAnimation(0, AfterReloadAnim.length);
                    ParentGun.PlayReloadAudio(2);
                    await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0, AfterReloadAnim.length)), cancellationToken: cancellationToken);
                    ParentGun.FinishReload();
                }
            }
        }
        public void ReloadSound(int index)
        {
            if (m_source == null)
                return;

            switch (index)
            {
                case 0:
                    m_source.clip = Reload_1;
                    m_source.Play();
                    break;
                case 1:
                    m_source.clip = Reload_2;
                    m_source.Play();
                    GunManager.HeadAnimation(3, 1);
                    break;
                case 2:
                    if (Reload_3 != null)
                    {
                        m_source.clip = Reload_3;
                        m_source.Play();
                    }
                    break;
            }
        }
    }
}
