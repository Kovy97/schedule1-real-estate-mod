using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using MelonLoader;
using MelonLoader.Utils;
using S1API.Entities;
using S1API.Money;
using UnityEngine;
using Il2CppScheduleOne.UI;
using LoadManager = Il2CppScheduleOne.Persistence.LoadManager;

namespace RealEstateMod;

public class InvestmentManager
{
    private static readonly System.Random Rng = new();
    private static readonly JsonSerializerOptions SaveJsonOptions = new() { WriteIndented = true };
    private static readonly List<PropertyData> EmptyPropertyList = new();

    private static readonly string[] BonusTemplates =
    {
        "<b>{0}</b> had an excellent day! Bonus income: <b>${1}</b>",
        "Business is booming at <b>{0}</b>! Extra <b>${1}</b> earned.",
        "High demand at <b>{0}</b>. Bonus: <b>${1}</b>",
    };

    private static readonly string[] DamageTemplates =
    {
        "<b>{0}</b> needs repairs. Pipes burst — condition dropped to <b>{1}%</b>.",
        "Storm damage at <b>{0}</b>. Condition now <b>{1}%</b>.",
        "Vandalism reported at <b>{0}</b>. Condition: <b>{1}%</b>.",
        "Electrical issues at <b>{0}</b>. Condition dropped to <b>{1}%</b>.",
    };

    // Alle Properties
    public List<PropertyData> Properties { get; private set; } = new();
    private List<PropertyData>? _ownedCache;
    private bool _ownedCacheDirty = true;
    private Dictionary<PropertyRegion, List<PropertyData>>? _propertiesByRegion;
    private bool _regionCacheDirty = true;
    public List<PropertyData> OwnedProperties
    {
        get
        {
            if (_ownedCacheDirty || _ownedCache == null)
            {
                _ownedCache ??= new List<PropertyData>();
                _ownedCache.Clear();
                foreach (var p in Properties)
                    if (p.IsOwned) _ownedCache.Add(p);
                _ownedCacheDirty = false;
            }
            return _ownedCache;
        }
    }
    public void InvalidateOwnedCache()
    {
        _ownedCacheDirty = true;
        _regionCacheDirty = true;
    }

    // Stats
    public float TotalInvested { get; private set; }
    public float TotalIncomeCollected { get; private set; }
    public int TotalOwned => OwnedProperties.Count;

    // Engineer
    public EngineerData Engineer { get; private set; } = new();

    // Tenant system (v3.0)
    public TenantManager TenantManager { get; private set; } = new();

    public Dictionary<string, ValueHistory> ValueHistories { get; private set; } = new();

    // Timing — Events und Condition laufen weiterhin auf Timern
    private float _eventTimer;
    private float _conditionTimer;
    private float _valueTimer;
    private bool _engineerPaidToday;
    private const float EventInterval = 480f;
    private const float ConditionDecay = 600f;
    private const float ValueUpdateInterval = 720f;

    public event Action? OnStateChanged;

    // Online transaction availability
    private bool _onlineTransactionsAvailable = true;
    private float _onlineRetryTimer;
    private const float OnlineRetryInterval = 300f;

    // Tobias Wentworth — dedizierter SMS-Absender
    private NPC? _tobias;
    private bool _tobiasSearched;

    // Per-save-slot save path
    private string? _cachedGameFolderPath;
    private bool _saveDirCreated;

