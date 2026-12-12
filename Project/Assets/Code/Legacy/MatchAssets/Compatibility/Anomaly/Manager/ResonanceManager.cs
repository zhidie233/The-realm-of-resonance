using System.Collections.Generic;
using ExitGames.Client.Photon;
using UnityEngine;
using Resonance.Foundation;
using Resonance.Domain.Anomaly;
using Resonance.Core;
using Resonance.Multiplayer;

namespace Resonance.Anomaly
{
    public class ResonanceManager : NetworkActorBehaviour
    {
        public static ResonanceManager Instance { get; private set; }

        [Header("当前共鸣值")]
        [SerializeField] private float currentResonance = 0f;

        private readonly ResonanceRuleEngine _ruleEngine = new ResonanceRuleEngine();
        private readonly List<IResonanceEffect> _effects = new List<IResonanceEffect>();
        private IResonanceStateSync _stateSync;
        private bool effectsReady;

        private IResonanceStateSync StateSync => _stateSync ?? (_stateSync = new PhotonResonanceSync());

        protected virtual void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _stateSync = new PhotonResonanceSync();
        }

        public void ConfigureSync(IResonanceStateSync sync)
        {
            _stateSync = sync ?? new PhotonResonanceSync();
        }

        public void RegisterEffect(IResonanceEffect effect)
        {
            if (effect == null || _effects.Contains(effect)) return;
            _effects.Add(effect);
            if (effectsReady) effect.Initialize(currentResonance);
        }

        public void UnregisterEffect(IResonanceEffect effect)
        {
            if (effect != null) _effects.Remove(effect);
        }

        protected virtual void OnEnable()
        {
            NetworkCallbacks.RoomPropertiesUpdate += OnRoomPropertiesUpdate;
            NetworkWrapper.AddNetworkCallback(NetProtocol.ResonanceChangeEvent, HandleNetworkChangeRequest);
            EventBus.Subscribe<CombatDamageDealtEvent>(HandleCombatDamageDealt);
            EventBus.Subscribe<ObjectiveStateChangedEvent>(HandleObjectiveStateChanged);
            EventBus.Subscribe<ResonanceImpulseEvent>(HandleResonanceImpulse);
            EventBus.Subscribe<RoundEndedEvent>(HandleRoundEnded);
            EventBus.Subscribe<RoomPropertiesResetEvent>(HandleRoomPropertiesReset);
        }

        protected virtual void OnDisable()
        {
            NetworkCallbacks.RoomPropertiesUpdate -= OnRoomPropertiesUpdate;
            NetworkWrapper.RemoveNetworkCallback(HandleNetworkChangeRequest);
            EventBus.Unsubscribe<CombatDamageDealtEvent>(HandleCombatDamageDealt);
            EventBus.Unsubscribe<ObjectiveStateChangedEvent>(HandleObjectiveStateChanged);
            EventBus.Unsubscribe<ResonanceImpulseEvent>(HandleResonanceImpulse);
            EventBus.Unsubscribe<RoundEndedEvent>(HandleRoundEnded);
            EventBus.Unsubscribe<RoomPropertiesResetEvent>(HandleRoomPropertiesReset);
        }

        private void Start()
        {
            var config = ProjectConfigRoot.Instance.resonanceConfig;
            if (config != null)
            {
                _ruleEngine.LoadRules(config.EnumerateRules());
            }
            _ruleEngine.IsEnabled = ProjectConfigRoot.Instance.resonanceEnabled;

            float initial = StateSync.TryReadCurrentValue(out float roomValue) ? roomValue : 0f;
            SetCurrentValue(initial);

            foreach (var manager in FindObjectsOfType<EnvironmentEffectManager>(true))
            {
                RegisterEffect(manager);
            }
            effectsReady = true;
            foreach (var effect in _effects.ToArray())
                effect.Initialize(currentResonance);
            RuntimeHud.Current?.SetResonance(currentResonance);
        }

        public void ChangeResonance(ResonanceTrigger trigger, float multiplier = 1f)
        {
            if (!StateSync.IsAuthority) return;
            _ruleEngine.IsEnabled = ProjectConfigRoot.Instance.resonanceEnabled;

            if (!_ruleEngine.TryApplyChange(trigger, multiplier, out float updated)) return;

            currentResonance = updated;
            StateSync.PublishValue(currentResonance);
            DispatchResonanceChanged();
        }

        public static void RequestChange(ResonanceTrigger trigger, float damage)
        {
            if (Instance == null) return;
            Instance.SendChangeRequest(trigger, damage);
        }

        void SendChangeRequest(ResonanceTrigger trigger, float damage)
        {
            if (StateSync.IsAuthority)
            {
                ChangeResonance(trigger, damage);
                return;
            }
            StateSync.RequestAuthorityChange(trigger, damage);
        }

