using System;
using System.Collections.Generic;
using UnityEngine;

// Money, earnings and customer satisfaction.
public class Economy : MonoBehaviour
{
    public static Economy Instance { get; private set; }

    [Header("Money")]
    [SerializeField] private float startingMoney = 0f;
    [Tooltip("Earnings per second is the average over this many seconds.")]
    [SerializeField] private float earningsWindow = 60f;

    [Header("Selling: value multipliers")]
    [SerializeField] private float goldenMultiplier = 5f;
    [Tooltip("Reduced toys have a small defect and are worth a little less.")]
    [SerializeField] private float reducedMultiplier = 0.75f;
    [Tooltip("Damaged toys (parts missing) cost you money: negative = you pay.")]
    [SerializeField] private float damagedToyMultiplier = -0.5f;
    [Tooltip("A box that got damaged on the conveyor is worth a little less.")]
    [SerializeField] private float damagedBoxMultiplier = 0.85f;

    [Header("Customer satisfaction")]
    [SerializeField] private int startLevel = 1;
    [SerializeField] private float startMeter = 50f;
    [Tooltip("Meter value after going up a level.")]
    [SerializeField] private float meterAfterLevelUp = 0f;
    [Tooltip("Meter value after going down a level.")]
    [SerializeField] private float meterAfterLevelDown = 75f;
    [Tooltip("Lowest level. At this level the meter just stops at 0.")]
    [SerializeField] private int minLevel = 1;
    [Tooltip("Each level above 1 adds this much to what a box earns (0.05 = +5% per level).")]
    [SerializeField] private float earningsPerLevel = 0.05f;
    [SerializeField] private float goodToySatisfaction = 1f;
    [SerializeField] private float goldenToySatisfaction = 3f;
    [Tooltip("A reduced toy that wasn't stamped 'reduced' by a scanner.")]
    [SerializeField] private float unmarkedReducedSatisfaction = -2f;
    [SerializeField] private float damagedToySatisfaction = -5f;
    [SerializeField] private float damagedBoxSatisfaction = -5f;
    [Tooltip("Shipping an empty box.")]
    [SerializeField] private float emptyBoxSatisfaction = -20f;

    public float Money { get; private set; }
    public float TotalEarned { get; private set; }
    public float EarningsPerSecond { get; private set; }
    public int SatisfactionLevel { get; private set; }
    public float SatisfactionMeter { get; private set; }
    public float LevelMultiplier => Mathf.Max(0.1f, 1f + earningsPerLevel * (SatisfactionLevel - 1));

    public event Action Changed;
    public event Action<int, int> LevelChanged;   // old level, new level
    public event Action<float> Sold;              // a cup was sold for this much (can be negative)

    // ---------- Stats for the end screen ----------
    // The score is TotalEarned: all the money ever made by selling. The best score is saved between games.
    public float Score => TotalEarned;
    public static float HighScore => PlayerPrefs.GetFloat("HighScore", 0f);
    public int CupsSold { get; private set; }
    public int GoodSold { get; private set; }      // normal and golden toys
    public int GoldenSold { get; private set; }
    public int ReducedSold { get; private set; }
    public int DamagedSold { get; private set; }   // a damaged toy, or a cup damaged on the belt
    public int EmptySold { get; private set; }
    public int BestLevel { get; private set; }
    public float PlayTime => Time.time - startTime;

    // Saves the score if it beats the best one; true if it did
    public bool SaveHighScore()
    {
        if (Score <= HighScore) return false;
        PlayerPrefs.SetFloat("HighScore", Score);
        PlayerPrefs.Save();
        return true;
    }

    private readonly Queue<(float time, float amount)> recentSales = new Queue<(float, float)>();
    private float startTime;

    void Awake()
    {
        Instance = this;
        Money = startingMoney;
        SatisfactionLevel = startLevel;
        SatisfactionMeter = startMeter;
        BestLevel = SatisfactionLevel;
        startTime = Time.time;
    }

