using System;
using System.Collections.Generic;

namespace RealEstateMod;

public enum ApartmentEventType
{
    PipeBurst,
    PowerOutage,
    Mold,
    PestInfestation,
    BrokenWindow,
    HeatingFailure,
    WaterDamage,
    CloggedDrain,
    BrokenLock,
    ElectricalFault,
    RoofLeak,
    ApplianceBreakdown
}

public class ApartmentEvent
{
    public ApartmentEventType Type { get; set; }
    public float ConditionDrain { get; set; }
    public float PersistentDrainPerDay { get; set; }
    public float RepairCost { get; set; }
    public float FixTimeHours { get; set; }
    public float FixTimeRemaining { get; set; }
    public bool IsBeingRepaired { get; set; }
    public int AssignedJanitorIndex { get; set; } = -1;

    public static ApartmentEvent Create(ApartmentEventType type)
    {
        var evt = new ApartmentEvent { Type = type };

        switch (type)
        {
            case ApartmentEventType.PipeBurst:
                evt.ConditionDrain = 15f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 200f;
                evt.FixTimeHours = 4f;
                break;
            case ApartmentEventType.PowerOutage:
                evt.ConditionDrain = 5f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 80f;
                evt.FixTimeHours = 2f;
                break;
            case ApartmentEventType.Mold:
                evt.ConditionDrain = 2f;
                evt.PersistentDrainPerDay = 2f;
                evt.RepairCost = 300f;
                evt.FixTimeHours = 6f;
                break;
            case ApartmentEventType.PestInfestation:
                evt.ConditionDrain = 10f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 400f;
                evt.FixTimeHours = 8f;
                break;
            case ApartmentEventType.BrokenWindow:
                evt.ConditionDrain = 8f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 100f;
                evt.FixTimeHours = 2f;
                break;
            case ApartmentEventType.HeatingFailure:
                evt.ConditionDrain = 12f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 250f;
                evt.FixTimeHours = 5f;
                break;
            case ApartmentEventType.WaterDamage:
                evt.ConditionDrain = 18f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 500f;
                evt.FixTimeHours = 6f;
                break;
            case ApartmentEventType.CloggedDrain:
                evt.ConditionDrain = 3f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 50f;
                evt.FixTimeHours = 1f;
                break;
            case ApartmentEventType.BrokenLock:
                evt.ConditionDrain = 5f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 150f;
                evt.FixTimeHours = 3f;
                break;
            case ApartmentEventType.ElectricalFault:
                evt.ConditionDrain = 10f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 350f;
                evt.FixTimeHours = 5f;
                break;
            case ApartmentEventType.RoofLeak:
                evt.ConditionDrain = 4f;
                evt.PersistentDrainPerDay = 4f;
                evt.RepairCost = 400f;
                evt.FixTimeHours = 7f;
                break;
            case ApartmentEventType.ApplianceBreakdown:
                evt.ConditionDrain = 7f;
                evt.PersistentDrainPerDay = 0f;
                evt.RepairCost = 200f;
                evt.FixTimeHours = 3f;
                break;
        }

        evt.FixTimeRemaining = 0f;
        evt.IsBeingRepaired = false;

        return evt;
    }
}

public class TenantData
{
    public string NpcFullName { get; set; } = "";
    public float Cleanliness { get; set; }
    public float Reliability { get; set; }
    public float Patience { get; set; }
    public float Happiness { get; set; } = 100f;
    public int DaysLiving { get; set; } = 0;
    public float TotalRentPaid { get; set; } = 0f;
    public int WarningDaysRemaining { get; set; } = -1;
    public bool IsLeaving { get; set; } = false;
}

public class ApartmentData
{
    public string Id { get; set; } = "";
    public string PropertyId { get; set; } = "";
    public int UnitNumber { get; set; }

    private float _condition = 100f;
    public float Condition
    {
        get => _condition;
        set => _condition = Math.Clamp(value, 0f, 100f);
    }

    private int _upgradeLevel = 0;
    public int UpgradeLevel
    {
        get => _upgradeLevel;
        set => _upgradeLevel = Math.Clamp(value, 0, 3);
    }

    public float BaseRent { get; set; }
    public float CurrentRent { get; set; }
    public TenantData? Tenant { get; set; }
    public List<ApartmentEvent> ActiveEvents { get; set; } = new();

    public bool IsOccupied => Tenant != null && !Tenant.IsLeaving;
    public bool IsVacant => Tenant == null;

    public float EffectiveRent
    {
        get
        {
            float conditionMultiplier = Condition > 40f ? 1f : Condition / 80f;
            float upgradeMultiplier = 1f + UpgradeLevel * 0.15f;
            return CurrentRent * conditionMultiplier * upgradeMultiplier;
        }
    }

    public float UpgradeCost
    {
        get
        {
            float monthlyRent = BaseRent * 30f;
            return UpgradeLevel switch
            {
                0 => monthlyRent * 0.15f,
                1 => monthlyRent * 0.25f,
                2 => monthlyRent * 0.40f,
                _ => 0f
            };
        }
    }

    public float HappinessComputed
    {
        get
        {
            // Base happiness: 90% at perfect condition (100%), scales down with condition
            float happiness = 90f;

            // Condition impact: ±0.3 per point from 50% baseline
            happiness += (Condition - 50f) * 0.3f;

            if (BaseRent > 0f)
            {
                // Adjusted baseline accounts for upgrades (upgraded apts justify higher rent)
                float adjustedBase = BaseRent * (1f + UpgradeLevel * 0.15f);
                float overchargePercent = Math.Max(0f, (CurrentRent - adjustedBase) / adjustedBase * 100f);
                float underchargePercent = Math.Max(0f, (adjustedBase - CurrentRent) / adjustedBase * 100f);

                happiness -= (overchargePercent / 10f) * 15f;
                happiness += (underchargePercent / 10f) * 5f;
            }

            // Events no longer affect happiness instantly — handled daily in OnNewDay (-10% per event)

            return Math.Clamp(happiness, 0f, 100f);
        }
    }
}

public class AdCampaignData
{
    public string ApartmentId { get; set; } = "";
    public float Budget { get; set; }
    public int DaysRemaining { get; set; }
    public List<string> ApplicantNpcNames { get; set; } = new();

    public bool IsComplete => DaysRemaining <= 0 && ApplicantNpcNames.Count > 0;
}

public class ApartmentSaveEntry
{
    public string Id { get; set; } = "";
    public string PropertyId { get; set; } = "";
    public int UnitNumber { get; set; }
    public float Condition { get; set; }
    public int UpgradeLevel { get; set; }
    public float CurrentRent { get; set; }
    public TenantSaveEntry? Tenant { get; set; }
    public List<ApartmentEventSaveEntry> ActiveEvents { get; set; } = new();
}

public class TenantSaveEntry
{
    public string NpcFullName { get; set; } = "";
    public float Cleanliness { get; set; }
    public float Reliability { get; set; }
    public float Patience { get; set; }
    public float Happiness { get; set; }
    public int DaysLiving { get; set; }
    public float TotalRentPaid { get; set; }
    public int WarningDaysRemaining { get; set; }
}

public class ApartmentEventSaveEntry
{
    public ApartmentEventType Type { get; set; }
    public float FixTimeRemaining { get; set; }
    public bool IsBeingRepaired { get; set; }
    public int AssignedJanitorIndex { get; set; } = -1;
}

public class AdCampaignSaveEntry
{
    public string ApartmentId { get; set; } = "";
    public float Budget { get; set; }
    public int DaysRemaining { get; set; }
    public List<string> ApplicantNpcNames { get; set; } = new();
}
