using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace LastTrain.DebugTools
{
    /// <summary>
    /// Отладка без гарнитуры: зажатая правая кнопка мыши поворачивает голову игрока (камеру рига).
    /// С активной гарнитурой ничего не делает — камерой управляет трекинг.
    /// </summary>
    public sealed class DebugMouseLook : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [SerializeField, Min(0.01f)] float sensitivity = 0.15f;
        [SerializeField, Range(10f, 89f)] float maxPitch = 80f;

        float _yaw;
        float _pitch;
        bool _initialized;
        TrackedPoseDriver _poseDriver;

        void Update()
        {
            Camera cam = viewCamera;
            if (cam == null)
                cam = Camera.main;
            if (cam == null)
                return;

            // Без гарнитуры TrackedPoseDriver каждый кадр возвращает камеру к стартовой позе
            // (привязки не нашли устройство, а состояние трекинга по умолчанию «валидно») — выключаем его на это время.
            if (_poseDriver == null)
                _poseDriver = cam.GetComponent<TrackedPoseDriver>();
            if (_poseDriver != null && _poseDriver.enabled != XRSettings.isDeviceActive)
                _poseDriver.enabled = XRSettings.isDeviceActive;

            var mouse = Mouse.current;
            if (mouse == null || XRSettings.isDeviceActive)
                return;
            if (!_initialized)
            {
                var euler = cam.transform.localEulerAngles;
                _yaw = euler.y;
                _pitch = Mathf.DeltaAngle(0f, euler.x);
                _initialized = true;
            }

            if (!mouse.rightButton.isPressed)
                return;
            var delta = mouse.delta.ReadValue() * sensitivity;
            _yaw += delta.x;
            _pitch = Mathf.Clamp(_pitch - delta.y, -maxPitch, maxPitch);
            cam.transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }
    }
}
