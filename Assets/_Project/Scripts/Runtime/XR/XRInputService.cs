using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace LastTrain.XR
{
    /// <summary>
    /// Grip, Trigger и состояние трекинга контроллеров (GDD, раздел 20.2). Позы контроллеров задают TrackedPoseDriver.
    /// Для отладки без гарнитуры значение Grip можно переопределить.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class XRInputService : MonoBehaviour
    {
        const int PositionTrackedFlag = 1 << 0; // UnityEngine.XR.InputTrackingState.Position

        public static XRInputService Instance { get; private set; }

        sealed class HandActions
        {
            public InputAction Grip;
            public InputAction Trigger;
            public InputAction TrackingState;
            public float? GripOverride;

            public HandActions(string hand)
            {
                Grip = new InputAction($"{hand}Grip", InputActionType.Value, $"<XRController>{{{hand}}}/{{Grip}}", expectedControlType: "Axis");
                Trigger = new InputAction($"{hand}Trigger", InputActionType.Value, $"<XRController>{{{hand}}}/{{Trigger}}", expectedControlType: "Axis");
                TrackingState = new InputAction($"{hand}TrackingState", InputActionType.Value, $"<XRController>{{{hand}}}/trackingState", expectedControlType: "Integer");
            }

            public void SetEnabled(bool enabled)
            {
                foreach (var action in new[] { Grip, Trigger, TrackingState })
                {
                    if (enabled)
                        action.Enable();
                    else
                        action.Disable();
                }
            }

            public void Dispose()
            {
                Grip.Dispose();
                Trigger.Dispose();
                TrackingState.Dispose();
            }
        }

        HandActions _left;
        HandActions _right;

        void Awake()
        {
            Instance = this;
            _left = new HandActions("LeftHand");
            _right = new HandActions("RightHand");
        }

        void OnEnable()
        {
            _left.SetEnabled(true);
            _right.SetEnabled(true);
        }

        void OnDisable()
        {
            _left.SetEnabled(false);
            _right.SetEnabled(false);
        }

        void OnDestroy()
        {
            _left.Dispose();
            _right.Dispose();
            if (Instance == this)
                Instance = null;
        }

        public float GetGrip(HandSide side)
        {
            var hand = Get(side);
            if (hand == null)
                return 0f;
            if (hand.GripOverride.HasValue)
                return hand.GripOverride.Value;
            return hand.Grip.ReadValue<float>();
        }

        public float GetTrigger(HandSide side)
        {
            var hand = Get(side);
            if (hand == null)
                return 0f;
            return hand.Trigger.ReadValue<float>();
        }

        /// <summary>Контроллер этой руки подключён к Input System.</summary>
        public bool HasDevice(HandSide side)
        {
            var hand = Get(side);
            return hand != null && hand.TrackingState.controls.Count > 0;
        }

        /// <summary>Позиция контроллера отслеживается. Без устройства считается отслеживаемой, чтобы руки были видны в редакторе.</summary>
        public bool IsTracked(HandSide side)
        {
            if (!HasDevice(side))
                return true;
            return (Get(side).TrackingState.ReadValue<int>() & PositionTrackedFlag) != 0;
        }

        /// <summary>Отладка: принудительное значение Grip (null — вернуть чтение с контроллера).</summary>
        public void SetGripOverride(HandSide side, float? value)
        {
            var hand = Get(side);
            if (hand != null)
                hand.GripOverride = value;
        }

        HandActions Get(HandSide side)
        {
            if (side == HandSide.Left)
                return _left;
            if (side == HandSide.Right)
                return _right;
            return null;
        }
    }
}

namespace LastTrain.XR
{
    public enum HandSide
    {
        None,
        Left,
        Right
    }
}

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

            XRNode node = XRNode.RightHand;
            if (side == HandSide.Left)
                node = XRNode.LeftHand;
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid || !device.TryGetHapticCapabilities(out var capabilities) || !capabilities.supportsImpulse)
                return;

            device.SendHapticImpulse(0, UnityEngine.Mathf.Clamp01(amplitude), duration);
        }
    }
}
