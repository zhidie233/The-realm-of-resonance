using UnityEngine;
namespace Resonance.Core
{

    public class ShotData 
    {

        public string WeaponName;

        public float Damage;

        public Vector3 Position;

        public float ImpactForce;

        public Vector3 Inaccuracy = Vector3.zero;

        public float Speed;

        public float Range;

        public float DropFactor;

        public int WeaponID;

        public bool isNetwork;

        public bool IsLocalPlayer;

        public int ActorViewID { get; set; }

        public GamePlayer GameActor { get; set; }

        public ShotData(DamageInfo data)
        {
            GameActor = data.GameActor;
            Damage = data.Damage;
            ActorViewID = data.ActorViewID;
            WeaponID = data.WeaponID;
            Position = data.Direction;
        }

        public ShotData SetInaccuracy(float spreadBase, float maxSpread)
        {
            Inaccuracy = new Vector3(Random.Range(-maxSpread, maxSpread) * spreadBase, Random.Range(-maxSpread, maxSpread) * spreadBase, 1);
            return this;
        }

        public ShotData()
        {
        }
    }
}
