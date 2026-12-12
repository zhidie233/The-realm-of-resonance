using System.Collections.Generic;
using UnityEngine;
using System;
using Resonance.Core;
namespace Resonance.Actors
{

    public class ViewRay : MonoBehaviour
    {
        public struct DetectableInfo
        {
            public string Name;
            public byte ID;
            public Action<bool> Callback;
        }

        public float ExtraRayDistance { get; set; } = 0;

        public int CheckFrameRate = 5;
        public CastMethod castMethod = CastMethod.Box;
        [Range(0.1f, 10)] public float DistanceCheck = 2;
        public LayerMask DetectLayers;
        public Vector3 boxDimension = new Vector3(0.15f, 0.15f, 0.1f);

        private bool isChecking = false;
        public bool IsCurrentlyDetecting
        { 
            get => isChecking;
            set
            {
                isChecking = value;
                if (!isChecking && m_currentDetectedItem != null)
                {
                    m_currentDetectedItem.OnUnDetectedByPlayer();
                }
            } 
        }

        private int currentFrame = 0;
        private RaycastHit RayHit;
        private IRayDetectable m_currentDetectedItem = null;
        private List<byte> activators = new List<byte>();
        private Dictionary<string, Action<bool>> triggers = new Dictionary<string, Action<bool>>();
        bool hasDetected = false;
        private byte increaseCounter = 0;

        protected virtual void Update()
        {
            if (!IsCurrentlyDetecting) { currentFrame = 0; return; }

            if(currentFrame == 0)
            {
                Fire();
            }
            currentFrame = (currentFrame + 1) % CheckFrameRate;
        }

        void Fire()
        {
            bool detected = false;
            if (castMethod == CastMethod.Box || castMethod == CastMethod.Both)
            {
                detected = Physics.BoxCast(transform.position, boxDimension, transform.forward,
                    out RayHit, transform.rotation, RayDistance, DetectLayers, QueryTriggerInteraction.Ignore);
            }
            if((castMethod == CastMethod.Ray || castMethod == CastMethod.Both) && !detected)
            {
                Ray r = new Ray(transform.position, transform.forward);
                detected = Physics.Raycast(r, out RayHit, RayDistance, DetectLayers, QueryTriggerInteraction.Ignore);
            }

            if (detected)
            {
                hasDetected = true;
                OnHit();
                if (triggers.Count > 0)
                {
                    foreach (var item in triggers.Keys)
                    {
                        if (RayHit.transform.name == item)
                        {
                            triggers[item].Invoke(true);
                        }
                    }
                }
            }
            else
            {
                UnDetectCurrentItem();
                if (triggers.Count > 0 && hasDetected)
                {
                    foreach (var item in triggers.Values)
                    {
                        item.Invoke(false);
                    }
                }
                hasDetected = false;
            }
        }
        void OnHit()
        {
            var item = RayHit.transform.GetComponent<IRayDetectable>();
            if (item != null)
            {
                if (m_currentDetectedItem != null && m_currentDetectedItem != item)
                {
                    m_currentDetectedItem.OnUnDetectedByPlayer();
                }
                m_currentDetectedItem = item;
                m_currentDetectedItem.OnRayDetectedByPlayer();
            }
            else
            {
                UnDetectCurrentItem();
            }
        }
        public void UnDetectCurrentItem()
        {
            if (m_currentDetectedItem == null) return;
            m_currentDetectedItem.OnUnDetectedByPlayer();
            m_currentDetectedItem = null;
        }
        public byte AddTrigger(DetectableInfo info)
        {
            if (triggers.ContainsKey(info.Name)) { return 0; }
            triggers.Add(info.Name, info.Callback);
            return SetActivator(true, info.ID);
        }
        public void RemoveTrigger(DetectableInfo info)
        {
            if (!triggers.ContainsKey(info.Name)) return;
            triggers.Remove(info.Name);
            SetActivator(false, info.ID);
        }
        public byte SetActivator(bool add, byte id)
        {
            if (add)
            {
                if (!activators.Contains(id))
                {
                    activators.Add(id);
                }
                else
                {
                    increaseCounter++;
                    id = increaseCounter;
                    activators.Add(id);
                }
                IsCurrentlyDetecting = true;
            }
            else
            {
                if (activators.Contains(id))
                {
                    activators.Remove(id);
                }
                if (activators.Count <= 0)
                {
                    IsCurrentlyDetecting = false;
                }
            }
            return id;
        }
        private float RayDistance => DistanceCheck + ExtraRayDistance;
        [Serializable]
        public enum CastMethod
        {
            Ray,
            Box,
            Both,
        }
    }
}
