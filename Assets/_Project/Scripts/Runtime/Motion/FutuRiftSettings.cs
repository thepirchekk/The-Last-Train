using UnityEngine;

namespace LastTrain.Motion
{
    /// <summary>
    /// Подключение FutuRift V2 через официальный SDK (UDP). Лежит в Resources, его читает GameManager при запуске.
    /// На ПК платформа слушает программа FutuRift на 127.0.0.1; со standalone-Quest нужен IP компьютера в локальной сети.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Train/Config/FutuRift Settings", fileName = ResourceName)]
    public sealed class FutuRiftSettings : ScriptableObject
    {
        public const string ResourceName = "FutuRiftSettings";

        [Tooltip("Выключено — используется MockMotionPlatform")]
        public bool enabled;
        public string ip = "127.0.0.1";
        [Min(1)] public int port = 6065;
        [Tooltip("Период отправки команд, мс (в SDK по умолчанию 100)")]
        [Min(10)] public int sendIntervalMs = 100;

        public static FutuRiftSettings Load() => Resources.Load<FutuRiftSettings>(ResourceName);
    }
}
