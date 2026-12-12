using System;
using UnityEngine;
namespace Resonance.Core
{

    [Serializable]
    public class ButtonData
    {
        public string KeyName;
        [TextArea(1, 2)] public string Description;
        [KeyFinder] public KeyCode PrimaryKey = KeyCode.None;
        [KeyFinder] public KeyCode AlternativeKey = KeyCode.None;

        public string PrimaryAxis = "";
        public string AlternativeAxis = "";

        public bool PrimaryIsAxis = false;
        public bool AlternativeIsAxis = false;

        public float AxisValue = 1;

        private int sampledFrame = -1;
        private bool axisHeld;
        private bool axisPressed;
        private bool axisReleased;

        public bool isButtonDown()
        {
            SampleAxes();
            return axisPressed || (!PrimaryIsAxis && GameInputDevices.GetKeyDown(PrimaryKey))
                || (!AlternativeIsAxis && GameInputDevices.GetKeyDown(AlternativeKey));
        }

        public bool isButton()
        {
            SampleAxes();
            return axisHeld || (!PrimaryIsAxis && GameInputDevices.GetKey(PrimaryKey))
                || (!AlternativeIsAxis && GameInputDevices.GetKey(AlternativeKey));
        }

        public bool isButtonUp()
        {
            SampleAxes();
            return axisReleased || (!PrimaryIsAxis && GameInputDevices.GetKeyUp(PrimaryKey))
                || (!AlternativeIsAxis && GameInputDevices.GetKeyUp(AlternativeKey));
        }

        private void SampleAxes()
        {
            if (sampledFrame == Time.frameCount) return;
            sampledFrame = Time.frameCount;
            bool held = (PrimaryIsAxis && AxisMatches(PrimaryAxis))
                || (AlternativeIsAxis && AxisMatches(AlternativeAxis));
            axisPressed = held && !axisHeld;
            axisReleased = !held && axisHeld;
            axisHeld = held;
        }

        private bool AxisMatches(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            float value = GameInputDevices.GetAxis(name);
            if (Mathf.Approximately(AxisValue, 0)) return Mathf.Approximately(value, 0);
            float threshold = Mathf.Min(Mathf.Abs(AxisValue), 0.5f);
            return value * Mathf.Sign(AxisValue) >= threshold;
        }

        public string GetInputName()
        {
            if (PrimaryIsAxis) return PrimaryAxis;
            else return PrimaryKey.ToString();
        }
    }
}
