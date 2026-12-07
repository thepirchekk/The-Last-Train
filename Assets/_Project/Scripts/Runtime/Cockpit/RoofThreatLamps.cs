using LastTrain.Config;
using LastTrain.Monsters;
using UnityEngine;

namespace LastTrain.Cockpit
{
    /// <summary>
    /// Лампы «КРЫША» (GDD, раздел 17): где на крыше слышны шаги — хвост, середина, у кабины.
    /// При пробитии лампа над кабиной часто мигает.
    /// </summary>
    public sealed class RoofThreatLamps : MonoBehaviour
    {
        [SerializeField] IndicatorLamp tailLamp;
        [SerializeField] IndicatorLamp middleLamp;
        [SerializeField] IndicatorLamp cabLamp;

        void Update()
        {
            bool tail = false, middle = false, cab = false, breach = false;
            foreach (var monster in MonsterController.Active)
            {
                if (monster.Kind != MonsterKind.Crawler || !monster.OnRoof)
                    continue;
                breach |= monster.IsBreaching;
                if (monster.RoofProgress < 0.34f)
                    tail = true;
                else if (monster.RoofProgress < 0.75f)
                    middle = true;
                else
                    cab = true;
            }

            Set(tailLamp, tail ? LampMode.On : LampMode.Off);
            Set(middleLamp, middle ? LampMode.On : LampMode.Off);
            var cabMode = LampMode.Off;
            if (breach)
                cabMode = LampMode.Blink;
            else if (cab)
                cabMode = LampMode.On;
            Set(cabLamp, cabMode);
        }

        static void Set(IndicatorLamp lamp, LampMode mode)
        {
            if (lamp != null && lamp.enabled)
                lamp.SetMode(mode);
        }
    }
}
