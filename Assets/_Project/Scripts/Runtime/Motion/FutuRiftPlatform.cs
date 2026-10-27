using System;
using Futurift;
using Futurift.DataSenders;
using Futurift.Options;
using UnityEngine;

namespace LastTrain.Motion
{
    /// <summary>
    /// Настоящая FutuRift V2 через официальный SDK: FutuRiftController сам шлёт последние углы по UDP с периодом sendInterval.
    /// Знаки: в SDK pitch &gt; 0 — наклон вперёд (как у нас), roll — euler.z, то есть крен влево, поэтому roll инвертируется.
    /// Пределы устройства (pitch −15…21°, roll ±18°) SDK ограничивает сам; наши пределы из MotionConfig у́же.
    /// </summary>
    public sealed class FutuRiftPlatform : MonoBehaviour, IMotionPlatform
    {
        [SerializeField] string ip = "127.0.0.1";
        [SerializeField] int port = 6065;
        [SerializeField, Min(10)] int sendIntervalMs = 100;

        FutuRiftController _controller;
        bool _started;

        public string DisplayName => "FutuRift";

        // UDP не подтверждает доставку: «подключена», пока контроллер запущен без ошибок.
        public bool IsConnected => _started && _controller != null && _controller.IsConnected;

        public float LastPitch => _controller?.Pitch ?? 0f;
        public float LastRoll => _controller != null ? -_controller.Roll : 0f;

        public void Configure(FutuRiftSettings settings)
        {
            ip = settings.ip;
            port = settings.port;
            sendIntervalMs = settings.sendIntervalMs;
        }

        void OnEnable()
        {
            try
            {
                _controller = new FutuRiftController(
                    new UdpPortSender(new UdpOptions { ip = ip, port = port }),
                    new FutuRiftOptions { interval = sendIntervalMs });
                _controller.Pitch = 0f;
                _controller.Roll = 0f;
                _controller.Start();
                _started = true;
                MotionPlatforms.Register(this);
                Debug.Log($"[Motion] FutuRift: UDP {ip}:{port}, период {sendIntervalMs} мс");
            }
            catch (Exception e)
            {
                // Неверный IP или занятый сокет: игра продолжает работать без платформы.
                _started = false;
                Debug.LogError($"[Motion] FutuRift не запущена: {e.Message}");
            }
        }

        void OnDisable()
        {
            MotionPlatforms.Unregister(this);
            StopSafely();
        }

        void OnApplicationQuit()
        {
            StopSafely();
        }

        public void SendAngles(float pitch, float roll)
        {
            if (!IsConnected)
                return;
            _controller.Pitch = pitch;
            _controller.Roll = -roll;
        }

        public void Neutral()
        {
            if (_controller == null)
                return;
            _controller.Pitch = 0f;
            _controller.Roll = 0f;
        }

        /// <summary>
        /// Перед остановкой таймера SDK даём уйти хотя бы одному пакету с нулями, иначе платформа
        /// останется в последнем наклоне. Блокирует поток на один период отправки — только при выходе.
        /// </summary>
        void StopSafely()
        {
            if (!_started || _controller == null)
                return;
            Neutral();
            System.Threading.Thread.Sleep(sendIntervalMs + 30);
            try
            {
                _controller.Stop();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Motion] FutuRift: ошибка остановки: {e.Message}");
            }
            _started = false;
        }
    }
}
