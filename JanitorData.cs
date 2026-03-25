using System;
using System.Collections.Generic;
using MelonLoader;

namespace RealEstateMod;

public class JanitorData
{
    private static readonly float[] Salaries = { 100f, 200f, 350f, 550f, 800f };
    private static readonly float[] Cooldowns = { 8f, 6f, 4f, 3f, 2f };
    private static readonly float[] SpeedMultipliers = { 1.0f, 1.2f, 1.5f, 1.8f, 2.0f };
    private static readonly string[] Titles = { "Apprentice", "Handyman", "Technician", "Expert", "Master" };
    private static readonly float[] XpThresholds = { 10f, 25f, 50f, 100f, -1f };

    public static readonly string[] JanitorNames =
    {
        "Henry", "Carlos", "Viktor", "Bruno", "Felix", "Oscar", "Ivan", "Marco", "Leon", "Hugo",
        "Anton", "Ravi", "Yusuf", "Boris", "Dante", "Elias", "Franz", "Goran", "Hector", "Jasper",
        "Kenji", "Lars", "Milan", "Niko", "Otto", "Pavel", "Quinn", "Rico", "Sven", "Tomas",
        "Ugo", "Vito", "Waldo", "Xavier", "Yuri", "Zeke", "Aldo", "Benno", "Cyrus", "Diego",
        "Enrique", "Fabio", "Gunther", "Hans", "Igor", "Jules", "Klaus", "Lenny", "Manuel", "Norbert",
        "Olaf", "Pedro", "Ralf", "Sergio", "Theo", "Ulrich", "Vasil", "Werner", "Xander", "Yannis",
        "Zoran", "Archie", "Buster", "Clyde", "Dexter", "Eddie", "Floyd", "Gus", "Harvey", "Irwin",
        "Jack", "Kirk", "Lloyd", "Murray", "Ned", "Otis", "Percy", "Reggie", "Stan", "Tucker",
        "Vernon", "Walt", "Angus", "Bart", "Chester", "Dwight", "Earl", "Frank", "Gil", "Hank",
        "Ike", "Jasper", "Kurt", "Lester", "Merle", "Noel", "Orville", "Phil", "Roy", "Silas"
    };

    public static int MaxJanitors => 5;

    public string Name { get; set; } = "";
    public bool IsHired { get; set; }

    private int _level = 1;
    public int Level
    {
        get => _level;
        set => _level = Math.Clamp(value, 1, 5);
    }

    public int Experience { get; set; }
    public float Budget { get; set; }

    private float _repairThreshold = 60f;
    public float RepairThreshold
    {
        get => _repairThreshold;
        set => _repairThreshold = Math.Clamp(value, 0f, 100f);
    }

    public float LowBudgetThreshold { get; set; } = 500f;
    public bool NotificationsEnabled { get; set; } = true;
    public float CooldownRemaining { get; set; }

    // Stats
    public float TotalSalaryPaid { get; set; }
    public float TotalRepairSpent { get; set; }
    public int TotalRepairsDone { get; set; }

    // Computed properties
    public float DailySalary => Salaries[Level - 1];
    public float CooldownHours => Cooldowns[Level - 1];
    public float RepairSpeedMultiplier => SpeedMultipliers[Level - 1];
    public string Title => Titles[Level - 1];

    public float XpForNextLevel => XpThresholds[Level - 1];
    public float XpProgress => IsMaxLevel ? 1f : Math.Clamp(Experience / XpForNextLevel, 0f, 1f);
    public bool IsOnCooldown => CooldownRemaining > 0;
    public bool IsActivelyRepairing { get; set; }
    public bool IsMaxLevel => Level >= 5;

    public string DisplayName => string.IsNullOrEmpty(Name) ? $"Janitor" : Name;

    public void CheckLevelUp()
    {
        while (!IsMaxLevel && Experience >= XpForNextLevel)
        {
            Level++;
            Melon<RealEstateModMain>.Logger.Msg($"[TRM] Janitor {DisplayName} leveled up to {Level} — {Title}!");
        }
    }

    public void AddExperience(int amount)
    {
        Experience += amount;
        TotalRepairsDone += amount;
        CheckLevelUp();
    }

    public void StartCooldown()
    {
        CooldownRemaining = CooldownHours * 3600f;
    }

    public void UpdateCooldown(float deltaTime)
    {
        if (CooldownRemaining > 0)
            CooldownRemaining -= deltaTime * RepairSpeedMultiplier;
    }

    /// <summary>Pick a random unused name from the names list.</summary>
    public static string PickRandomName(List<JanitorData> existing)
    {
        var rng = new Random();
        var usedNames = new HashSet<string>();
        foreach (var j in existing)
            if (!string.IsNullOrEmpty(j.Name)) usedNames.Add(j.Name);

        // Shuffle and pick first unused
        for (int attempt = 0; attempt < 200; attempt++)
        {
            var name = JanitorNames[rng.Next(JanitorNames.Length)];
            if (!usedNames.Contains(name)) return name;
        }
        return $"Janitor #{existing.Count + 1}";
    }
}

public class JanitorSaveData
{
    public string Name { get; set; } = "";
    public bool IsHired { get; set; }
    public int Level { get; set; } = 1;
    public int Experience { get; set; }
    public float Budget { get; set; }
    public float RepairThreshold { get; set; } = 60f;
    public float LowBudgetThreshold { get; set; } = 500f;
    public bool NotificationsEnabled { get; set; } = true;
    public float TotalSalaryPaid { get; set; }
    public float TotalRepairSpent { get; set; }
    public int TotalRepairsDone { get; set; }
    public float CooldownRemaining { get; set; }

    public static JanitorSaveData FromRuntime(JanitorData data)
    {
        return new JanitorSaveData
        {
            Name = data.Name,
            IsHired = data.IsHired,
            Level = data.Level,
            Experience = data.Experience,
            Budget = data.Budget,
            RepairThreshold = data.RepairThreshold,
            LowBudgetThreshold = data.LowBudgetThreshold,
            NotificationsEnabled = data.NotificationsEnabled,
            TotalSalaryPaid = data.TotalSalaryPaid,
            TotalRepairSpent = data.TotalRepairSpent,
            TotalRepairsDone = data.TotalRepairsDone,
            CooldownRemaining = data.CooldownRemaining
        };
    }

    public JanitorData ToRuntime()
    {
        return new JanitorData
        {
            Name = Name,
            IsHired = IsHired,
            Level = Level,
            Experience = Experience,
            Budget = Budget,
            RepairThreshold = RepairThreshold,
            LowBudgetThreshold = LowBudgetThreshold,
            NotificationsEnabled = NotificationsEnabled,
            TotalSalaryPaid = TotalSalaryPaid,
            TotalRepairSpent = TotalRepairSpent,
            TotalRepairsDone = TotalRepairsDone,
            CooldownRemaining = CooldownRemaining
        };
    }
}
