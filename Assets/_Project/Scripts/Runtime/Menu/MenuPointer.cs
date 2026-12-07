using LastTrain.XR;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace LastTrain.Menu
{
    /// <summary>
    /// Луч меню (GDD, раздел 5): от контроллера, нажатие — курок. Режим Mouse — для отладки без гарнитуры:
    /// луч из камеры через курсор, нажатие — ЛКМ. Каждый режим сам выключается, когда другой уместнее.
    /// </summary>
    public sealed class MenuPointer : MonoBehaviour
    {
        public enum Source
        {
            Controller,
            Mouse
        }

        [SerializeField] Source source = Source.Controller;
        [SerializeField] HandSide hand = HandSide.Right;
        [Tooltip("Для режима Mouse; пусто — Camera.main")]
        [SerializeField] Camera viewCamera;
        [SerializeField] LineRenderer line;
        [SerializeField] Transform reticle;
        [SerializeField, Min(0.1f)] float maxDistance = 6f;
        [SerializeField] LayerMask layers = ~0;
        [SerializeField, Range(0f, 1f)] float pressThreshold = 0.7f;
        [SerializeField, Range(0f, 1f)] float releaseThreshold = 0.35f;

        MenuButton _hovered;
        bool _triggerHeld;

        public MenuButton Hovered => _hovered;

        void OnDisable()
        {
            SetHovered(null);
            ShowRay(false, Vector3.zero, Vector3.zero);
        }

        void Update()
        {
            if (MenuButton.EnabledCount == 0 || !TryGetRay(out var ray))
            {
                SetHovered(null);
                ShowRay(false, Vector3.zero, Vector3.zero);
                return;
            }

            MenuButton target = null;
            var end = ray.origin + ray.direction * maxDistance;
            if (Physics.Raycast(ray, out var hit, maxDistance, layers, QueryTriggerInteraction.Collide))
            {
                end = hit.point;
                target = hit.collider.GetComponentInParent<MenuButton>();
            }
            SetHovered(target);
            ShowRay(source == Source.Controller, ray.origin, end);
            if (reticle != null)
            {
                reticle.gameObject.SetActive(target != null);
                reticle.position = end;
            }

            if (PressedThisFrame() && _hovered != null)
                _hovered.Click();
        }

        bool TryGetRay(out Ray ray)
        {
            ray = default;
            var xrActive = XRSettings.isDeviceActive;
            if (source == Source.Mouse)
            {
                var cam = viewCamera;
                if (cam == null)
                    cam = Camera.main;
                if (xrActive || Mouse.current == null || cam == null)
                    return false;
                ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                return true;
            }

            var input = XRInputService.Instance;
            if (!xrActive || input == null || !input.IsTracked(hand))
                return false;
            ray = new Ray(transform.position, transform.forward);
            return true;
        }

        bool PressedThisFrame()
        {
            if (source == Source.Mouse)
                return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

            // Гистерезис, чтобы дрожащий курок не нажимал кнопку дважды.
            var value = 0f;
            if (XRInputService.Instance != null)
                value = XRInputService.Instance.GetTrigger(hand);
            if (!_triggerHeld && value >= pressThreshold)
            {
                _triggerHeld = true;
                return true;
            }
            if (_triggerHeld && value <= releaseThreshold)
                _triggerHeld = false;
            return false;
        }

        void SetHovered(MenuButton button)
        {
            if (_hovered == button)
                return;
            if (_hovered != null)
                _hovered.SetHovered(false);
            _hovered = button;
            if (_hovered != null)
                _hovered.SetHovered(true);
        }

        void ShowRay(bool visible, Vector3 from, Vector3 to)
        {
            if (line == null)
                return;
            line.enabled = visible;
            if (!visible)
            {
                if (reticle != null)
                    reticle.gameObject.SetActive(false);
                return;
            }
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }
    }
}
