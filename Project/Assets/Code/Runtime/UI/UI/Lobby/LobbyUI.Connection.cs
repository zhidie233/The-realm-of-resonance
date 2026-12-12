using TMPro;
using Resonance.Core;
namespace Resonance.UI
{
    public partial class LobbyUI
    {
        internal TMP_Dropdown RegionDropdown => ServersDropdown;

        public void EnterName(TMP_InputField field = null)
        {
            if (field == null || string.IsNullOrEmpty(field.text))
                return;

            if (fusion != null)
            {
                fusion.ConfirmNickname(field.text);
                return;
            }
            int check = legacy.CheckPlayerName(field.text);
            if (check == 1)
            {
                legacy.CachePlayerName = field.text;
                SetEnableWindow("user password", true);
                return;
            }
            else if (check == 2)
            {
                field.text = string.Empty;
                return;
            }
            legacy.SetPlayerName(field.text);
        }

        public void EnterPassword(TMP_InputField field = null)
        {
            if (field == null || string.IsNullOrEmpty(field.text))
                return;

            string pass = field.text;
            if (!legacy.EnterPassword(pass))
            {
                field.text = string.Empty;
            }
        }

        public void OnEnterPassword(TMP_InputField pass)
        {
            if (fusion != null)
            {
                fusion.JoinWithPassword(pass.text);
                return;
            }
            if (!legacy.SetRoomPassword(pass.text))
            {
                PasswordLogText.text = "Wrong room password";
            }
        }

        public void ChangeServerCloud(int id)
        {
            confirmationWindow.AskConfirmation(GameTexts.ChangeRegionAsk, () =>
             {
                 legacy.ConnectToServerRegion(id);
             });
        }

        public void LoadLocalLevel(string level)
        {
            legacy.LoadLocalLevel(level);
        }
    }
}
