using System;
using System.Collections.Generic;
using Resonance.Domain.Anomaly;
using UnityEngine;

namespace Resonance.Anomaly
{
    [CreateAssetMenu(fileName = "ResonanceConfig", menuName = "项目/共振/ResonanceConfig")]
    public class ResonanceConfig : ScriptableObject
    {
        [Serializable]
        private class ResonanceChangeData
        {
            [SerializeField] private ResonanceTrigger trigger;
            [SerializeField] private float magnification;
            [SerializeField] private bool authorityOnly;
            [SerializeField, HideInInspector] private string key;

            public ResonanceRule ToRule()
            {
                if (trigger != ResonanceTrigger.None)
                    return new ResonanceRule(trigger, magnification, authorityOnly);

                if (!Enum.TryParse(key, out ResonanceTrigger migrated)) return default;
                bool fromObjective = migrated == ResonanceTrigger.FlagPickUp
                    || migrated == ResonanceTrigger.FlagCapture || migrated == ResonanceTrigger.FlagRecover;
                return new ResonanceRule(migrated, magnification, fromObjective);
            }
        }

        [SerializeField] private List<ResonanceChangeData> resonanceChanges =
            new List<ResonanceChangeData>();

        public IEnumerable<ResonanceRule> EnumerateRules()
        {
            foreach (var entry in resonanceChanges)
            {
                if (entry != null) yield return entry.ToRule();
            }
        }
    }
}
