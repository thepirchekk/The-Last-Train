using LastTrain.Config;
using LastTrain.Monsters;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Лампа «ПУТИ» (GDD, раздел 17): Громила на путях впереди и расстояние до него.
    /// Горит, когда он в зоне видимости прибора, и мигает, когда пора гудеть или тормозить.
    /// </summary>
    public sealed class TrackThreatDisplay : MonoBehaviour
    {
        [SerializeField] IndicatorLamp lamp;
        [SerializeField] TextMesh label;
        [Tooltip("Дальность прибора, м")]
        [SerializeField, Min(1f)] float range = 250f;
        [Tooltip("Ближе этого лампа мигает")]
        [SerializeField, Min(1f)] float dangerDistance = 70f;
        [SerializeField] TrainHull hull;
        [SerializeField, Min(0.05f)] float refreshInterval = 0.1f;

        float _nextRefresh;
        int _shownDistance = int.MinValue;

        /// <summary>Расстояние до ближайшего Громилы впереди, м; PositiveInfinity — путь свободен.</summary>
        public float NearestDistance { get; private set; } = float.PositiveInfinity;

        void Awake()
        {
            if (hull == null)
                hull = GetComponentInParent<TrainHull>();
        }

        void Update()
        {
            if (Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + refreshInterval;
            if (hull != null && hull.IsDestroyed)
                return;

            NearestDistance = float.PositiveInfinity;
            foreach (var monster in MonsterController.Active)
            {
                if (monster.Kind != MonsterKind.Brute || monster.State is MonsterState.Inactive or MonsterState.Destroyed or MonsterState.Retreat)
                    continue;
                var gap = monster.GapToTrainNose;
                if (gap >= 0f && gap < NearestDistance)
                    NearestDistance = gap;
            }

            var visible = NearestDistance <= range;
            if (lamp != null && lamp.enabled)
            {
                var mode = LampMode.Off;
                if (visible)
                {
                    mode = LampMode.On;
                    if (NearestDistance <= dangerDistance)
                        mode = LampMode.Blink;
                }
                if (lamp.Mode != mode)
                    lamp.SetMode(mode);
            }

            var shown = visible ? Mathf.RoundToInt(NearestDistance) : -1;
            if (label != null && shown != _shownDistance)
            {
                _shownDistance = shown;
                label.text = visible ? $"ПУТИ {shown} м" : "ПУТИ —";
            }
        }
    }
}