    void Update()
    {
        // Rolling average of what was earned recently
        float now = Time.time;
        while (recentSales.Count > 0 && now - recentSales.Peek().time > earningsWindow) recentSales.Dequeue();

        float sum = 0f;
        foreach (var sale in recentSales) sum += sale.amount;
        // Averaged over the last minute (or since the game started, if that's shorter)
        float window = Mathf.Clamp(now - startTime, 1f, earningsWindow);
        EarningsPerSecond = sum / window;
    }

    // ---------- Money ----------

    public bool CanAfford(float cost) => Money >= cost;

    public bool TrySpend(float cost)
    {
        if (cost > Money) return false;
        Money -= cost;
        Changed?.Invoke();
        return true;
    }

    public void AddMoney(float amount)
    {
        Money += amount;
        Changed?.Invoke();
    }

    // Money from selling counts towards the total and earnings per second
    private void Earn(float amount)
    {
        Money += amount;
        TotalEarned += amount;
        recentSales.Enqueue((Time.time, amount));
        Changed?.Invoke();
    }

    // ---------- Selling ----------

    // What a box sells for, and how it changes customer satisfaction
    public void Evaluate(Box box, out float money, out float satisfaction)
    {
        money = 0f;
        satisfaction = 0f;
        if (box == null) return;
        if (box.ContentsToy == null)
        {
            satisfaction = emptyBoxSatisfaction;   // customers really don't like getting an empty box
            return;
        }

        float value = box.ContentsToy.value * FactoryChute.HatValueMultiplier();   // with the Hat value upgrade
        switch (box.ContentsQuality)
        {
            case ToyQuality.Golden:
                money = value * goldenMultiplier;
                satisfaction = goldenToySatisfaction;
                break;
            case ToyQuality.Reduced:
                money = value * reducedMultiplier;
                satisfaction = box.Stamp == BoxStamp.Reduced ? 0f : unmarkedReducedSatisfaction;
                break;
            case ToyQuality.Damaged:
                money = value * damagedToyMultiplier;
                satisfaction = damagedToySatisfaction;
                break;
            default:
                money = value;
                satisfaction = goodToySatisfaction;
                break;
        }

        if (box.IsDamaged)
        {
            if (money > 0f) money *= damagedBoxMultiplier;
            satisfaction = Mathf.Min(satisfaction, 0f) + damagedBoxSatisfaction;
        }

        if (money > 0f) money *= LevelMultiplier;
        money = Mathf.Round(money * 100f) / 100f;
    }

    // Sells a box (called by a shipping point). Returns the money it made.
    public float Sell(Box box)
    {
        Evaluate(box, out float money, out float satisfaction);
        if (box != null && box.ContentsToy != null) Earn(money);
        ChangeSatisfaction(satisfaction);
        Count(box);
        Sold?.Invoke(money);
        return money;
    }

    private void Count(Box box)
    {
        CupsSold++;
        if (box == null || box.ContentsToy == null) EmptySold++;
        else if (box.IsDamaged || box.ContentsQuality == ToyQuality.Damaged) DamagedSold++;
        else if (box.ContentsQuality == ToyQuality.Reduced) ReducedSold++;
        else
        {
            GoodSold++;
            if (box.ContentsQuality == ToyQuality.Golden) GoldenSold++;
        }
    }

    // ---------- Customer satisfaction ----------

    public void ChangeSatisfaction(float amount)
    {
        if (amount == 0f) return;
        int oldLevel = SatisfactionLevel;
        SatisfactionMeter += amount;

        while (SatisfactionMeter >= 100f)
        {
            SatisfactionLevel++;
            SatisfactionMeter = meterAfterLevelUp + (SatisfactionMeter - 100f);
        }

        while (SatisfactionMeter < 0f)
        {
            if (SatisfactionLevel <= minLevel)
            {
                SatisfactionMeter = 0f;
                break;
            }
            SatisfactionLevel--;
            SatisfactionMeter = meterAfterLevelDown + SatisfactionMeter;
        }

        BestLevel = Mathf.Max(BestLevel, SatisfactionLevel);
        if (SatisfactionLevel != oldLevel) LevelChanged?.Invoke(oldLevel, SatisfactionLevel);
        Changed?.Invoke();
    }
}
