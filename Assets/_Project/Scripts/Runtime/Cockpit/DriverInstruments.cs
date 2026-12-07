using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Главный прибор машиниста (GDD, раздел 17): скорость, ступень рукоятки и прочность поезда.
    /// После разрушения TrainHull гасит текст и шкалу сам.
    /// </summary>
    public sealed class DriverInstruments : MonoBehaviour
    {
        [SerializeField] TextMesh speedLabel;
        [SerializeField] TextMesh notchLabel;
        [SerializeField] BarGauge hullGauge;
        [SerializeField] TextMesh hullLabel;
        [SerializeField] TrainController train;
        [SerializeField] TrainHull hull;
        [SerializeField] Color tractionColor = new Color(0.45f, 1f, 0.45f);
        [SerializeField] Color coastColor = new Color(0.85f, 0.85f, 0.8f);
        [SerializeField] Color brakeColor = new Color(1f, 0.6f, 0.2f);
        [SerializeField] Color emergencyColor = new Color(1f, 0.2f, 0.15f);
        [SerializeField, Min(0.05f)] float refreshInterval = 0.1f;

        float _nextRefresh;
        int _shownSpeed = -1;
        int _shownNotch = int.MinValue;
        int _shownHull = -1;

        void Awake()
        {
            if (train == null)
                train = GetComponentInParent<TrainController>();
            if (hull == null)
                hull = GetComponentInParent<TrainHull>();
        }

        void Update()
        {
            if (train == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + refreshInterval;
            if (hull != null && hull.IsDestroyed)
                return;

            // Текст меняется только при смене значения: TextMesh пересобирает меш на каждое присваивание.
            var speed = Mathf.RoundToInt(train.SpeedKmh);
            if (speedLabel != null && speed != _shownSpeed)
            {
                _shownSpeed = speed;
                speedLabel.text = speed.ToString();
            }

            var notch = train.Notch;
            if (notchLabel != null && notch != _shownNotch)
            {
                _shownNotch = notch;
                notchLabel.text = NotchText(notch);
                if (notch == ThrottleNotch.Emergency)
                    notchLabel.color = emergencyColor;
                else if (notch > ThrottleNotch.Neutral)
                    notchLabel.color = tractionColor;
                else if (notch < ThrottleNotch.Neutral)
                    notchLabel.color = brakeColor;
                else
                    notchLabel.color = coastColor;
            }

            if (hull != null && hull.Health != null)
            {
                var fraction = hull.Health.Fraction;
                if (hullGauge != null)
                    hullGauge.SetFraction(fraction);
                var percent = Mathf.CeilToInt(fraction * 100f);
                if (hullLabel != null && percent != _shownHull)
                {
                    _shownHull = percent;
                    hullLabel.text = $"ПРОЧНОСТЬ {percent}%";
                }
            }
        }

        public static string NotchText(int notch)
        {
            if (notch == ThrottleNotch.Emergency)
                return "ЭКСТРЕННОЕ";
            if (notch > ThrottleNotch.Neutral)
                return "ТЯГА " + notch;
            if (notch < ThrottleNotch.Neutral)
                return "ТОРМОЗ " + -notch;
            return "ВЫБЕГ";
        }
    }
}