    private string? GetSaveFilePath()
    {
        try
        {
            // Try to get/refresh the game folder path if not set
            if (string.IsNullOrEmpty(_cachedGameFolderPath))
            {
                try { _cachedGameFolderPath = Il2CppScheduleOne.Persistence.LoadManager.Instance?.LoadedGameFolderPath; }
                catch { }
            }

            string? folder = _cachedGameFolderPath;
            if (string.IsNullOrEmpty(folder))
            {
                // NO global fallback — only save in the game's save slot folder
                Melon<RealEstateModMain>.Logger.Warning("[TRM] No save folder path available — skipping save/load.");
                return null;
            }

            string modFolder = Path.Combine(folder, "Modded", "RealEstateMod");
            if (!_saveDirCreated)
            {
                Directory.CreateDirectory(modFolder);
                _saveDirCreated = true;
            }
            return Path.Combine(modFolder, "save.json");
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM] GetSaveFilePath error: {ex.Message}");
            return null; // Don't save to a fallback — return null to skip
        }
    }

    public void Initialize()
    {
        _eventTimer = 0f;
        _conditionTimer = 0f;
        _valueTimer = 0f;
        _engineerPaidToday = false;
        _onlineTransactionsAvailable = true;
        _onlineRetryTimer = 0f;
        _tobias = null;
        _tobiasSearched = false;
        TotalInvested = 0f;
        TotalIncomeCollected = 0f;
        Engineer = new EngineerData();

        try { _cachedGameFolderPath = LoadManager.Instance?.LoadedGameFolderPath; }
        catch { _cachedGameFolderPath = null; }
        _saveDirCreated = false;

        Properties = PropertyCatalog.GetAllProperties();
        Load();

        // v3.0: Initialize TenantManager after Load
        TenantManager.Initialize(this, Properties);

        Melon<RealEstateModMain>.Logger.Msg($"InvestmentManager initialized. {Properties.Count} properties loaded.");
    }

    public void Update(float deltaTime)
    {
        if (OwnedProperties.Count == 0) return;

        // Periodically retry online transactions after fallback to cash
        if (!_onlineTransactionsAvailable)
        {
            _onlineRetryTimer += deltaTime;
            if (_onlineRetryTimer >= OnlineRetryInterval)
            {
                _onlineRetryTimer = 0f;
                _onlineTransactionsAvailable = true;
            }
        }

        // Zufällige Events
        _eventTimer += deltaTime;
        if (_eventTimer >= EventInterval)
        {
            _eventTimer = 0f;
            TriggerRandomEvent();
        }

        // Condition-Verfall
        _conditionTimer += deltaTime;
        if (_conditionTimer >= ConditionDecay)
        {
            _conditionTimer = 0f;
            DecayConditions();
        }

        // Marktwert-Schwankungen
        _valueTimer += deltaTime;
        if (_valueTimer >= ValueUpdateInterval)
        {
            _valueTimer = 0f;
            UpdateMarketValues();
        }

        // v3.0: Update tenant system
        TenantManager.Update(deltaTime);
    }

    // ===================== NEUER TAG (OnDayPass) =====================

    public void OnNewDay()
    {
        if (OwnedProperties.Count > 0)
            CollectIncome();

        // v3.0: Tenant daily processing
        TenantManager.OnNewDay();

        _engineerPaidToday = false;
        if (Engineer.IsHired)
            ProcessEngineer();
    }

    // ===================== KAUFEN / VERKAUFEN =====================

    public bool TryPurchase(PropertyData property)
    {
        if (property.IsOwned) return false;

        float balance = Money.GetOnlineBalance();
        if (balance < property.PurchasePrice) return false;

        if (!PayOrDeposit("Real Estate Purchase", -property.PurchasePrice, $"Investment: {property.Name}"))
            return false;

        property.IsOwned = true;
        property.CurrentValue = property.PurchasePrice;
        property.Condition = 100f;
        TotalInvested += property.PurchasePrice;
        InvalidateOwnedCache();

        SendSMS($"Investment confirmed! You now own <b>{property.Name}</b>.\nExpected daily income: <b>${property.EffectiveDailyIncome:N0}</b>");

        Melon<RealEstateModMain>.Logger.Msg($"Purchased: {property.Name} for ${property.PurchasePrice:N0}");
        OnStateChanged?.Invoke();
        // Save deferred — only when game saves (SaveManager.onSaveStart)

        // v3.0: Initialize apartments if this is an apartment building
        if (property.HasApartments)
            TenantManager.OnPropertyPurchased(property);

        return true;
    }

    public bool TrySell(PropertyData property)
    {
        if (!property.IsOwned) return false;

        float sellPrice = property.CurrentValue * 0.95f;
        sellPrice = (float)(Math.Round(sellPrice / 50) * 50);
        if (sellPrice < 50) sellPrice = 50;

        if (!PayOrDeposit("Real Estate Sale", sellPrice, $"Sale: {property.Name}"))
        {
            Melon<RealEstateModMain>.Logger.Error($"Sale payment failed for: {property.Name}");
            return false;
        }

        // v3.0: Clean up apartments AFTER payment succeeds (prevents data corruption on payment failure)
        if (property.HasApartments)
            TenantManager.OnPropertySold(property);

        property.IsOwned = false;
        property.UpgradeLevel = 0;
        property.Condition = 100f;
        InvalidateOwnedCache();

        SendSMS($"<b>{property.Name}</b> sold for <b>${sellPrice:N0}</b>.\n5% broker fee applied.");

        Melon<RealEstateModMain>.Logger.Msg($"Sold: {property.Name} for ${sellPrice:N0}");
        OnStateChanged?.Invoke();
        // Save deferred — only when game saves (SaveManager.onSaveStart)
        return true;
    }

    // ===================== UPGRADES & REPARATUREN =====================

    public bool TryUpgrade(PropertyData property)
    {
        if (!property.IsOwned || property.UpgradeLevel >= 3) return false;

        float cost = property.UpgradeCost;
        float balance = Money.GetOnlineBalance();
        if (balance < cost) return false;

        if (!PayOrDeposit("Property Upgrade", -cost, $"Upgrade: {property.Name}"))
            return false;

        property.UpgradeLevel++;

        string[] upgradeNames = { "Basic Renovation", "Modern Remodel", "Premium Overhaul" };
        SendSMS(
            $"<b>{property.Name}</b> upgraded!\n" +
            $"<b>{upgradeNames[property.UpgradeLevel - 1]}</b> complete.\n" +
            $"Daily income now: <b>${property.EffectiveDailyIncome:N0}</b> (+{property.UpgradeLevel * 15}%)");

        Melon<RealEstateModMain>.Logger.Msg($"Upgraded: {property.Name} to level {property.UpgradeLevel}");
        OnStateChanged?.Invoke();
        // Save deferred — only when game saves (SaveManager.onSaveStart)
        return true;
    }

    public bool TryRepair(PropertyData property)
    {
        if (!property.IsOwned || property.Condition >= 95f) return false;

        float pointsToRepair = 100f - property.Condition;
        float cost = pointsToRepair * property.RepairCostPerPoint;
        cost = (float)(Math.Round(cost / 50) * 50);
        if (cost < 50) cost = 50;

        float balance = Money.GetOnlineBalance();
        if (balance < cost) return false;

        if (!PayOrDeposit("Property Repair", -cost, $"Repairs: {property.Name}"))
            return false;

        property.Condition = 100f;

        SendSMS($"<b>{property.Name}</b> fully repaired for <b>${cost:N0}</b>.\nCondition restored to 100%.");
        InvalidateOwnedCache();
        OnStateChanged?.Invoke();
        // Save deferred — only when game saves (SaveManager.onSaveStart)
        return true;
    }

    // ===================== INCOME (OnDayPass) =====================

    private void CollectIncome()
    {
        float totalIncome = 0f;
        int count = 0;

        foreach (var prop in OwnedProperties)
        {
            // v3.0: Skip apartment buildings — rent comes via TenantManager
            if (prop.HasApartments) continue;

            float income = prop.EffectiveDailyIncome;

            float variance = (float)(Rng.NextDouble() * 0.4 - 0.2);
            income *= (1f + variance);
            income = (float)(Math.Round(income / 10) * 10);

            if (income > 0)
            {
                totalIncome += income;
                count++;
            }
        }

        if (totalIncome > 0)
        {
            if (PayOrDeposit("Rental Income", totalIncome, $"Daily income from {count} properties"))
            {
                TotalIncomeCollected += totalIncome;
                Notify($"Rental income collected: <b>${totalIncome:N0}</b>\nFrom {count} properties");
            }
        }
    }

    // ===================== EVENTS =====================

    public void TriggerRandomEvent()
    {
        var owned = OwnedProperties;
        if (owned.Count == 0) return;

        var target = owned[Rng.Next(owned.Count)];

        // v3.0: Skip apartment buildings — TenantManager has its own events
        if (target.HasApartments) return;

        int roll = Rng.Next(100);

        if (roll < 25)
        {
            float bonus = target.DailyIncome * (float)(0.5 + Rng.NextDouble() * 1.0);
            bonus = (float)(Math.Round(bonus / 50) * 50);
            if (bonus < 50) bonus = 50;

            if (PayOrDeposit("Bonus Income", bonus, $"Bonus: {target.Name}"))
            {
                TotalIncomeCollected += bonus;
                SendSMS(string.Format(BonusTemplates[Rng.Next(BonusTemplates.Length)], target.Name, bonus.ToString("N0")));
            }
        }
        else if (roll < 45)
        {
            float damage = 5f + (float)(Rng.NextDouble() * 10);
            target.Condition -= damage;
            SendSMS(string.Format(DamageTemplates[Rng.Next(DamageTemplates.Length)], target.Name, target.Condition.ToString("N0")));
        }
        else if (roll < 55)
        {
            float increase = target.CurrentValue * (float)(0.03 + Rng.NextDouble() * 0.07);
            target.CurrentValue = Mathf.Min(target.CurrentValue + increase, target.PurchasePrice * 1.5f);
            SendSMS($"Property values rising! <b>{target.Name}</b> is now worth <b>${target.CurrentValue:N0}</b>.");
        }
        else if (roll < 65)
        {
            float decrease = target.CurrentValue * (float)(0.02 + Rng.NextDouble() * 0.05);
            target.CurrentValue = Mathf.Max(target.CurrentValue - decrease, target.PurchasePrice * 0.6f);
            SendSMS($"Market dip in {target.RegionLabel}. <b>{target.Name}</b> value dropped to <b>${target.CurrentValue:N0}</b>.");
        }
        else
        {
            return;
        }

        OnStateChanged?.Invoke();
        // Save deferred — only when game saves (SaveManager.onSaveStart)
    }

    // ===================== CONDITION & VALUE =====================

    public void DecayConditions()
    {
        foreach (var prop in OwnedProperties)
        {
            // v3.0: Skip apartment buildings — apartment condition managed separately
            if (prop.HasApartments) continue;

            float decay = 0.5f + (float)(Rng.NextDouble() * 1.5);
            if (prop.Type == PropertyType.Industrial) decay *= 1.5f;
            if (prop.Type == PropertyType.Residential) decay *= 0.7f;
            prop.Condition -= decay;
        }

        PropertyData? worstProp = null;
        foreach (var p in OwnedProperties)
        {
            if (p.Condition <= 40f && (worstProp == null || p.Condition < worstProp.Condition))
                worstProp = p;
        }
        if (worstProp != null)
            SendSMS($"<b>{worstProp.Name}</b> is in poor condition (<b>{worstProp.Condition:N0}%</b>). Repairs recommended!");

        OnStateChanged?.Invoke();
    }

    private void UpdateMarketValues()
    {
        foreach (var prop in OwnedProperties)
        {
            float change = (float)(Rng.NextDouble() * 0.06 - 0.03);
            prop.CurrentValue *= (1f + change);
            prop.CurrentValue = Mathf.Clamp(prop.CurrentValue, prop.PurchasePrice * 0.6f, prop.PurchasePrice * 1.5f);

            if (!ValueHistories.TryGetValue(prop.Id, out var history))
            {
                history = new ValueHistory();
                ValueHistories[prop.Id] = history;
            }
            history.Add(prop.CurrentValue);
        }

        OnStateChanged?.Invoke();
    }

    // ===================== ENGINEER =====================

    private void ProcessEngineer()
    {
        var eng = Engineer;
        if (_engineerPaidToday) return;

        // v3.0: Use Janitor data if available (backward compat)
        var janitor = TenantManager.Janitor;
        if (janitor.IsHired)
        {
            // Janitor handles both old-style and apartment repairs
            // Salary is paid by TenantManager.OnNewDay, not here
            // But still do auto-repairs for non-apartment properties
            _engineerPaidToday = true;
            int jRepaired = 0;
            float jTotalCost = 0f;
            foreach (var prop in OwnedProperties)
            {
                if (prop.HasApartments) continue;
                if (prop.Condition >= janitor.RepairThreshold) continue;
                float pointsToRepair = 100f - prop.Condition;
                float cost = pointsToRepair * prop.RepairCostPerPoint;
                cost = (float)(Math.Round(cost / 50) * 50);
                if (cost < 50) cost = 50;
                if (janitor.Budget >= cost)
                {
                    janitor.Budget -= cost;
                    janitor.TotalRepairSpent += cost;
                    janitor.AddExperience(1);
                    prop.Condition = 100f;
                    jTotalCost += cost;
                    jRepaired++;
                }
            }
            if (jRepaired > 0 && janitor.NotificationsEnabled)
                SendSMS(jRepaired == 1
                    ? $"Janitor repaired <b>1 property</b> for <b>${jTotalCost:N0}</b>. Budget: <b>${janitor.Budget:N0}</b>"
                    : $"Janitor repaired <b>{jRepaired} properties</b> for <b>${jTotalCost:N0}</b>. Budget: <b>${janitor.Budget:N0}</b>");
            OnStateChanged?.Invoke();
            return;
        }

        float bankBalance = Money.GetOnlineBalance();
        if (bankBalance < eng.DailySalary)
        {
            if (eng.NotificationsEnabled)
                SendSMS($"Engineer can't be paid! Need <b>${eng.DailySalary:N0}</b>, bank balance: <b>${bankBalance:N0}</b>.");
            OnStateChanged?.Invoke();
            return;
        }

        if (!PayOrDeposit("Engineer Salary", -eng.DailySalary, "Daily wage: Property Engineer"))
        {
            if (eng.NotificationsEnabled)
                SendSMS("Engineer salary payment failed!");
            OnStateChanged?.Invoke();
            return;
        }

        eng.TotalSalaryPaid += eng.DailySalary;
        _engineerPaidToday = true;

        int repaired = 0;
        float totalCost = 0f;

        foreach (var prop in OwnedProperties)
        {
            if (prop.Condition >= eng.RepairThreshold) continue;

            float pointsToRepair = 100f - prop.Condition;
            float cost = pointsToRepair * prop.RepairCostPerPoint;
            cost = (float)(Math.Round(cost / 50) * 50);
            if (cost < 50) cost = 50;

            if (eng.Budget >= cost)
            {
                eng.Budget -= cost;
                eng.TotalRepairSpent += cost;
                eng.TotalRepairsDone++;
                prop.Condition = 100f;
                totalCost += cost;
                repaired++;
            }
            else
            {
                if (eng.NotificationsEnabled)
                    SendSMS($"Couldn't repair <b>{prop.Name}</b> — maintenance budget too low (need ${cost:N0}, have ${eng.Budget:N0}).");
                break;
            }
        }

        if (repaired > 0 && eng.NotificationsEnabled)
        {
            SendSMS(repaired == 1
                ? $"Repaired <b>1 property</b> for <b>${totalCost:N0}</b>.\nMaintenance budget: <b>${eng.Budget:N0}</b>"
                : $"Repaired <b>{repaired} properties</b> for <b>${totalCost:N0}</b> total.\nMaintenance budget: <b>${eng.Budget:N0}</b>");
        }

        if (eng.Budget <= eng.LowBudgetThreshold && eng.Budget > 0 && eng.NotificationsEnabled)
            SendSMS($"Maintenance budget running low: <b>${eng.Budget:N0}</b> remaining.\nTop up via the Real Estate app.");

        OnStateChanged?.Invoke();
        // Save deferred — only when game saves (SaveManager.onSaveStart)
    }

    public bool TryHireEngineer()
    {
        if (TenantManager.HiredJanitorCount >= JanitorData.MaxJanitors) return false;

        var jan = new JanitorData
        {
            Name = JanitorData.PickRandomName(TenantManager.Janitors),
            IsHired = true
        };
        TenantManager.Janitors.Add(jan);
        SendSMS($"<b>{jan.DisplayName}</b> hired as janitor! Set a maintenance budget to enable repairs.");
        OnStateChanged?.Invoke();
        return true;
    }

    public bool TryFireJanitor(int index)
    {
        if (index < 0 || index >= TenantManager.Janitors.Count) return false;
        var jan = TenantManager.Janitors[index];
        if (!jan.IsHired) return false;

        if (jan.Budget > 0)
        {
            float refund = jan.Budget;
            if (PayOrDeposit("Janitor Budget Refund", refund, $"{jan.DisplayName} budget returned"))
            {
                SendSMS($"<b>{jan.DisplayName}</b> dismissed. <b>${refund:N0}</b> budget refunded.");
            }
        }
        else
        {
            SendSMS($"<b>{jan.DisplayName}</b> dismissed.");
        }

        // Cancel/reassign in-flight events before removing
        TenantManager.OnJanitorFired(index);
        TenantManager.Janitors.RemoveAt(index);
        // Fix indices on remaining in-flight events
        TenantManager.ReindexJanitorAssignments(index);
        OnStateChanged?.Invoke();
        return true;
    }

    public bool TryTopUpBudget(float amount, int janitorIndex = 0)
    {
        var jan = TenantManager.GetJanitor(janitorIndex);
        if (jan == null || !jan.IsHired || amount <= 0) return false;
        if (Money.GetOnlineBalance() < amount) return false;
        if (!PayOrDeposit("Janitor Budget", -amount, $"{jan.DisplayName} budget")) return false;
        jan.Budget += amount;
        OnStateChanged?.Invoke();
        return true;
    }

    public bool TryWithdrawBudget(float amount, int janitorIndex = 0)
    {
        var jan = TenantManager.GetJanitor(janitorIndex);
        if (jan == null || !jan.IsHired || amount <= 0) return false;
        if (jan.Budget < amount) return false;
        if (!PayOrDeposit("Janitor Budget Withdrawal", amount, $"{jan.DisplayName} withdrawal")) return false;
        jan.Budget -= amount;
        OnStateChanged?.Invoke();
        return true;
    }

    // Keep old method name for backward compat
    public bool TryFireEngineer() => TenantManager.Janitors.Count > 0 && TryFireJanitor(0);

    // ===================== HELPERS =====================

    public bool PayOrDeposit(string label, float amount, string desc)
    {
        if (_onlineTransactionsAvailable)
        {
            try
            {
                Money.CreateOnlineTransaction(label, amount, 1f, desc);
                return true;
            }
            catch (Exception ex)
            {
                Melon<RealEstateModMain>.Logger.Warning($"Online transaction failed, switching to cash: {ex.Message}");
                _onlineTransactionsAvailable = false;
            }
        }

        try
        {
            Money.ChangeCashBalance(amount, true, false);
            return true;
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Error($"Payment failed completely for: {label} — {ex.Message}");
            return false;
        }
    }

    /// <summary>Push-Notification oben links (für Income).</summary>
    public void Notify(string message, float duration = 5f)
    {
        try
        {
            NotificationsManager.Instance?.SendNotification("T.R.M — Real Estate", message, null, duration, true);
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM] Push notification failed: {ex.Message}");
        }
    }

    /// <summary>SMS von Tobias Wentworth (Realtor Assistant).</summary>
    public void SendSMS(string message)
    {
        try
        {
            if (_tobias == null && !_tobiasSearched)
                FindTobias();
            if (_tobias != null && !_tobias.IsDead && !_tobias.IsKnockedOut)
                _tobias.SendTextMessage(message);
            else
                Notify(message); // Fallback auf Push wenn Tobias nicht verfügbar
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM] SMS failed, using push fallback: {ex.Message}");
            _tobias = null;
            _tobiasSearched = false;
            try { Notify(message); } catch { }
        }
    }

    private void FindTobias()
    {
        _tobiasSearched = true;
        try
        {
            var allNpcs = NPC.All;
            if (allNpcs == null) return;
            foreach (var n in allNpcs)
            {
                try
                {
                    if (n.FullName == "Tobias Wentworth")
                    {
                        _tobias = n;
                        Melon<RealEstateModMain>.Logger.Msg("[TRM] Found Tobias Wentworth as SMS sender");
                        return;
                    }
                }
                catch { continue; }
            }
            Melon<RealEstateModMain>.Logger.Warning("[TRM] Tobias Wentworth not found in NPC.All, using push notifications as fallback");
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM] FindTobias failed: {ex.Message}");
        }
    }

    public List<PropertyData> GetPropertiesByRegion(PropertyRegion region)
    {
        if (_regionCacheDirty || _propertiesByRegion == null)
        {
            _propertiesByRegion = new Dictionary<PropertyRegion, List<PropertyData>>();
            foreach (var prop in Properties)
            {
                if (!_propertiesByRegion.TryGetValue(prop.Region, out var list))
                {
                    list = new List<PropertyData>();
                    _propertiesByRegion[prop.Region] = list;
                }
                list.Add(prop);
            }
            _regionCacheDirty = false;
        }
        return _propertiesByRegion.TryGetValue(region, out var result) ? result : EmptyPropertyList;
    }

    public float GetTotalPortfolioValue()
    {
        float total = 0f;
        foreach (var p in OwnedProperties)
            total += p.CurrentValue;
        return total;
    }

    public float GetTotalDailyIncome()
    {
        float total = 0f;
        foreach (var p in OwnedProperties)
            total += p.EffectiveDailyIncome;
        return total;
    }

    // ===================== SAVE / LOAD =====================

    public void Save()
    {
        try
        {
            string? path = GetSaveFilePath();
            if (path == null)
            {
                Melon<RealEstateModMain>.Logger.Warning("Save skipped — no save file path available.");
                return;
            }

            var data = new RealEstateSaveData
            {
                TotalInvested = TotalInvested,
                TotalIncomeCollected = TotalIncomeCollected,
                Engineer = new EngineerSaveData
                {
                    IsHired = Engineer.IsHired,
                    Budget = Engineer.Budget,
                    RepairThreshold = Engineer.RepairThreshold,
                    LowBudgetThreshold = Engineer.LowBudgetThreshold,
                    NotificationsEnabled = Engineer.NotificationsEnabled,
                    TotalSalaryPaid = Engineer.TotalSalaryPaid,
                    TotalRepairSpent = Engineer.TotalRepairSpent,
                    TotalRepairsDone = Engineer.TotalRepairsDone,
                }
            };

            // v4.0: Save tenant data with multi-janitor
            data.SaveVersion = 4;
            var (apartments, campaigns, janitor, janitors) = TenantManager.GetSaveData();
            data.Janitor = janitor; // backward compat
            data.Janitors = janitors;
            data.Apartments = apartments;
            data.Campaigns = campaigns;

            foreach (var prop in Properties)
            {
                data.Properties.Add(new PropertySaveEntry
                {
                    Id = prop.Id,
                    IsOwned = prop.IsOwned,
                    UpgradeLevel = prop.UpgradeLevel,
                    Condition = prop.Condition,
                    CurrentValue = prop.CurrentValue
                });
            }

            // Save value histories for sparklines
            data.ValueHistories = new Dictionary<string, List<float>>();
            foreach (var kvp in ValueHistories)
                if (kvp.Value.HasData)
                    data.ValueHistories[kvp.Key] = kvp.Value.ToSaveData();

            var json = JsonSerializer.Serialize(data, SaveJsonOptions);

            // Atomic write: temp file → rename
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, true);
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Warning($"Failed to save: {ex.Message}");
        }
    }

    private void Load()
    {
        try
        {
            string? path = GetSaveFilePath();
            if (path == null || !File.Exists(path)) return;

            var json = File.ReadAllText(path);
            var data = JsonSerializer.Deserialize<RealEstateSaveData>(json);
            if (data == null) return;

            TotalInvested = data.TotalInvested;
            TotalIncomeCollected = data.TotalIncomeCollected;

            var propById = new Dictionary<string, PropertyData>(Properties.Count);
            foreach (var p in Properties)
                propById[p.Id] = p;

            foreach (var entry in data.Properties)
            {
                if (!propById.TryGetValue(entry.Id, out var prop)) continue;
                prop.IsOwned = entry.IsOwned;
                prop.UpgradeLevel = entry.UpgradeLevel;
                prop.Condition = entry.Condition;
                prop.CurrentValue = entry.CurrentValue;
            }

            // Restore value histories for sparklines
            if (data.ValueHistories != null)
            {
                foreach (var kvp in data.ValueHistories)
                {
                    if (!ValueHistories.ContainsKey(kvp.Key))
                        ValueHistories[kvp.Key] = new ValueHistory();
                    ValueHistories[kvp.Key].LoadFrom(kvp.Value);
                }
            }

            if (data.Engineer != null)
            {
                Engineer.IsHired = data.Engineer.IsHired;
                Engineer.Budget = data.Engineer.Budget;
                Engineer.RepairThreshold = data.Engineer.RepairThreshold;
                Engineer.LowBudgetThreshold = data.Engineer.LowBudgetThreshold;
                Engineer.NotificationsEnabled = data.Engineer.NotificationsEnabled;
                Engineer.TotalSalaryPaid = data.Engineer.TotalSalaryPaid;
                Engineer.TotalRepairSpent = data.Engineer.TotalRepairSpent;
                Engineer.TotalRepairsDone = data.Engineer.TotalRepairsDone;
            }

            // v3.0: Load tenant data (with migration)
            if (data.SaveVersion >= 3)
            {
                TenantManager.LoadSaveData(data.Apartments, data.Campaigns, data.Janitor, Properties, data.Janitors);
            }
            else
            {
                // Migration: Convert Engineer → Janitor
                var janitor = new JanitorData();
                if (data.Engineer != null && data.Engineer.IsHired)
                {
                    janitor.IsHired = true;
                    janitor.Budget = data.Engineer.Budget;
                    janitor.RepairThreshold = data.Engineer.RepairThreshold;
                    janitor.LowBudgetThreshold = data.Engineer.LowBudgetThreshold;
                    janitor.NotificationsEnabled = data.Engineer.NotificationsEnabled;
                    janitor.TotalSalaryPaid = data.Engineer.TotalSalaryPaid;
                    janitor.TotalRepairSpent = data.Engineer.TotalRepairSpent;
                    janitor.TotalRepairsDone = data.Engineer.TotalRepairsDone;
                    // Set experience from total repairs for auto-leveling
                    janitor.Experience = data.Engineer.TotalRepairsDone;
                    janitor.CheckLevelUp();
                    Melon<RealEstateModMain>.Logger.Msg($"[TRM] Migrated Engineer → Janitor Level {janitor.Level}");
                }
                if (janitor.IsHired)
                {
                    if (string.IsNullOrEmpty(janitor.Name))
                        janitor.Name = JanitorData.PickRandomName(TenantManager.Janitors);
                    TenantManager.Janitors.Add(janitor);
                }
                // Initialize empty apartments for owned residential properties
                TenantManager.Initialize(this, Properties);
                Melon<RealEstateModMain>.Logger.Msg("[TRM] Save migrated from v1/v2 → v3");
            }

            InvalidateOwnedCache();
            Melon<RealEstateModMain>.Logger.Msg($"Save data loaded. {OwnedProperties.Count} owned properties restored.");
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Warning($"Failed to load save: {ex.Message}");
        }
    }
}

public class RealEstateSaveData
{
    public int SaveVersion { get; set; }
    public List<PropertySaveEntry> Properties { get; set; } = new();
    public float TotalInvested { get; set; }
    public float TotalIncomeCollected { get; set; }
    public EngineerSaveData? Engineer { get; set; }
    // v3.0
    public JanitorSaveData? Janitor { get; set; }
    public List<JanitorSaveData>? Janitors { get; set; } // v4.0 multi-janitor
    public List<ApartmentSaveEntry>? Apartments { get; set; }
    public List<AdCampaignSaveEntry>? Campaigns { get; set; }
    public Dictionary<string, List<float>>? ValueHistories { get; set; }
}

public class PropertySaveEntry
{
    public string Id { get; set; } = "";
    public bool IsOwned { get; set; }
    public int UpgradeLevel { get; set; }
    public float Condition { get; set; }
    public float CurrentValue { get; set; }
}
