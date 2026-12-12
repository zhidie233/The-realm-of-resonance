using System.Collections.Generic;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.World
{

    public class SpawnPointManager : MonoBehaviour
    {
        public SpawnMode spawnMode = SpawnMode.Random;
        [GameToggle] public bool drawSpawnPoints = true;

        [Header("References")]
        public Component killCameraInstance;
    #if UNITY_EDITOR
        public Mesh SpawnPointPlayerGizmo;
    #endif

        private readonly List<SpawnLocation> spawnPoints = new List<SpawnLocation>();
        private int currentSpawnpoint = -1;
        private bool scanComplete;

        private void OnEnable()
        {
            EventBus.Subscribe<SpawnLocationChanged>(UpdateSpawnPoint);
            RegisterScenePoints();
        }

        private void Start() => RegisterScenePoints();

        private void RegisterScenePoints()
        {
            if (scanComplete || !gameObject.scene.isLoaded) return;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var point in root.GetComponentsInChildren<SpawnLocation>())
                    UpdateSpawnPoint(new SpawnLocationChanged(point, point.isActiveAndEnabled));
            }
            scanComplete = true;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SpawnLocationChanged>(UpdateSpawnPoint);
            spawnPoints.Clear();
            currentSpawnpoint = -1;
            scanComplete = false;
        }

        private void UpdateSpawnPoint(SpawnLocationChanged change)
        {
            if (change.Point.gameObject.scene != gameObject.scene) return;
            if (!change.Available)
                spawnPoints.Remove(change.Point);
            else if (!spawnPoints.Contains(change.Point))
                spawnPoints.Add(change.Point);
        }
        public void GetPlayerSpawnPosition(Team team, out Vector3 position, out Quaternion rotation)
        {
            var point = GetSpawnPointForTeam(team);
            if (point == null)
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
                Debug.LogWarning($"场景中没有找到阵营 {team} 的出生点。");
                return;
            }

            point.GetSpawnPosition(out position, out rotation);
        }
        public SpawnLocation GetSpawnPointForTeam(Team team) => GetSpawnPointForTeam(team, spawnMode);
        public SpawnLocation GetSpawnPointForTeam(Team team, SpawnMode m_spawnMode)
        {
            switch(m_spawnMode)
            {
                case SpawnMode.Random:
                default:
                    return GetRandomSpawnPoint(team);
                case SpawnMode.Sequential:
                    return GetSequentialSpawnPoint(team);
            }
        }

        public SpawnLocation GetRandomSpawnPoint(Team team)
        {
            var teamPoints = GetListOfPointsForTeam(team);
            if(teamPoints.Count <= 0) return null;

            return teamPoints[Random.Range(0, teamPoints.Count)];
        }

        public SpawnLocation GetSequentialSpawnPoint(Team team)
        {
            var teamPoints = GetListOfPointsForTeam(team);
            if (teamPoints.Count <= 0) return null;

            currentSpawnpoint = (currentSpawnpoint + 1) % teamPoints.Count;
            return teamPoints[currentSpawnpoint];
        }
        public List<SpawnLocation> GetListOfPointsForTeam(Team team)
        {
            if (team == Team.None) team = Team.All;

            var teamPoints = spawnPoints.FindAll(x => x.team == team);
            if (teamPoints.Count <= 0)
            {
                Debug.LogWarning("该阵营没有出生点：" + team.GetTeamName());
            }
            return teamPoints;
        }

        public SpawnLocation GetSingleRandom() => spawnPoints[Random.Range(0, spawnPoints.Count)];

        [System.Serializable]
        public enum SpawnMode
        {
            Random = 1,
            Sequential = 2,
        }

        private static SpawnPointManager _instance;
        public static SpawnPointManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<SpawnPointManager>();
                }
                return _instance;
            }
        }
    }
}
