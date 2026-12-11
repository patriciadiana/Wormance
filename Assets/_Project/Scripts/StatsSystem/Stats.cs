using System;

public enum StatsType {Sleep,Hunger,Love,Happiness}


public class Stats{
    public readonly StatsMediator mediator;
    readonly BaseStats baseStats;
    private int sleep;
    private int hunger;
    private int love;
    private int happiness;

    public event Action<StatsType, int> OnModifyRequested;

    public int Sleep => GetModifiedValue(StatsType.Sleep, sleep);
    public int Hunger => GetModifiedValue(StatsType.Hunger, hunger);
    public int Love => GetModifiedValue(StatsType.Love, love);
    public int Happiness => GetModifiedValue(StatsType.Happiness, happiness);

    public Stats(StatsMediator mediator,BaseStats baseStats)
    {
        this.mediator=mediator;
        this.baseStats=baseStats;
        sleep = ClampStat(baseStats.sleep);
        hunger = ClampStat(baseStats.hunger);
        love = ClampStat(baseStats.love);
        happiness = ClampStat(baseStats.happiness);
    }

    public void Modify(StatsType statType, int amount)
    {
        switch (statType)
        {
            case StatsType.Sleep:
                sleep = ClampStat(sleep + amount);
                break;
            case StatsType.Hunger:
                hunger = ClampStat(hunger + amount);
                break;
            case StatsType.Love:
                love = ClampStat(love + amount);
                break;
            case StatsType.Happiness:
                happiness = ClampStat(happiness + amount);
                break;
            default:
                return;
        }

        if (amount != 0)
        {
            OnModifyRequested?.Invoke(statType, amount);
        }
    }

    public void SetRawStats(int sleepValue, int hungerValue, int loveValue, int happinessValue)
    {
        sleep = ClampStat(sleepValue);
        hunger = ClampStat(hungerValue);
        love = ClampStat(loveValue);
        happiness = ClampStat(happinessValue);
    }

    private static int ClampStat(int value) => System.Math.Clamp(value, 0, 100);

    private int GetModifiedValue(StatsType statType, int value)
    {
        var query = new Query(statType, value);
        mediator.PerformQuery(this, query);
        return ClampStat(query.val);
    }

    public override string ToString() => $"Sleep: {Sleep}, Hunger: {Hunger}, Love: {Love}, Happiness: {Happiness}";
}