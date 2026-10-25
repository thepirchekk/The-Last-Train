using UnityEngine.XR;

namespace LastTrain.XR
{
    /// <summary>
    /// Вибрация контроллеров через XR InputDevices (работает с OpenXR). Без гарнитуры вызовы безопасно игнорируются.
    /// </summary>
    public static class Haptics
    {
        public static void Pulse(HandSide side, float amplitude, float duration)
        {
            if (side == HandSide.None || amplitude <= 0f || duration <= 0f)
                return;

            var device = InputDevices.GetDeviceAtXRNode(side == HandSide.Left ? XRNode.LeftHand : XRNode.RightHand);
            if (!device.isValid || !device.TryGetHapticCapabilities(out var capabilities) || !capabilities.supportsImpulse)
                return;

            device.SendHapticImpulse(0, UnityEngine.Mathf.Clamp01(amplitude), duration);
        }
    }
}
