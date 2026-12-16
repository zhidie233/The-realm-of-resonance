using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.Combat
{

    public class BulletMarkManager : MonoBehaviour
    {
        public static void InstantiateDecal(RaycastHit raycastHit)
        {
            if (Instance == null) return;

            Instance.InstanceDecal(raycastHit);
        }

        private static BulletMarkManager _instance;
        public static BulletMarkManager Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<BulletMarkManager>(); }
                return _instance;
            }
        }

        public int maxDecalInstances = 100;
        public BulletMark decalPrefab;
        [ScriptableDrawer] public BulletMarkList decalList;

        private BulletMark[] decalPool;
        private int currentPool = -1;
        private Vector3 decalBaseScale = Vector3.one;
        private bool showDecals = true;

        private void Start()
        {
            Init();
        }
        public void InstanceDecal(RaycastHit raycastHit)
        {
            if (raycastHit.transform == null || !showDecals) return;

            Init();

            if (!showDecals) return;

            var decalInstance = GetPool();

            if(decalInstance == null)
            {
                decalPool[currentPool] = Instantiate(decalPrefab.gameObject).GetComponent<BulletMark>();
                decalPool[currentPool].Init(transform);
                decalInstance = decalPool[currentPool];
            }

            var decalData = decalList.GetDecalForTag(raycastHit.transform);

            decalInstance
                .SetDecalMaterial(decalData.GetMaterial())
                .SetToHit(raycastHit, true)
                .SetScaleVariation(decalBaseScale, decalData.SizeRange);
        }

        public BulletMark GetPool()
        {
            currentPool = (currentPool + 1) % maxDecalInstances;
            return decalPool[currentPool];
        }
        private void Init()
        {
            if (decalPool != null) return;

            showDecals = ProjectConfigRoot.Instance.impactDecals;

            if (!showDecals) return;

            decalBaseScale = decalPrefab.transform.localScale;

            decalPool = new BulletMark[maxDecalInstances];
            for (int i = 0; i < maxDecalInstances; i++)
            {
                decalPool[i] = Instantiate(decalPrefab.gameObject).GetComponent<BulletMark>();
                decalPool[i].Init(transform);
            }
        }
    }
}
