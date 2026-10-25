namespace LastTrain.Monsters
{
    /// <summary>Состояния ИИ монстров (GDD, раздел 12.1).</summary>
    public enum MonsterState
    {
        Inactive,
        // Ползун
        Spawn,
        Stalk,
        Leap,
        RoofCrawl,
        Breach,
        Shocked,
        // Громила (Фаза 10)
        Idle,
        Charge,
        Stunned,
        Retreat,
        Ram,
        Destroyed
    }
}
