using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Resonance.Multiplayer;
namespace Resonance.Core
{
    public class ObjectRecycler : MonoBehaviour
    {
        private static ObjectRecycler _instance;
        public static ObjectRecycler Instance
        {
            get
            {
                if (_instance == null) { _instance = FindObjectOfType<ObjectRecycler>(); }
                return _instance;
            }
        }

        [SerializeField]
        private PreRegister[] pooledPrefabs;

        private readonly Dictionary<string, PooledInstance> pools = new Dictionary<string, PooledInstance>();
        private readonly Dictionary<string, PreRegister> addressablePools = new Dictionary<string, PreRegister>();

        private void Awake()
        {
            for (int i = 0; i < pooledPrefabs.Length; i++)
            {
                var entry = pooledPrefabs[i];
                if (entry.AddressablePrefab != null && entry.AddressablePrefab.RuntimeKeyIsValid())
                    addressablePools.Add(entry.Name, entry);
                else
                    RegisterObject(entry.Name, entry.Prefab, entry.Length);
            }
        }
        public void RegisterObject(string poolName, GameObject prefab, int count)
        {
            if (prefab == null)
            {
                Debug.LogWarning("无法回收 " + poolName + "，尚未指定预制体。");
                return;
            }

            var p = new PooledInstance();
            p.Name = poolName;
            p.Prefab = prefab;
            GameObject g;
            p.PoolList = new GameObject[count];

            for (int i = 0; i < count; i++)
            {
                g = CreatePoolInstance(prefab);
                p.PoolList[i] = g;
                g.SetActive(false);
            }
            pools.Add(poolName, p);
        }
        public GameObject Instantiate(string objectName, Vector3 position, Quaternion rotation)
        {
            pools.TryGetValue(objectName, out var pool);
            if (pool == null && addressablePools.TryGetValue(objectName, out var entry))
            {
                var prefab = NetworkWrapper.Instance?.ResolveMatchPrefab(entry.AddressablePrefab, entry.Prefab);
                if (prefab != null)
                {
                    RegisterObject(entry.Name, prefab, entry.Length);
                    pools.TryGetValue(objectName, out pool);
                }
            }
            if(pool != null)
            {
                GameObject g = pool.GetCurrent();
                if(g == null)
                {
                    g = CreatePoolInstance(pool.Prefab);
                    pool.ReplaceCurrent(g);
                }
                g.transform.SetPositionAndRotation(position, rotation);
                g.SetActive(true);
                pool.SetNext();
                return g;
            }
            else
            {
                Debug.LogError(string.Format("对象 {0} 未登记到对象池。", objectName));
                return null;
            }
        }

        private GameObject CreatePoolInstance(GameObject prefab)
        {
            var instance = Instantiate(prefab, transform);
            foreach (var lifetime in instance.GetComponentsInChildren<PooledInstanceDisabler>(true))
                lifetime.PoolOwner = transform;
            return instance;
        }

        public class PooledInstance
        {
            public string Name;
            public GameObject Prefab;
            public GameObject[] PoolList;
            public int CurrentPool;

            public GameObject GetCurrent() => PoolList[CurrentPool];
            public void SetNext() { CurrentPool = (CurrentPool + 1) % PoolList.Length; }
            public void ReplaceCurrent(GameObject g) => PoolList[CurrentPool] = g;
        } 

        [Serializable]
        public class PreRegister
        {
            public string Name;
            public GameObject Prefab;
            public AssetReferenceGameObject AddressablePrefab;
            public int Length;
        }
    }
}
