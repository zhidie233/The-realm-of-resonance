using System;
using DG.Tweening;
using Resonance.Core;
using TMPro;
using UnityEngine;

namespace Resonance.UI
{
    public sealed class FusionKillNotice : MonoBehaviour
    {
        [SerializeField] private TMP_Text subject;
        [SerializeField] private TMP_Text value;
        [SerializeField] private TMP_Text extra;
        [SerializeField] private Animator circle;
        [SerializeField] private Animator animator;
        [SerializeField] private CanvasGroup opacity;

        internal void ShowInList(string victim, bool headshot, ProjectConfigRoot config)
        {
            subject.text = headshot ? GameTexts.HeadshotBonus : victim;
            value.text = (headshot ? config.matchScore.HeadshotExtraReward : config.matchScore.KillReward).ToString();
            gameObject.SetActive(true);
            DOTween.To(() => opacity.alpha, alpha => opacity.alpha = alpha, 0, 1).SetDelay(7)
                .SetEase(Ease.Linear).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
        }

        internal void ShowInQueue(string victim, string weapon, bool headshot, ProjectConfigRoot config,
            float duration, Action completed)
        {
            subject.text = victim;
            value.text = (headshot ? GameTexts.HeadShot : GameTexts.KillingInAction).ToUpper();
            extra.text = string.Format("{0} <b>+{1}</b>", weapon.ToUpper(), config.matchScore.KillReward);
            if (headshot)
                extra.text += string.Format("\n{0} +{1}", GameTexts.HeadShot.ToUpper(), config.matchScore.HeadshotExtraReward);
            gameObject.SetActive(true);
            if (circle != null) circle.Play("play", 0, 0);
            animator.SetBool("show", true);
            animator.Play("show", 0, 0);
            DOVirtual.DelayedCall(duration, () =>
            {
                animator.SetBool("show", false);
                DOVirtual.DelayedCall(animator.GetCurrentAnimatorStateInfo(0).length, () =>
                {
                    gameObject.SetActive(false);
                    completed();
                }, false).SetLink(gameObject);
            }, false).SetLink(gameObject);
        }
    }
}
