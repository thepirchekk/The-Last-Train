using LastTrain.Cockpit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Отладка без гарнитуры: удержание левой кнопки мыши над кнопкой пульта эмулирует нажатие пальцем.
    /// Отключается, когда активно XR-устройство. Кнопке нужен коллайдер.
    /// </summary>
    public sealed class DebugMousePoker : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [SerializeField, Min(0.1f)] float maxDistance = 5f;
        [SerializeField] LayerMask layers = ~0;

        CockpitButton _held;

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || XRSettings.isDeviceActive)
            {
                ReleaseHeld();
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                Camera cam = viewCamera;
            if (cam == null)
                cam = Camera.main;
                if (cam == null)
                    return;
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                // Поезд двигается в Update, а коллайдеры кабины догоняют его только на шаге физики:
                // на ходу луч бил бы в место, где кнопка была кадр назад.
                Physics.SyncTransforms();
                if (Physics.Raycast(ray, out var hit, maxDistance, layers, QueryTriggerInteraction.Collide))
                {
                    _held = hit.collider.GetComponentInParent<CockpitButton>();
                    if (_held != null)
                        _held.SetSimulatedHeld(true);
                }
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                ReleaseHeld();
            }
        }

        void OnDisable()
        {
            ReleaseHeld();
        }

        void ReleaseHeld()
        {
            if (_held == null)
                return;
            _held.SetSimulatedHeld(false);
            _held = null;
        }
    }
}
