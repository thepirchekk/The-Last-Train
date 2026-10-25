using UnityEngine;

namespace LastTrain.Config
{
    /// <summary>
    /// Инструменты кабины вместо оружия (GDD, раздел 10): электроразряд против Ползуна и гудок против Громилы.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Train/Config/Tools", fileName = "ToolsConfig")]
    public sealed class ToolsConfig : ScriptableObject
    {
        [Header("Разряд")]
        [Min(1)] public int shockCharges = 3;
        [Tooltip("Восстановление одного заряда, с")]
        [Min(0.1f)] public float shockRechargeTime = 15f;
        [Tooltip("Перезарядка между нажатиями, с")]
        [Min(0f)] public float shockCooldown = 3f;
        [Tooltip("Отключение тяги после разряда, с")]
        [Min(0f)] public float shockTractionCut = 1.5f;

        [Header("Гудок")]
        [Min(1f)] public float hornAirCapacity = 100f;
        [Tooltip("Расход воздуха в секунду удержания")]
        [Min(0f)] public float hornAirDrainPerSecond = 20f;
        [Tooltip("Медленное восстановление воздуха в секунду")]
        [Min(0f)] public float hornAirRegenPerSecond = 4f;
        [Tooltip("Дальность действия гудка на Громилу, м")]
        [Min(1f)] public float hornRange = 60f;
        [Tooltip("Время удержания для оглушения вплотную и на краю дальности, с")]
        [Min(0f)] public float hornStunHoldNear = 0.8f;
        [Min(0f)] public float hornStunHoldFar = 1.5f;
        [Tooltip("Сколько Громила остаётся неопасным после оглушения, с")]
        [Min(0f)] public float bruteStunDuration = 6f;
        [Tooltip("Шанс привлечь Ползуна за одно нажатие гудка")]
        [Range(0f, 1f)] public float crawlerAttractChance = 0.25f;

        [Header("Станция")]
        public bool stationRefillsTools = true;
    }
}
