using LastTrain.Config;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.World
{
    public enum StopQuality
    {
        /// <summary>Голова поезда дальше допуска до знака «СТОП» — двери закрыты, нужен подъезд малым ходом.</summary>
        Short,
        /// <summary>В допуске — обычная посадка.</summary>
        Precise,
        /// <summary>Проскочил знак, но в пределах платформы — посадка медленнее.</summary>
        Overrun,
        /// <summary>Вне зоны станции.</summary>
        OutOfZone
    }

    /// <summary>
    /// Станция на пути: точка остановки головы поезда (знак «СТОП»), допуск и параметры из StationConfig.
    /// Геометрия станции (платформа, колонны, табло) — дочерние объекты.
    /// </summary>
    public sealed class StationController : MonoBehaviour
    {
        [SerializeField] StationConfig config;
        [Tooltip("Расстояние по пути до знака «СТОП» (голова поезда)")]
        [SerializeField] float stopDistance;
        [Tooltip("Зона перед знаком, в которой короткая остановка считается подъездом к станции, м")]
        [SerializeField, Min(5f)] float approachZone = 120f;
        [SerializeField] TextMesh[] nameSigns;
        [Tooltip("Писать название заглавными, как на настоящих вывесках станции")]
        [SerializeField] bool upperCaseSigns;
        [Tooltip("Название в две строки: первый пробел заменяется переносом")]
        [SerializeField] bool signLineBreak;
        [Tooltip("Расстояние от оси пути до края платформы и ширина платформы, м")]
        [SerializeField, Min(0.5f)] float platformEdge = 1.45f;
        [SerializeField, Min(1f)] float platformWidth = 5f;

        public StationConfig Config => config;
        public float StopDistance => stopDistance;
        public float Tolerance => config != null ? config.stopTolerance : 2.5f;
        public float OverrunAllowance => config != null ? config.overrunAllowance : 15f;
        public DoorSide PlatformSide => config != null ? config.platformSide : DoorSide.Right;
        public bool IsFinal => config != null && config.isFinal;
        public string DisplayName => config != null ? config.displayName : name;

        /// <summary>Крайняя точка, дальше которой голова поезда проехать не должна.</summary>
        public float StopLimit => stopDistance + OverrunAllowance;

        public void Configure(StationConfig stationConfig, float distance)
        {
            config = stationConfig;
            stopDistance = distance;
        }

        public float PlatformWidth => platformWidth;

        /// <summary>
        /// Точка на платформе: along — вдоль пути от знака «СТОП» (минус — назад, к хвосту поезда),
        /// fromEdge — от края платформы вглубь. Корень станции стоит на пути в точке знака.
        /// </summary>
        public Vector3 PlatformPoint(float along, float fromEdge)
        {
            var side = PlatformSide == DoorSide.Right ? 1f : -1f;
            return transform.TransformPoint(new Vector3(side * (platformEdge + fromEdge), 0f, along));
        }

        /// <summary>Положение головы поезда относительно знака: минус — не доехал, плюс — проскочил.</summary>
        public float Offset(float headDistance) => headDistance - stopDistance;

        public StopQuality Evaluate(float headDistance)
        {
            var offset = Offset(headDistance);
            if (offset < -approachZone || offset > OverrunAllowance + 0.01f)
                return StopQuality.OutOfZone;
            if (offset < -Tolerance)
                return StopQuality.Short;
            if (offset <= Tolerance)
                return StopQuality.Precise;
            return StopQuality.Overrun;
        }

        void Awake()
        {
            if (config == null || nameSigns == null)
                return;
            foreach (var sign in nameSigns)
            {
                if (sign != null)
                    sign.text = SignText(config.displayName, upperCaseSigns, signLineBreak);
            }
        }

        /// <summary>Текст вывески: заглавные буквы и перенос по первому пробелу — как на плитах станций.</summary>
        public static string SignText(string name, bool upper, bool lineBreak)
        {
            var text = name;
            if (upper)
                text = name.ToUpperInvariant();
            var space = text.IndexOf(' ');
            if (lineBreak && space > 0)
                return text.Substring(0, space) + "\n" + text.Substring(space + 1);
            return text;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(transform.position + Vector3.up, new Vector3(0.3f, 2f, 0.3f));
        }
    }
}
