using Cysharp.Threading.Tasks;
using UnityEngine;
using System;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Actors;
using Resonance.Multiplayer;
using Resonance.UI;
namespace Resonance.Combat
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceAssembly: "Resonance.Runtime")]
    public class FirearmPickUp : NetworkActorBehaviour, IRayDetectable
    {
        [Serializable]
        public class AmmoInformation
        {
            public int Bullets = 0;
            public int Clips = 0;

            public int GetBullets
            {
                get
                {
                    int b = Bullets;
                    if (ProjectConfigRoot.Instance.AmmoType == AmmunitionType.Bullets)
                    {
                        b = Bullets * Clips;
                    }
                    return b;
                }
            }
        }
        [FirearmID] public int WeaponID = 0;
        public AmmoInformation Ammunition;
        public bool AutoDestroy = true;

        public FirearmData GunInfo
        {
            get
            {
                if (_gunInfo == null)
                {
                    _gunInfo = ProjectConfigRoot.Instance.GetWeapon(WeaponID);
                }
                return _gunInfo;
            }
            private set => _gunInfo = value;
        }
        private FirearmData _gunInfo;

        public DetectMode m_DetectMode = DetectMode.Raycast;
        [HideInInspector]
        public bool PickupOnCollide = true;
        public float DestroyIn = 15f;
        public UnityEngine.Events.UnityEvent onPickUp;

        private bool isFocus = false;
        private PlayerRig localPlayerIn = null;
        private bool localInsideTrigger = false;
        private byte uniqueLocal = 0;

        protected virtual void Awake()
        {
            if (!NetworkWrapper.IsConnected) return;

            uniqueLocal = (byte)UnityEngine.Random.Range(0, 9998);
        }

        private void Start() => EnablePickup().Forget();

        private async UniTask EnablePickup()
        {
            if (AutoDestroy)
            {
                DestroyAfter(DestroyIn);
            }

            if (m_DetectMode == DetectMode.Trigger)
            {
                PickupOnCollide = false;
                await UniTask.Delay(2000, cancellationToken: destroyCancellationToken);
                PickupOnCollide = true;
            }
        }

        protected virtual void OnDestroy()
        {
            if (!localInsideTrigger) return;

            PickUpUI.Instance?.Hide();
            if (localPlayerIn != null)
            {
                if (m_DetectMode == DetectMode.Raycast)
                {
                    if (localPlayerIn.cameraRay != null)
                    {
                        localPlayerIn.cameraRay.SetActivator(false, uniqueLocal);
                    }
                }
            }
        }

        void OnTriggerEnter(Collider c)
        {
            if (!PickupOnCollide || GameController.Instance.GameMatchState == MatchState.Waiting)
                return;
            if (!GetGameMode.GetGameModeInfo().allowWeaponPickup) return;
            if (!c.isLocalPlayerCollider()) return;

            var playerReferences = c.GetComponent<PlayerRig>();
            if (playerReferences != null)
            {
                localInsideTrigger = true;
                FirearmPickUpManager.Instance.LastTrigger = this;
                localPlayerIn = playerReferences;

                if (m_DetectMode == DetectMode.Raycast)
                {
                    if (playerReferences.cameraRay != null)
                    {
                        playerReferences.cameraRay.SetActivator(true, uniqueLocal);
                    }
                }
                else if (m_DetectMode == DetectMode.Trigger)
                {
                    PickUpUI.Instance?.OnOverWeapon(this);
                }
            }
        }

        void OnTriggerExit(Collider c)
        {
            if (c.isLocalPlayerCollider() && localInsideTrigger)
            {
                localInsideTrigger = false;
                PickUpUI.Instance?.Hide();
                if (localPlayerIn != null)
                {
                    if (m_DetectMode == DetectMode.Raycast)
                    {
                        if (localPlayerIn.cameraRay != null)
                        {
                            localPlayerIn.cameraRay.SetActivator(false, uniqueLocal);
                        }
                    }
                    localPlayerIn = null;
                }
            }
        } 

        protected virtual void Update()
        {
            if (!localInsideTrigger) return;

            if (m_DetectMode == DetectMode.Trigger)
            {
                if (GameInput.Interact() && FirearmPickUpManager.Instance.LastTrigger == this)
                {
                    PickUp();
                }
            }
            else if (m_DetectMode == DetectMode.Raycast)
            {
                if (!localInsideTrigger || !isFocus) return;

                if (GameInput.Interact())
                {
                    PickUp();
                }
            }
        }
        public void PickUp()
        {
            if (!GetGameMode.GetGameModeInfo().allowWeaponPickup) return;

            FirearmPickUpManager.Instance?.SendPickUp(new FirearmPickUpManager.PickUpData()
            {
                Identifier = gameObject.name,
                WeaponID = WeaponID,
                Ammunition = Ammunition
            });

            PickUpUI.Instance?.Hide();
            onPickUp?.Invoke();
        }
        public void OnRayDetectedByPlayer()
        {
            isFocus = true;
            PickUpUI.Instance?.OnOverWeapon(this);
        }
        public void OnUnDetectedByPlayer()
        {
            isFocus = false;
            PickUpUI.Instance?.Hide();
        }

        public void DestroyAfter(float delay)
        {
            this.InvokeAfter(delay, () =>
            {
                Destroy(gameObject);
            });
        }

    #if UNITY_EDITOR
        private SphereCollider SpheCollider;
        static Color _gizmoColor = new Color(0, 1, 0, 0.5f);
        private void OnDrawGizmos()
        {
            if (SpheCollider != null)
            {
                Gizmos.color = _gizmoColor;
                CommonUtil.DrawWireArc(SpheCollider.bounds.center, SpheCollider.radius * transform.lossyScale.x, 360, 20, Quaternion.identity);
            }
            else
            {
                SpheCollider = GetComponent<SphereCollider>();
            }
        }
    #endif

        [System.Serializable]
        public enum DetectMode
        {
            Raycast,
            Trigger,
        }
    }
}
