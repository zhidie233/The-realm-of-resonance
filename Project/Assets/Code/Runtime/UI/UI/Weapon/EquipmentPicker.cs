using UnityEngine;
using TMPro;
using Resonance.Foundation;
using Resonance.Core;
namespace Resonance.UI
{

    public class EquipmentPicker : MonoBehaviour
    {
        private TMP_Dropdown dropdown;

        private void Awake()
        {
            if (dropdown == null)
            {
                dropdown = GetComponent<TMP_Dropdown>();
                int lid = (int)PlayerClassSelection.Read();
                dropdown.value = lid;
            }
        }

        public void OnChanged(int value)
        {
            var preset = (PlayerClass)value;
            PlayerClassSelection.Save(preset);
            EventBus.Publish(new PlayerClassChangedEvent(preset));
        }
    }
}
