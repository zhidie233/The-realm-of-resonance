using UnityEngine;
namespace Resonance.UI
{

    public class InputDeviceSwitcher : MonoBehaviour
    {
        private void Awake() => gameObject.SetActive(false);
    }
}
