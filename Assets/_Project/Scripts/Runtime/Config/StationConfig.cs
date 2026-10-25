using UnityEngine;

namespace LastTrain.Config
{
    /// <summary>
    /// Станция маршрута (GDD, раздел 9). Станции собираются из трёх модулей отделки.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Train/Config/Station", fileName = "StationConfig")]
    public sealed class StationConfig : ScriptableObject
    {
        [Header("Описание")]
        public string displayName = "Станция";
        [Tooltip("Порядковый номер на линии, 1 — «Бульвар Рокоссовского»")]
        [Min(1)] public int order = 1;
        [Tooltip("Финал: двери открываются, пассажиры выходят, поездка заканчивается")]
        public bool isFinal;

        [Header("Оформление")]
        [Range(0, 2)] public int moduleVariant;
        public Color accentColor = Color.white;

        [Header("Платформа и остановка")]
        [Tooltip("С какой стороны по ходу поезда платформа (двери открываются на эту сторону)")]
        public LastTrain.Train.DoorSide platformSide = LastTrain.Train.DoorSide.Right;
        [Min(10f)] public float platformLength = 100f;
        [Tooltip("На сколько метров можно проскочить знак «СТОП» и всё ещё открыть двери (посадка медленнее)")]
        [Min(0f)] public float overrunAllowance = 15f;
        [Tooltip("Допуск остановки: на сколько метров можно не доехать или проскочить точку")]
        [Min(0.1f)] public float stopTolerance = 2.5f;

        [Header("Пассажиры")]
        [Min(0)] public int passengerCount = 4;
        [Tooltip("Время посадки всех пассажиров, с")]
        [Min(0f)] public float boardingTime = 10f;
        [Tooltip("Множитель времени посадки, если поезд встал вне допуска и подъехал малым ходом")]
        [Min(1f)] public float lateBoardingMultiplier = 1.5f;

        [Header("Пополнение")]
        public bool restoresTools = true;

        [Header("Информатор")]
        [Tooltip("«Станция …» — на подъезде к этой станции")]
        public AudioClip arrivalAnnouncement;
        [Tooltip("«Осторожно, двери закрываются. Следующая станция …» — перед отправлением с этой станции")]
        public AudioClip departureAnnouncement;
    }
}
