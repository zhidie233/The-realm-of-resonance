using TMPro;
namespace Resonance.UI
{
    public partial class LobbyUI
    {
        public void EnterName(TMP_InputField field = null)
        {
            if (field == null || string.IsNullOrEmpty(field.text))
                return;

            fusion.ConfirmNickname(field.text);
        }

        public void OnEnterPassword(TMP_InputField pass)
        {
            fusion.JoinWithPassword(pass.text);
        }
    }
}
