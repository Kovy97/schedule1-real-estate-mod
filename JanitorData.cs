using System;

namespace RealEstateMod;

/// <summary>
/// Hyland Property Services (HPS) — external repair company.
/// Manual mode: player clicks "Call HPS" per repair, pays from bank.
/// Automated mode: HPS auto-dispatches from a dedicated budget.
/// </summary>
public class RepairServiceData
{
    /// <summary>If true, HPS auto-repairs based on threshold/budget. If false, player dispatches manually.</summary>
    public bool IsAutomated { get; set; }

    /// <summary>Dedicated HPS budget for automated repairs (player tops up via app).</summary>
    public float Budget { get; set; }

    /// <summary>Auto-repair properties when condition drops below this % (automated mode only).</summary>
    private float _repairThreshold = 60f;
    public float RepairThreshold
    {
        get => _repairThreshold;
        set => _repairThreshold = Math.Clamp(value, 0f, 100f);
    }

    /// <summary>If true (and automated), apartment events are also auto-dispatched from budget.</summary>
    public bool AutoRepairApartmentEvents { get; set; }

    /// <summary>Warn player when budget drops below this amount.</summary>
    public float LowBudgetThreshold { get; set; } = 500f;

    /// <summary>Send SMS notifications for repairs.</summary>
    public bool NotificationsEnabled { get; set; } = true;

    // Stats
    public float TotalSpent { get; set; }
    public int TotalRepairsDone { get; set; }
}

public class RepairServiceSaveData
{
    public bool IsAutomated { get; set; }
    public float Budget { get; set; }
    public float RepairThreshold { get; set; } = 60f;
    public bool AutoRepairApartmentEvents { get; set; }
    public float LowBudgetThreshold { get; set; } = 500f;
    public bool NotificationsEnabled { get; set; } = true;
    public float TotalSpent { get; set; }
    public int TotalRepairsDone { get; set; }

    public static RepairServiceSaveData FromRuntime(RepairServiceData data)
    {
        return new RepairServiceSaveData
        {
            IsAutomated = data.IsAutomated,
            Budget = data.Budget,
            RepairThreshold = data.RepairThreshold,
            AutoRepairApartmentEvents = data.AutoRepairApartmentEvents,
            LowBudgetThreshold = data.LowBudgetThreshold,
            NotificationsEnabled = data.NotificationsEnabled,
            TotalSpent = data.TotalSpent,
            TotalRepairsDone = data.TotalRepairsDone
        };
    }

    public RepairServiceData ToRuntime()
    {
        return new RepairServiceData
        {
            IsAutomated = IsAutomated,
            Budget = Budget,
            RepairThreshold = RepairThreshold,
            AutoRepairApartmentEvents = AutoRepairApartmentEvents,
            LowBudgetThreshold = LowBudgetThreshold,
            NotificationsEnabled = NotificationsEnabled,
            TotalSpent = TotalSpent,
            TotalRepairsDone = TotalRepairsDone
        };
    }
}

// ── Legacy save data kept for migration ──

[Obsolete("Use RepairServiceData instead. Kept for save migration.")]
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
}
