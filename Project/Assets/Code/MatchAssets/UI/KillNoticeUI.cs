using UnityEngine;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using Resonance.Core;
namespace Resonance.UI
{

    public class KillNoticeUI : MonoBehaviour
    {
        [SerializeField]private TextMeshProUGUI NameText = null;
        [SerializeField]private TextMeshProUGUI ValueText = null;
        [SerializeField] private TextMeshProUGUI ExtraText = null;
        [SerializeField] private Animator CircleAnim = null;
        private CanvasGroup Alpha;
        private Animator Anim;
        private CancellationTokenSource activeNotice;

        public void InitMultiple(KillRecord info, bool headShot)
        {
            if (!headShot)
            {
                NameText.text = info.Killed;
                ValueText.text = ProjectConfigRoot.Instance.matchScore.KillReward.ToString();
            }
            else
            {
                NameText.text = GameTexts.HeadshotBonus;
                ValueText.text = ProjectConfigRoot.Instance.matchScore.HeadshotExtraReward.ToString();
            }
            Alpha = GetComponent<CanvasGroup>();
            StartHide(queued: false);
        }

        public void InitIndividual(KillRecord info)
        {
            if(Anim == null) { Anim = GetComponent<Animator>(); }
            NameText.text = info.Killed;
            ValueText.text = (info.byHeadShot) ? GameTexts.HeadShot.ToUpper() : GameTexts.KillingInAction.ToUpper();
            int spk = ProjectConfigRoot.Instance.matchScore.KillReward;
            if (info.byHeadShot)
            {
                ExtraText.text = string.Format("{0} <b>+{1}</b>\n{2} +{3}", info.KillMethod.ToUpper(), spk, GameTexts.HeadShot.ToUpper(), ProjectConfigRoot.Instance.matchScore.HeadshotExtraReward);
            }
            else
            {
                ExtraText.text = string.Format("{0} <b>+{1}</b>", info.KillMethod.ToUpper(), spk);
            }
            gameObject.SetActive(true);
            if (CircleAnim != null) { CircleAnim.Play("play", 0, 0); }
            Anim.SetBool("show", true);
            Anim.Play("show", 0, 0);
            if (Alpha == null) Alpha = GetComponent<CanvasGroup>();

            StartHide(queued: true);
        }

        private void StartHide(bool queued)
        {
            activeNotice?.Cancel();
            HideAsync(queued).Forget();
        }

        private async UniTask HideAsync(bool queued)
        {
            using var notice = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            activeNotice = notice;
            var notifier = queued ? KillNotifier.Instance : null;
            try
            {
                if (queued)
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(notifier.IndividualShowTime), cancellationToken: notice.Token);
                    Anim.SetBool("show", false);
                    await UniTask.Delay(TimeSpan.FromSeconds(Anim.GetCurrentAnimatorStateInfo(0).length),
                        cancellationToken: notice.Token);
                }
                else
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(7), cancellationToken: notice.Token);
                    await CanvasGroupFader.AnimateAlphaAsync(Alpha, Alpha.alpha, 0, Alpha.alpha, notice.Token);
                }
            }
            finally
            {
                if (activeNotice == notice) activeNotice = null;
            }

            if (queued)
            {
                gameObject.SetActive(false);
                notifier.LocalDisplayDone();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnDisable() => activeNotice?.Cancel();
    }
}
