using UnityEngine;
using DG.Tweening;
using Photon.Realtime;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
using Resonance.World;
using Resonance.UI;
using Resonance.Domain.Match;
namespace Resonance.Actors
{

    public class DeathCam : NetworkActorBehaviour
    {
        private static DeathCam _killcam;
        public static DeathCam Instance
        {
            get
            {
                if (_killcam == null) _killcam = SpawnPointManager.Instance.killCameraInstance as DeathCam;
                return _killcam;
            }
        }

        public struct DeathCamInfo
        {
            public Transform Target;
            public string TargetName;
            public int WeaponID;
            public Transform FallbackTarget;
            public Player RealPlayer;
        }

        public Transform target = null;
        public float distance = 10.0f;
        public float distanceMax = 15f;
        public float distanceMin = 0.5f;
        public float xSpeed = 120f;
        public float yMaxLimit = 80f;
        public float yMinLimit = -20f;
        public float ySpeed = 120f;
        public LayerMask layers; 

        float x = 0;
        float y = 0;
        private int CurrentTarget = 0;
        private GameController Manager;
        private bool canManipulate = false;
        private DeathCamType cameraType = DeathCamType.WatchBody;
        private Tween zoom;

        protected virtual void OnEnable()
        {
            EventBus.Subscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnLocalSpawn);
        }

        protected virtual void OnDisable()
        {
            zoom?.Kill();
            EventBus.Unsubscribe<LocalPlayerSpawnedEvent>(OnEvt_onLocalPlayerSpawn_OnLocalSpawn);
        }

        void Start()
        {
            transform.parent = null;
            Manager = GameController.Instance;
            cameraType = ProjectConfigRoot.Instance.deathReplayMode;
            if (target != null)
            {
                transform.LookAt(target);
                ZoomOut();
            }
        }

        protected virtual void Update()
        {
            if (target != null)
            {
                Orbit();
            }
        }

        void OnLocalSpawn()
        {
            target = null;
            canManipulate = false;
            DeathCamUI.Instance?.Hide();
            SetActive(false);
        }

        public void ChangeTarget(bool next)
        {
            if (Manager.OthersActorsInScene.Count <= 0)
                return;

            if (next) { CurrentTarget = (CurrentTarget + 1) % Manager.OthersActorsInScene.Count; }
            else
            {
                if (CurrentTarget > 0) { CurrentTarget--; } else { CurrentTarget = Manager.OthersActorsInScene.Count - 1; }
            }
            target = Manager.OthersActorsInScene[CurrentTarget].Actor;
        }
        void Orbit()
        {
            if (!canManipulate || cameraType != DeathCamType.OrbitTarget)
                return;

            float targetDistance = distance;
            var ray = new Ray(target.position, transform.position - target.position);
            if (Physics.SphereCast(ray, 0.2f, out var hit, distance, layers))
            {
                targetDistance = MathHelpers.Distance(target.position, hit.point) - 0.21f;
            }

            x += ((GameInput.MouseX * this.xSpeed) * targetDistance) * 0.02f;
            y -= (GameInput.MouseY * this.ySpeed) * 0.02f;
            y = MathHelpers.ClampAngle(this.y, this.yMinLimit, this.yMaxLimit);
            Quaternion quaternion = Quaternion.Euler(this.y, this.x, 0f);

            Vector3 vector = new Vector3(0f, 0f, -targetDistance);
            Vector3 vector2 = target.position;
            vector2.y = target.position.y + 1f;
            Vector3 vector3 = (quaternion * vector) + vector2;
            transform.rotation = quaternion;
            transform.position = vector3;
        }
        public DeathCam SetTarget(DeathCamInfo info)
        {
            if(info.Target != null && (ProjectConfigRoot.Instance.deathReplayMode == DeathCamType.WatchBody || string.IsNullOrEmpty(info.TargetName)))
            {
                target = info.Target;
                ReadyToShow(info);
                return this;
            }
            var targetName = info.TargetName;
            if (string.IsNullOrEmpty(targetName)) return this;
            var targetInstance = GameObject.Find(targetName);

            if (targetName == LocalName)
            {
                if (info.FallbackTarget == null) return this;

                targetInstance = info.FallbackTarget.gameObject;
            }

            if (targetInstance == null)
            {
                var playerActor = GameController.Instance.FindActor(targetName);
                if (playerActor != null && playerActor.Actor != null)
                {
                    targetInstance = playerActor.Actor.gameObject;
                }
            }

            if(targetInstance == null && ProjectConfigRoot.Instance.deathReplayMode == DeathCamType.OrbitTarget && info.FallbackTarget)
            {
                targetInstance = info.FallbackTarget.gameObject;
            }

            if (targetInstance == null)
            {
                Debug.LogWarning($"未找到击杀镜头目标“{targetName}”。");
            }
            else
            {
                target = targetInstance.transform;
                ReadyToShow(info);
            }
            return this;
        }

        private void ReadyToShow(DeathCamInfo info)
        {
            canManipulate = true;
            DeathCamUI.Instance?.Show(info);
            if(ProjectConfigRoot.Instance.deathReplayMode == DeathCamType.WatchBody && target != null)
            {
                PositionedAndLookAt(target);
            }
        }

        public void SetActive(bool active)
        {
            gameObject.SetActive(active);
            if (!active) DeathCamUI.Instance?.Hide();
        }

        public void SpectPlayer(Transform player)
        {
            target = player;
            canManipulate = true;
        }

        public void PositionedAndLookAt(Transform reference)
        {
            float distanceFromLocal = 2.5f;
            Vector3 position = reference.position + (Vector3.up * 1.5f);
            transform.position = position - (reference.forward * distanceFromLocal);
            RaycastHit rayHit;
            if (Physics.Raycast(reference.position, -reference.forward, out rayHit, distanceFromLocal, layers, QueryTriggerInteraction.Ignore))
            {
                transform.position = Vector3.Lerp(rayHit.point, reference.position, 0.05f);
            }

            var up = transform.position + (Vector3.up * distanceFromLocal);
            if (Physics.Raycast(up, Vector3.down, out rayHit, distanceFromLocal, layers, QueryTriggerInteraction.Ignore))
            {
                transform.position = Vector3.Lerp(up, rayHit.point, 0.4f);
            }

            transform.LookAt(position + Vector3.up * 0.25f);
        }

        private void ZoomOut()
        {
            zoom?.Kill();
            Vector3 next = target.position + transform.TransformDirection(new Vector3(0, 0, -3));
            transform.position = target.position;
            zoom = DOTween.To(() => transform.position, position => transform.position = position, next, 0.8f)
                .SetEase(Ease.Linear).SetUpdate(UpdateType.Late).OnUpdate(() => transform.LookAt(target))
                .OnComplete(() =>
                {
                    x = transform.eulerAngles.y;
                    y = transform.eulerAngles.x;
                });
        }

        private void OnEvt_onLocalPlayerSpawn_OnLocalSpawn(LocalPlayerSpawnedEvent e) => OnLocalSpawn();
    }
}
