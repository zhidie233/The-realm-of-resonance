using Resonance.Foundation;
using UnityEngine;

namespace Resonance.Core
{
    public static class PlayerClassSelection
    {
        private static string Key => $"{Application.productName}.playerclass";

        public static PlayerClass Read() => (PlayerClass)PlayerPrefs.GetInt(Key, (int)PlayerClass.Vanguard);

        public static void Save(PlayerClass playerClass) => PlayerPrefs.SetInt(Key, (int)playerClass);
    }
}
