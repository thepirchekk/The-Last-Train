using System.Text;
using LastTrain.Config;
using LastTrain.Monsters;
using LastTrain.Tools;
using LastTrain.Train;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>Правый экран пульта: заряды разряда, воздух гудка, состояние дверей и что происходит на крыше.</summary>
    public sealed class CabStatusScreen : MonoBehaviour
    {
        [SerializeField] TextMesh label;
        [SerializeField] ShockSystem shock;
        [SerializeField] HornSystem horn;
        [SerializeField] TrainDoors doors;
        [SerializeField, Min(0.05f)] float refreshInterval = 0.15f;

        float _nextRefresh;
        readonly StringBuilder _text = new();

        public string Text => label != null ? label.text : null;

        void Update()
        {
            if (label == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + refreshInterval;

            _text.Clear();
            if (shock != null)
            {
                _text.Append("РАЗРЯД  ").Append(shock.Charges).Append('/').Append(shock.MaxCharges);
                if (shock.OnCooldown)
                    _text.Append("  ЗАРЯДКА");
                _text.AppendLine();
            }
            if (horn != null)
                _text.Append("ВОЗДУХ  ").Append(Mathf.RoundToInt(horn.AirFraction * 100f)).Append('%').AppendLine();
            if (doors != null)
                _text.Append("ДВЕРИ  Л: ").Append(DoorText(doors.GetState(DoorSide.Left)))
                    .Append("  П: ").Append(DoorText(doors.GetState(DoorSide.Right))).AppendLine();
            _text.Append("КРЫША  ").Append(RoofText());
            label.text = _text.ToString();
        }

        public static string DoorText(DoorState state) => state switch
        {
            DoorState.Open => "откр.",
            DoorState.Closed => "закр.",
            _ => "движ."
        };

        static string RoofText()
        {
            var worst = -1f;
            var breach = false;
            foreach (var monster in MonsterController.Active)
            {
                if (monster.Kind != MonsterKind.Crawler || !monster.OnRoof)
                    continue;
                breach |= monster.IsBreaching;
                worst = Mathf.Max(worst, monster.RoofProgress);
            }
            if (breach)
                return "ПРОБОЙ!";
            if (worst < 0f)
                return "чисто";
            return worst < 0.34f ? "ХВОСТ" : worst < 0.75f ? "СЕРЕДИНА" : "У КАБИНЫ";
        }
    }
}
