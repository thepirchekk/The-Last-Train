using LastTrain.Cockpit;
using LastTrain.Combat;
using LastTrain.Tools;
using LastTrain.Train;
using LastTrain.XR;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace LastTrain.DebugTools
{
    /// <summary>Все клавиши машиниста без шлема собраны в одном компоненте.</summary>
    public sealed class DebugKeyboardInput : MonoBehaviour
    {
        [SerializeField] ThrottleLeverController lever;
        [SerializeField] ShockSystem shock;
        [SerializeField] HornSystem horn;
        [SerializeField] TrainHull hull;
        [SerializeField, Min(0f)] float damageStep = 10f;
        [SerializeField] bool throttleEnabled = true;
        [SerializeField] bool toolsEnabled = true;
        [SerializeField] bool damageEnabled = true;
        int? _notch;

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            ReadThrottle(keyboard);
            ReadTools(keyboard);
            ReadDamage(keyboard);
        }

        void ReadThrottle(Keyboard keyboard)
        {
            if (!throttleEnabled || lever == null || XRSettings.isDeviceActive || Time.timeScale <= 0f || CabScreenMenu.IsOpen)
                return;
            int current = lever.Notch;
            if (_notch.HasValue)
                current = _notch.Value;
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

        void ReadTools(Keyboard keyboard)
        {
            if (!toolsEnabled || XRSettings.isDeviceActive)
                return;
            if (Time.timeScale <= 0f || CabScreenMenu.IsOpen)
            {
                // Отпускание гудка обрабатываем даже при открытой паузе.
                if (horn != null && keyboard.hKey.wasReleasedThisFrame)
                    horn.SetDebugHeld(false);
                return;
            }
            if (shock != null && keyboard.fKey.wasPressedThisFrame)
                shock.TryShock(HandSide.None);
            if (horn != null && keyboard.hKey.wasPressedThisFrame)
                horn.SetDebugHeld(true);
            else if (horn != null && keyboard.hKey.wasReleasedThisFrame)
                horn.SetDebugHeld(false);
        }

        void ReadDamage(Keyboard keyboard)
        {
            if (!damageEnabled || hull == null || !keyboard.jKey.wasPressedThisFrame || Time.timeScale <= 0f || CabScreenMenu.IsOpen)
                return;
            DamageInfo info = new DamageInfo(damageStep, DamageType.Debug, gameObject);
            if (keyboard.shiftKey.isPressed)
                hull.Health.Kill(info);
            else
                hull.Health.TakeDamage(info);
        }
    }
}