        private void HandleNetworkChangeRequest(Hashtable data)
        {
            if (data == null || !data.TryGetValue("key", out object key)
                || !data.TryGetValue("mul", out object rawMultiplier) || !(rawMultiplier is float multiplier)
                || float.IsNaN(multiplier) || float.IsInfinity(multiplier))
                return;

            ResonanceTrigger trigger;
            if (key is int triggerId)
                trigger = (ResonanceTrigger)triggerId;
            else if (!(key is string legacyKey) || !System.Enum.TryParse(legacyKey, out trigger))
                return;

            if (_ruleEngine.TryGetRule(trigger, out var rule) && !rule.AuthorityOnly)
                ChangeResonance(trigger, multiplier);
        }

        void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
        {
            if (!propertiesThatChanged.ContainsKey(NetProtocol.ResonanceValueKey)) return;

            SetCurrentValue((float)propertiesThatChanged[NetProtocol.ResonanceValueKey]);
            DispatchResonanceChanged();
        }

        public float GetCurrentResonance() => currentResonance;

        private void SetCurrentValue(float value)
        {
            _ruleEngine.SetValue(value);
            currentResonance = _ruleEngine.CurrentValue;
        }

        private void DispatchResonanceChanged()
        {
            for (int i = 0; i < _effects.Count; i++)
            {
                _effects[i]?.ApplyResonance(currentResonance);
            }
            RuntimeHud.Current?.SetResonance(currentResonance);
        }

        private void DispatchEffectsReset()
        {
            for (int i = 0; i < _effects.Count; i++)
            {
                _effects[i]?.ResetEffect(currentResonance);
            }
        }

        private void HandleCombatDamageDealt(CombatDamageDealtEvent e)
        {
            var contribution = ResonanceContributionRouter.RouteCombatDamage(
                (int)e.AttackerTeam,
                (int)e.VictimTeam,
                e.Damage,
                e.IsOneTeamMode);
            ApplyContribution(contribution);
        }

        private void HandleObjectiveStateChanged(ObjectiveStateChangedEvent e)
        {
            ApplyContribution(new ResonanceContribution(e.Kind, 1));
        }

        private void HandleResonanceImpulse(ResonanceImpulseEvent e)
        {
            ApplyContribution(new ResonanceContribution(e.Trigger, e.Multiplier));
        }

        private void HandleRoundEnded(RoundEndedEvent e)
        {
            DispatchEffectsReset();
        }

        private void HandleRoomPropertiesReset(RoomPropertiesResetEvent e)
        {
            _ruleEngine.Reset(0f);
            currentResonance = _ruleEngine.CurrentValue;
            if (StateSync.IsAuthority)
            {
                StateSync.PublishValue(currentResonance);
            }
            DispatchEffectsReset();
            RuntimeHud.Current?.SetResonance(currentResonance);
        }

        private void ApplyContribution(ResonanceContribution contribution)
        {
            if (!contribution.IsValid || !_ruleEngine.TryGetRule(contribution.Trigger, out var rule)) return;

            if (rule.AuthorityOnly)
            {
                ChangeResonance(contribution.Trigger, contribution.Multiplier);
            }
            else
            {
                SendChangeRequest(contribution.Trigger, contribution.Multiplier);
            }
        }

        private sealed class PhotonResonanceSync : IResonanceStateSync
        {
            public bool IsAuthority => NetworkWrapper.IsMasterClient;

            public bool TryReadCurrentValue(out float value)
            {
                if (!NetworkWrapper.InRoom)
                {
                    value = 0f;
                    return false;
                }

                if (NetworkWrapper.CurrentRoom.CustomProperties.TryGetValue(NetProtocol.ResonanceValueKey, out object raw)
                    && raw is float f)
                {
                    value = f;
                    return true;
                }

                value = 0f;
                return false;
            }

            public void PublishValue(float value)
            {
                if (!NetworkWrapper.InRoom) return;
                Hashtable properties = new Hashtable();
                properties[NetProtocol.ResonanceValueKey] = value;
                NetworkWrapper.CurrentRoom.SetCustomProperties(properties);
            }

            public void RequestAuthorityChange(ResonanceTrigger trigger, float multiplier)
            {
                if (!NetworkWrapper.InRoom || NetworkWrapper.Instance == null || NetworkWrapper.MasterClient == null) return;
                Hashtable data = new Hashtable
                {
                    ["key"] = trigger.ToString(),
                    ["mul"] = multiplier
                };
                NetworkWrapper.Instance.SendDataOverNetworkToPlayer(NetProtocol.ResonanceChangeEvent, data, NetworkWrapper.MasterClient);
            }
        }
    }
}
