using System;

namespace RealEstateMod;

[Obsolete("Use JanitorData instead. Kept for save migration.")]
public class EngineerData
{
    public bool IsHired { get; set; }
    public float DailySalary { get; set; } = 500f;
    public float Budget { get; set; }
    public float RepairThreshold { get; set; } = 60f;
    public float LowBudgetThreshold { get; set; } = 500f;
    public bool NotificationsEnabled { get; set; } = true;

    // Stats
    public float TotalSalaryPaid { get; set; }
    public float TotalRepairSpent { get; set; }
    public int TotalRepairsDone { get; set; }
}

[Obsolete("Use JanitorData instead. Kept for save migration.")]
public class EngineerSaveData
{
    public bool IsHired { get; set; }
    public float Budget { get; set; }
    public float RepairThreshold { get; set; } = 60f;
    public float LowBudgetThreshold { get; set; } = 500f;
    public bool NotificationsEnabled { get; set; } = true;
    public float TotalSalaryPaid { get; set; }
    public float TotalRepairSpent { get; set; }
    public int TotalRepairsDone { get; set; }
}
