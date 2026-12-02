using LastTrain.Cockpit;
using LastTrain.Train;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Отладка без гарнитуры: W/S — ступень вперёд/назад, X — экстренное, Q — отпустить рукоятку (проверка бдительности).
    /// Отключается, когда активно XR-устройство.
    /// </summary>
    public sealed class DebugThrottleKeyboard : MonoBehaviour
    {
        [SerializeField] ThrottleLeverController lever;

        int? _notch;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (lever == null || keyboard == null || XRSettings.isDeviceActive || Time.timeScale <= 0f || CabScreenMenu.IsOpen)
                return;

            var current = _notch ?? lever.Notch;
            if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame)
                Apply(Mathf.Min(current + 1, ThrottleNotch.MaxTraction));
            else if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
                Apply(Mathf.Max(current - 1, ThrottleNotch.Emergency));
            else if (keyboard.xKey.wasPressedThisFrame)
                Apply(ThrottleNotch.Emergency);
            else if (keyboard.qKey.wasPressedThisFrame)
                Apply(null);
        }

        void Apply(int? notch)
        {
            _notch = notch;
            lever.SetDebugNotch(notch);
        }
    }
}
