using VContainer;
namespace Resonance.Core
{

    public static class InputHandler
    {
        public static InputBindings InputData => RuntimeScope.Root.Container.Resolve<InputBindings>();

        public static void Initialize()
        {
            InputData.Initialize();
        }

        public static bool isButton(string keyName)
        {
            return InputData.GetButton(keyName);
        }

        public static bool isButtonDown(string keyName)
        {
            return InputData.GetButtonDown(keyName);
        }

        public static bool isButtonUp(string keyName)
        {
            return InputData.GetButtonUp(keyName);
        }

        public static string GetButtonName(string keyName)
        {
            return InputData.GetButtonName(keyName);
        }

        public static float VerticalAxis => MovementAxis("Forward", "Backward");
        public static float HorizontalAxis => MovementAxis("Right", "Left");

        private static float MovementAxis(string positive, string negative)
        {
            bool forward = isButton(positive);
            bool backward = isButton(negative);
            if (forward && backward) return 0.5f;
            return (forward ? 1 : 0) - (backward ? 1 : 0);
        }

    }
}
