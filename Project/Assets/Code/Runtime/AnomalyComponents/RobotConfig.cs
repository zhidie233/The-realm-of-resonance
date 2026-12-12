using UnityEngine;
using UnityEngine.AddressableAssets;
using Resonance.Foundation;
namespace Resonance.Anomaly
{

    [CreateAssetMenu(fileName = "RobotConfig", menuName = "项目/共振/RobotConfig")]
    public class RobotConfig : ScriptableObject
    {
        [System.Serializable]
        public struct Weapon
        {
            public AssetReference definition;
            public int magazine;
            public int pellets;
            public int shotsBeforePause;
            public Vector3 muzzle;
            public AudioClip fire;
            public AudioClip[] reload;
        }

        [System.Serializable]
        public struct CoverSpot
        {
            public Vector3 position;
            public bool crouch;
            public int[] neighbors;
        }

        [System.Serializable]
        public struct CoverMap
        {
            public string scene;
            public float maxDistance;
            public float usageTime;
            public bool singleUser;
            public CoverSpot[] spots;
        }

        public int robotSpawnInterval=1000;
        public float botSearchRange;
        public float botLimitRange;
        public float botCloseRange;
        public float botWalkSpeed;
        public float botRunSpeed;
        public float botCrouchSpeed;
        public float botTurnSpeed;
        public float coverCooldown;
        public float maxCoverTime;
        public AIBotWeaponSpread weaponAccuracy;
        public AIBrainAction behavior;
        public AIOutOfRangeAction outOfRangeBehavior;
        public bool randomTargetOnStart;
        public bool checkCloserTargets;
        public Weapon[] roomWeapons;
        public Weapon[] neutralWeapons;
        public CoverMap[] coverMaps = System.Array.Empty<CoverMap>();
    }
}
