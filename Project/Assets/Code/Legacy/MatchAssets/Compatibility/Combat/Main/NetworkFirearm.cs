using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
using Resonance.Multiplayer;
using Resonance.World;
namespace Resonance.Combat
{

    public class NetworkFirearm : MonoBehaviour
    {
        [Header("设置")]
        public FirearmController LocalGun;
        public bool useCustomPlayerAnimations = false;
        public int customUpperAnimationID = 20;
        public string customFireAnimationName = "Fire";

        [Header("引用")]
        public GameObject Bullet;
        public ParticleSystem MuzzleFlash;
        public GameObject DeactivateOnOffAmmo;
        public Transform LeftHandPosition;

        public bool AutoSetup { get; set; }

        private AudioSource Source;
        private int WeaponID = -1;
        [System.NonSerialized]
        public ShotData m_BulletData = new ShotData();
        Vector3 bulletPosition = Vector3.zero;
        Quaternion bulletRotation = Quaternion.identity;
        Transform Root;

        void Awake()
        {
            SetupAudio();
            Root = transform.root;
        }

        void OnEnable()
        {
            if (AutoSetup) SetUpType();
        }

        public void SetUpType()
        {
            PlayerSync?.SetNetworkWeapon(Info.Type, this);
            LocalGun?.customWeapon?.Initialize(LocalGun);
        }

        public void Fire(Vector3 hitPoint, Vector3 inaccuracy)
        {
            if (LocalGun != null)
            {
                if (MuzzleFlash)
                {
                    PlayMuzzleflash();
                    bulletPosition = MuzzleFlash.transform.position;
                }
                else
                {
                    bulletPosition = transform.position;
                }

                bulletRotation = Quaternion.LookRotation(hitPoint - bulletPosition);
                GameObject newBullet = ObjectRecycler.Instance.Instantiate(LocalGun.BulletName, bulletPosition, bulletRotation);
                m_BulletData.Damage = 0;
                m_BulletData.ImpactForce = 0;
                m_BulletData.Speed = LocalGun.bulletSpeed;
                m_BulletData.Inaccuracy = inaccuracy;
                m_BulletData.DropFactor = LocalGun.bulletDropFactor;
                m_BulletData.Position = Root.position;
                m_BulletData.isNetwork = true;

                newBullet.GetComponent<ProjectileBase>().InitProjectile(m_BulletData);
                PlayLocalFireAudio();
            }
        }

        public bool FireCustomLogic(Vector3 position, Quaternion rotation)
        {
            if (LocalGun != null && LocalGun.customWeapon != null)
            {
                LocalGun.customWeapon.TPFire(this, position, rotation);
                return true;
            }
            return false;
        }

        public void GrenadeFire(float s, Vector3 position, Quaternion rotation, Vector3 direction)
        {
            if (LocalGun != null)
            {
                GameObject newBullet = Instantiate(Bullet, position, rotation) as GameObject;
                ShotData bulletData = new ShotData();
                bulletData.SetInaccuracy(s, LocalGun.spreadMinMax.y);
                bulletData.Speed = LocalGun.bulletSpeed;
                bulletData.Position = Root.position;
                bulletData.isNetwork = true;

                var proRigid = newBullet.GetComponent<Rigidbody>();
                if (proRigid != null)
                {
                    proRigid.AddForce(direction, ForceMode.Impulse);
                }
                newBullet.GetComponent<ProjectileBase>().InitProjectile(bulletData);
                Source.clip = LocalGun.FireSound;
                Source.spread = Random.Range(1.0f, 1.5f);
                Source.Play();
            }
        }

        public void KnifeFire()
        {
            if (LocalGun != null)
            {
                Source.clip = LocalGun.FireSound;
                Source.spread = Random.Range(1.0f, 1.5f);
                Source.Play();
            }
        }

        public void DeactivateGrenade(bool active, Material mat)
        {
            if (Info.Type != FirearmType.Grenade)
            {
                Debug.LogError("武器类型不是投掷物，无法禁用：" + Info.Type);
                return;
            }
            if (DeactivateOnOffAmmo != null)
            {
                DeactivateOnOffAmmo.SetActive(active);
            }
        }

        public void PlayMuzzleflash()
        {
            if (MuzzleFlash == null) return;

            MuzzleFlash.Play();
        }

        public void PlayLocalFireAudio()
        {
            Source.clip = LocalGun.FireSound;
            Source.spread = Random.Range(1.0f, 1.5f);
            Source.Play();
        }

        private void SetupAudio()
        {
            Source = GetComponent<AudioSource>();
            Source.playOnAwake = false;
            Source.spatialBlend = 1;
            if (Info.Type != FirearmType.Knife)
            {
                Source.maxDistance = AudioManager.Instance.maxWeaponDistance;
                Source.minDistance = AudioManager.Instance.maxWeaponDistance * 0.09f;
            }
            else
            {
                Source.maxDistance = 5;
                Source.minDistance = 2;
            }
            Source.rolloffMode = AudioManager.Instance.audioRolloffMode;
            Source.spatialize = true;
        }

        public int GetUpperStateID()
        {
            if (!useCustomPlayerAnimations || customUpperAnimationID <= 20) return (int)Info.Type;
            return customUpperAnimationID;
        }

        public int GetWeaponID
        {
            get
            {
                if (WeaponID == -1)
                {
                    if (LocalGun != null)
                    {
                        WeaponID = LocalGun.WeaponID;
                    }
                }
                return WeaponID;
            }
        }

        private FirearmData _info = null;
        public FirearmData Info
        {
            get
            {
                if (LocalGun != null)
                {
                    if (_info == null) { _info = ProjectConfigRoot.Instance.GetWeapon(GetWeaponID); }
                    return _info;
                }
                else
                {
                    Debug.LogError("第三人称武器 " + gameObject.name + " 尚未定义。");
                    return ProjectConfigRoot.Instance.GetWeapon(0);
                }
            }
        }

        private PlayerNetworkHandler _pS;
        private PlayerNetworkHandler PlayerSync
        {
            get
            {
                if (_pS == null) { _pS = transform.root.GetComponent<PlayerNetworkHandler>(); }
                return _pS;
            }
        }

    #if UNITY_EDITOR
        private void OnDrawGizmos()
        {

            if (LeftHandPosition != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawSphere(LeftHandPosition.position, 0.02f);
                Gizmos.DrawWireSphere(LeftHandPosition.position, 0.05f);
            }
        }
    #endif
    }
}
