using LastTrain.Tools;
using LastTrain.Cockpit;
using LastTrain.XR;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace LastTrain.DebugTools
{
    /// <summary>Отладка без гарнитуры: F — разряд, удержание H — гудок. Отключается при активной гарнитуре.</summary>
    public sealed class DebugToolsKeyboard : MonoBehaviour
    {
        [SerializeField] ShockSystem shock;
        [SerializeField] HornSystem horn;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || XRSettings.isDeviceActive)
                return;
            if (Time.timeScale <= 0f || CabScreenMenu.IsOpen)
            {
                if (horn != null && keyboard.hKey.wasReleasedThisFrame)
                    horn.SetDebugHeld(false);
                return;
            }
            if (shock != null && keyboard.fKey.wasPressedThisFrame)
                shock.TryShock(HandSide.None);
            // Только по нажатию и отпусканию, чтобы не перебивать другие отладочные вызовы SetDebugHeld.
            if (horn != null && keyboard.hKey.wasPressedThisFrame)
                horn.SetDebugHeld(true);
            else if (horn != null && keyboard.hKey.wasReleasedThisFrame)
                horn.SetDebugHeld(false);
        }
    }
}
