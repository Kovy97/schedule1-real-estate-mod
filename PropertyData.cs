using System;

namespace RealEstateMod;

public enum PropertyType
{
    Residential,    // Wohnhäuser
    Retail,         // Läden
    Gastro,         // Restaurants & Bars
    Commercial,     // Gewerbe (Supermarket, Hardware)
    Industrial,     // Warehouses
    Premium         // Casino, Dealership, Hospital
}

public enum PropertyRegion
{
    Docks,
    Downtown,
    Suburbia,
    Northtown,
    Uptown,
    Westville
}

public class PropertyData
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public PropertyType Type { get; set; }
    public PropertyRegion Region { get; set; }
    public float PurchasePrice { get; set; }
    public float CurrentValue { get; set; }
    public float DailyIncome { get; set; }
    public bool IsOwned { get; set; }

    private float _condition = 100f;
    public float Condition
    {
        get => _condition;
        set => _condition = Math.Clamp(value, 0f, 100f);
    }

    private int _upgradeLevel;
    public int UpgradeLevel
    {
        get => _upgradeLevel;
        set => _upgradeLevel = Math.Clamp(value, 0, 3);
    }

    private int _apartmentCount;
    public int ApartmentCount
    {
        get => _apartmentCount;
        set => _apartmentCount = Math.Clamp(value, 0, 6);
    }

    public bool HasApartments => ApartmentCount > 0;

    public float IncomeMultiplier => 1f + (UpgradeLevel * 0.15f); // +15% pro Upgrade

    public string TypeLabel => Type switch
    {
        PropertyType.Residential => "Residential",
        PropertyType.Retail => "Retail",
        PropertyType.Gastro => "Restaurant/Bar",
        PropertyType.Commercial => "Commercial",
        PropertyType.Industrial => "Industrial",
        PropertyType.Premium => "Premium",
        _ => "Unknown"
    };

    public string RegionLabel => Region switch
    {
        PropertyRegion.Docks => "Docks",
        PropertyRegion.Downtown => "Downtown",
        PropertyRegion.Suburbia => "Suburbia",
        PropertyRegion.Northtown => "Northtown",
        PropertyRegion.Uptown => "Uptown",
        PropertyRegion.Westville => "Westville",
        _ => "Unknown"
    };

    // Effektives Tageseinkommen (Condition + Upgrades)
    // Über 40%: voller Income | Bei 40%: halbiert | Bei 0%: kein Income
    public float EffectiveDailyIncome
    {
        get
        {
            // Apartment buildings don't generate passive income — rent comes via TenantManager
            if (HasApartments) return 0f;

            float conditionFactor;
            if (Condition > 40f)
                conditionFactor = 1f;
            else if (Condition <= 0f)
                conditionFactor = 0f;
            else
                conditionFactor = Condition / 80f;
            return DailyIncome * IncomeMultiplier * conditionFactor;
        }
    }

    // Upgrade-Kosten
    public float UpgradeCost => UpgradeLevel switch
    {
        0 => PurchasePrice * 0.15f,
        1 => PurchasePrice * 0.25f,
        2 => PurchasePrice * 0.40f,
        _ => 0f
    };

    // Reparatur-Kosten (pro Punkt)
    public float RepairCostPerPoint => PurchasePrice * 0.001f;
}
