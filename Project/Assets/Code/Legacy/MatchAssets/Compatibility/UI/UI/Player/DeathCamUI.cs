using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Multiplayer;
namespace Resonance.UI
{

    [System.Serializable]
    public class DeathCamUI : MonoBehaviour
    {
        private static DeathCamUI _instance;
        public static DeathCamUI Instance
        {
            get
            {
                if (_instance == null) _instance = FindObjectOfType<DeathCamUI>();
                return _instance;
            }
        }

        [SerializeField] private GameObject content = null;
        [SerializeField] private TextMeshProUGUI KillerNameText = null;
        [SerializeField] private TextMeshProUGUI KillerHealthText = null;
        [SerializeField] private TextMeshProUGUI GunNameText = null;
        [SerializeField] private TextMeshProUGUI respawnCountdown = null;
        [SerializeField] private Image GunImage = null;
        public Image levelIcon;
        public TextMeshProUGUI KillCamSpectatingText;
        private CancellationTokenSource respawnTimer;

        public void Show(DeathCam.DeathCamInfo kcinfo)
    {
            var killer = kcinfo.TargetName;
            if (string.IsNullOrEmpty(killer) && kcinfo.Target != null)
            {
                killer = kcinfo.Target.name;
            }

            content.SetActive(true);
            FirearmData info = ProjectConfigRoot.Instance.GetWeapon(kcinfo.WeaponID);
            GunImage.sprite = info.WeaponIcon;
            GunNameText.text = info.Name.ToUpper();
            killer = killer.Replace("(die)", "");
            KillerNameText.text = killer;
            KillCamSpectatingText.text = string.Format("<size=8>{0}:</size>\n{1}", GameTexts.Spectating.ToUpper(), killer);

            levelIcon.gameObject.SetActive(false);
            respawnTimer?.Cancel();
            UpdateRespawnCountdownAsync().Forget();
            GamePlayer actor = GameController.Instance.FindActor(killer);
            if(actor != null)
            {

                var pdm = actor.Actor.GetComponent<PlayerHealthManagerBase>();
                int health = Mathf.FloorToInt(pdm.GetHealth());
                if (pdm != null) { KillerHealthText.text = string.Format("HEALTH: {0}", health); }

                if (actor.isRealPlayer)
                {
                }
                else
                {
                }
            }
            else
            {
                KillerHealthText.text = string.Empty;
            }
        }

        private async UniTask UpdateRespawnCountdownAsync()
        {
            using var timer = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            respawnTimer = timer;
            try
            {
                float end = Time.time + ProjectConfigRoot.Instance.respawnDelay;
                int remaining;
                do
                {
                    float secondsLeft = Mathf.Max(0, end - Time.time);
                    remaining = Mathf.CeilToInt(secondsLeft) - 1;
                    respawnCountdown.text = string.Format(GameTexts.RespawnIn, Mathf.Max(0, remaining));
                    if (remaining > 0)
                        await UniTask.Delay(TimeSpan.FromSeconds(secondsLeft - remaining), cancellationToken: timer.Token);
                }
                while (remaining > 0);
            }
            finally
            {
                if (respawnTimer == timer) respawnTimer = null;
            }
        }

        public void Hide()
        {
            respawnTimer?.Cancel();
            content.SetActive(false);
        }

        private void OnDisable() => respawnTimer?.Cancel();
    }
}
