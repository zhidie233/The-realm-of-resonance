using UnityEngine;
using System.Linq;
namespace Resonance.Foundation
{

    public static class StringHelpers
    {
        public static string[] AsStringArray(this int[] values, string suffix = "") =>
            values.Select(value => value.ToString() + suffix).ToArray();

        public static string GetTimeFormat(float m, float s)
        {
            return string.Format("{0:00}:{1:00}", m, s);
        }

        public static string GetTimeFormat(int seconds)
        {
            int minutes = seconds > 60 ? seconds / 60 : 0;
            return string.Format("{0:00}:{1:00}", minutes, seconds);
        }
        public static string NicifyVariableName(string str)
        {
            if (string.IsNullOrEmpty(str)) return str;

            string result = "";
            for (int i = 0; i < str.Length; i++)
            {
                if (i == 0)
                {
                    result += char.ToUpper(str[i]);
                    continue;
                }
                if (char.IsUpper(str[i]) == true && i != 0)
                {
                    result += " ";
                }

                result += str[i];
            }
            return result;
        }
        public static string GenerateKey(int length = 7)
        {
            string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789abcdefghlmnopqrustowuvwxyz";
            string key = "";
            for (int i = 0; i < length; i++)
            {
                key += chars[Random.Range(0, chars.Length)];
            }
            return key;
        }
    }
}
