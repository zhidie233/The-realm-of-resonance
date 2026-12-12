using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Resonance.Core;
namespace Resonance.UI
{

    public class GameRoomPreview : MonoBehaviour
    {

        [Header("References")]
        public Image MapPreview;
        public TextMeshProUGUI MapNameText;

        public void Show(GameRoomInfo info)
        {
            var map = info.GetMapInfo();
            Show(map.Preview, map.ShowName);
        }

        internal void Show(Sprite preview, string mapName)
        {
            MapPreview.sprite = preview;
            MapNameText.text = mapName.ToUpper();
        }
    }
}
