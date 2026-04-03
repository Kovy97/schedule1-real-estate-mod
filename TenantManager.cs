using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using S1API.Entities;
using Il2CppScheduleOne.NPCs;

namespace RealEstateMod;

/// <summary>
/// Core tenant management system for T.R.M v3.0 "Tenant Update".
/// Handles apartments, ad campaigns, tenant lifecycle, events, janitor dispatch,
/// daily rent collection, and SMS notifications.
/// </summary>
public class TenantManager
{
    // ===================== FIELDS =====================

    private static readonly Random Rng = new();
    private InvestmentManager _manager = null!;

    /// <summary>All apartments grouped by property ID.</summary>
    public Dictionary<string, List<ApartmentData>> ApartmentsByProperty { get; private set; } = new();

    /// <summary>Active ad campaigns searching for tenants.</summary>
    public List<AdCampaignData> ActiveCampaigns { get; private set; } = new();

    /// <summary>Hyland Property Services repair service data.</summary>
    public RepairServiceData RepairService { get; set; } = new();

    // Timers (seconds)
    private float _eventTimer;
    private float _happinessTimer;
    private float _campaignTimer;
    private const float EventInterval = 1800f;
    private const float HappinessInterval = 300f;
    private const float CampaignInterval = 60f;

    /// <summary>Fires whenever tenant state changes, so UI can refresh.</summary>
    public event Action? OnStateChanged;

    // ===================== INITIALIZATION =====================

    /// <summary>
    /// Initialize the tenant manager with a reference to InvestmentManager and the property list.
    /// Called once after InvestmentManager.Initialize().
    /// </summary>
    public void Initialize(InvestmentManager manager, List<PropertyData> properties)
    {
        _manager = manager;
        _eventTimer = 0f;
        _happinessTimer = 0f;
        _campaignTimer = 0f;

        Melon<RealEstateModMain>.Logger.Msg("[TRM:Tenants] Initializing TenantManager...");

        int initialized = 0;
        foreach (var property in properties)
        {
            if (!property.HasApartments || !property.IsOwned)
                continue;

            if (ApartmentsByProperty.ContainsKey(property.Id))
            {
                Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Apartments already loaded for {property.Name}, skipping.");
                continue;
            }

            InitializeApartments(property);
            initialized++;
        }

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Initialized apartments for {initialized} properties. " +
                                            $"Total apartment buildings tracked: {ApartmentsByProperty.Count}");
    }

    /// <summary>
    /// Create apartment units for a property based on its ApartmentCount.
    /// </summary>
    private void InitializeApartments(PropertyData property)
    {
        var apartments = new List<ApartmentData>(property.ApartmentCount);

        for (int i = 0; i < property.ApartmentCount; i++)
        {
            var apt = new ApartmentData
            {
                Id = $"{property.Id}_unit_{i}",
                PropertyId = property.Id,
                UnitNumber = i + 1,
                BaseRent = CalculateBaseRent(property),
                CurrentRent = CalculateBaseRent(property),
                Condition = 100f,
                UpgradeLevel = 0
            };
            apartments.Add(apt);
        }

        ApartmentsByProperty[property.Id] = apartments;

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Created {apartments.Count} unit(s) for '{property.Name}' " +
                                            $"(BaseRent: ${CalculateBaseRent(property):N0}/day per unit)");
    }

    // ===================== PROPERTY LIFECYCLE =====================

    /// <summary>
    /// Called when the player purchases a property. Initializes apartments if applicable.
    /// </summary>
    public void OnPropertyPurchased(PropertyData property)
    {
        if (property.HasApartments)
        {
            if (!ApartmentsByProperty.ContainsKey(property.Id))
            {
                InitializeApartments(property);
                Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Property purchased with apartments: {property.Name}");
            }
            else
            {
                Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] OnPropertyPurchased called but apartments already exist for {property.Name}");
            }
        }

        OnStateChanged?.Invoke();
    }

    /// <summary>
    /// Called when the player sells a property. Removes apartments and related campaigns.
    /// </summary>
    public void OnPropertySold(PropertyData property)
    {
        if (property.HasApartments)
        {
            if (ApartmentsByProperty.Remove(property.Id))
            {
                Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Removed apartments for sold property: {property.Name}");
            }

            // Remove any active campaigns for apartments belonging to this property
            int removedCampaigns = ActiveCampaigns.RemoveAll(c => c.ApartmentId.StartsWith(property.Id + "_unit_"));
            if (removedCampaigns > 0)
            {
                Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Removed {removedCampaigns} campaigns for sold property: {property.Name}");
            }
        }

        OnStateChanged?.Invoke();
    }

    /// <summary>
    /// Get apartments for a specific property, or null if none exist.
    /// </summary>
    public List<ApartmentData>? GetApartments(string propertyId)
    {
        return ApartmentsByProperty.TryGetValue(propertyId, out var list) ? list : null;
    }

    // ===================== AD CAMPAIGNS =====================

    /// <summary>
    /// Start an ad campaign to find tenants for a vacant apartment.
    /// Budget range: $100 - $1000. Higher budget = faster results + more applicants.
    /// </summary>
    public bool TryStartCampaign(ApartmentData apt, float budget)
    {
        // Validate: apartment must be vacant
        if (!apt.IsVacant)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Cannot start campaign — Unit #{apt.UnitNumber} is occupied.");
            return false;
        }

        // Validate: no existing campaign for this apartment
        if (ActiveCampaigns.Any(c => c.ApartmentId == apt.Id))
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Campaign already active for Unit #{apt.UnitNumber}.");
            return false;
        }

        // Validate: budget range
        if (budget < 100f || budget > 1000f)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Invalid campaign budget: ${budget:N0} (must be $100-$1000).");
            return false;
        }

        // Pay the campaign cost
        if (!_manager.PayOrDeposit("Ad Campaign", -budget, "Tenant search"))
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Payment failed for ad campaign (${budget:N0}).");
            return false;
        }

        // Create campaign — completes instantly, applicants generated immediately
        var campaign = new AdCampaignData
        {
            ApartmentId = apt.Id,
            Budget = budget,
            DaysRemaining = 0
        };

        ActiveCampaigns.Add(campaign);

        // Generate applicants immediately (GenerateApplicants sends its own SMS)
        GenerateApplicants(campaign);
        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Ad campaign completed instantly — Unit #{apt.UnitNumber}, " +
                                            $"Budget: ${budget:N0}, Applicants: {campaign.ApplicantNpcNames.Count}");

        OnStateChanged?.Invoke();
        // Save deferred to game save events
        return true;
    }

    /// <summary>
    /// Process all active campaigns. Called from OnNewDay.
    /// Decrements days and generates applicants when campaigns complete.
    /// </summary>
    private void ProcessCampaigns()
    {
        if (ActiveCampaigns.Count == 0) return;

        var completedCampaigns = new List<AdCampaignData>();

        foreach (var campaign in ActiveCampaigns)
        {
            if (campaign.DaysRemaining > 0)
            {
                campaign.DaysRemaining--;
                Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Campaign for {campaign.ApartmentId}: {campaign.DaysRemaining} days remaining.");
            }

            // Generate applicants when timer hits zero and no applicants yet
            if (campaign.DaysRemaining <= 0 && campaign.ApplicantNpcNames.Count == 0)
            {
                completedCampaigns.Add(campaign);
            }
        }

        foreach (var campaign in completedCampaigns)
        {
            GenerateApplicants(campaign);
        }
    }

    /// <summary>
    /// Generate NPC applicants for a completed ad campaign.
    /// Selects random eligible NPCs (not dead, not knocked out, not already tenants).
    /// </summary>
    private void GenerateApplicants(AdCampaignData campaign)
    {
        try
        {
            // Find the apartment this campaign is for
            ApartmentData? apt = null;
            foreach (var kvp in ApartmentsByProperty)
            {
                apt = kvp.Value.FirstOrDefault(a => a.Id == campaign.ApartmentId);
                if (apt != null) break;
            }

            if (apt == null)
            {
                Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Cannot find apartment for campaign: {campaign.ApartmentId}");
                return;
            }

            // Collect all current tenant names to exclude them
            var existingTenantNames = new HashSet<string>();
            foreach (var apartments in ApartmentsByProperty.Values)
            {
                foreach (var a in apartments)
                {
                    if (a.Tenant != null && !string.IsNullOrEmpty(a.Tenant.NpcFullName))
                        existingTenantNames.Add(a.Tenant.NpcFullName);
                }
            }

            // Also exclude NPCs already listed as applicants in other active campaigns
            foreach (var c in ActiveCampaigns)
            {
                if (c == campaign) continue;
                foreach (var name in c.ApplicantNpcNames)
                    existingTenantNames.Add(name);
            }

            // Get all eligible NPCs from the game's registry (includes vanilla + mod NPCs)
            var registry = NPCManager.NPCRegistry;
            if (registry == null || registry.Count == 0)
            {
                Melon<RealEstateModMain>.Logger.Warning("[TRM:Tenants] NPCManager.NPCRegistry is null or empty — cannot generate applicants.");
                return;
            }

            var eligibleNames = new List<string>();
            foreach (var gameNpc in registry)
            {
                try
                {
                    if (gameNpc == null) continue;
                    string name = gameNpc.fullName;
                    if (string.IsNullOrEmpty(name)) continue;
                    if (existingTenantNames.Contains(name)) continue;
                    eligibleNames.Add(name);
                }
                catch (Exception ex)
                {
                    Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Error checking NPC eligibility: {ex.Message}");
                }
            }

            Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Found {eligibleNames.Count} eligible NPCs from registry ({registry.Count} total).");

            if (eligibleNames.Count == 0)
            {
                Melon<RealEstateModMain>.Logger.Warning("[TRM:Tenants] No eligible NPCs found for campaign applicants.");
                return;
            }

            // Determine applicant count based on budget
            int minApplicants, maxApplicants;
            if (campaign.Budget >= 500f)
            {
                minApplicants = 3;
                maxApplicants = 4;
            }
            else
            {
                minApplicants = 2;
                maxApplicants = 3;
            }

            int count = Rng.Next(minApplicants, maxApplicants + 1);
            count = Math.Min(count, eligibleNames.Count);

            // Shuffle and pick
            var shuffled = eligibleNames.OrderBy(_ => Rng.Next()).Take(count).ToList();

            foreach (var name in shuffled)
            {
                campaign.ApplicantNpcNames.Add(name);
            }

            int actualCount = campaign.ApplicantNpcNames.Count;
            _manager.SendSMS($"Your ad campaign found {actualCount} applicants for Unit #{apt.UnitNumber}!");
            Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Generated {actualCount} applicants for Unit #{apt.UnitNumber}: " +
                                                $"[{string.Join(", ", campaign.ApplicantNpcNames)}]");

            OnStateChanged?.Invoke();
        }
        catch (Exception ex)
        {
            Melon<RealEstateModMain>.Logger.Error($"[TRM:Tenants] GenerateApplicants failed: {ex}");
        }
    }

    // ===================== TENANT MANAGEMENT =====================

    /// <summary>
    /// Accept a tenant applicant into a vacant apartment.
    /// Generates randomized tenant stats and removes the campaign.
    /// </summary>
    public bool TryAcceptTenant(ApartmentData apt, string npcName)
    {
        // Validate: apartment must be vacant
        if (!apt.IsVacant)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Cannot accept tenant — Unit #{apt.UnitNumber} is not vacant.");
            return false;
        }

        // Validate: NPC is not already a tenant in another apartment
        foreach (var apartments in ApartmentsByProperty.Values)
        {
            foreach (var a in apartments)
            {
                if (a.Tenant != null && a.Tenant.NpcFullName == npcName)
                {
                    Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Cannot accept — {npcName} is already a tenant in Unit #{a.UnitNumber}.");
                    return false;
                }
            }
        }

        // Remove the campaign for this apartment
        int removed = ActiveCampaigns.RemoveAll(c => c.ApartmentId == apt.Id);
        if (removed > 0)
        {
            Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Removed {removed} campaign(s) for Unit #{apt.UnitNumber}.");
        }

        // Remove this NPC from all other campaigns' applicant lists
        foreach (var c in ActiveCampaigns)
        {
            c.ApplicantNpcNames.Remove(npcName);
        }

        // Create tenant with randomized stats
        var tenant = new TenantData
        {
            NpcFullName = npcName,
            Cleanliness = 20 + Rng.Next(81),   // Range: 20-100
            Reliability = 50 + Rng.Next(51),    // Range: 50-100
            Patience = 30 + Rng.Next(71),       // Range: 30-100
            Happiness = 100f
        };

        apt.Tenant = tenant;

        _manager.SendSMS($"{npcName} moved into Unit #{apt.UnitNumber}!");
        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Tenant accepted — {npcName} → Unit #{apt.UnitNumber} " +
                                            $"(Clean:{tenant.Cleanliness}, Rel:{tenant.Reliability}, Pat:{tenant.Patience})");

        OnStateChanged?.Invoke();
        // Save deferred to game save events
        return true;
    }

    /// <summary>
    /// Evict a tenant. Free of charge — landlord's prerogative.
    /// </summary>
    public bool TryEvictTenant(ApartmentData apt)
    {
        if (apt.Tenant == null)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Cannot evict — Unit #{apt.UnitNumber} has no tenant.");
            return false;
        }

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Evicting tenant from Unit #{apt.UnitNumber} (free).");
        OnTenantLeaves(apt, "evicted");
        return true;
    }

    /// <summary>
    /// Handle tenant departure. Clears tenant data, reduces condition, notifies player.
    /// </summary>
    private void OnTenantLeaves(ApartmentData apt, string reason)
    {
        string name = apt.Tenant?.NpcFullName ?? "Unknown";

        apt.Tenant = null;
        apt.Condition = Math.Max(0, apt.Condition - 10); // -10% condition on move-out

        _manager.SendSMS($"{name} has left Unit #{apt.UnitNumber} ({reason}). Condition dropped.");
        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Tenant '{name}' left Unit #{apt.UnitNumber} — Reason: {reason}, " +
                                            $"Condition now: {apt.Condition:N0}%");

        OnStateChanged?.Invoke();
        // Save deferred to game save events
    }

    // ===================== APARTMENT OPERATIONS =====================

    /// <summary>
    /// Upgrade an apartment (max level 3). Costs based on ApartmentData.UpgradeCost.
    /// Each upgrade level increases rent by 15%.
    /// </summary>
    public bool TryUpgradeApartment(ApartmentData apt)
    {
        // Validate: not at max level
        if (apt.UpgradeLevel >= 3)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Unit #{apt.UnitNumber} is already at max upgrade level.");
            return false;
        }

        float cost = apt.UpgradeCost;
        if (cost <= 0f)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Invalid upgrade cost for Unit #{apt.UnitNumber}: ${cost:N0}");
            return false;
        }

        if (!_manager.PayOrDeposit("Apartment Upgrade", -cost, $"Upgrade: Unit #{apt.UnitNumber}"))
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Upgrade payment failed for Unit #{apt.UnitNumber} (${cost:N0}).");
            return false;
        }

        int oldLevel = apt.UpgradeLevel;
        apt.UpgradeLevel++;

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Upgraded Unit #{apt.UnitNumber}: Level {oldLevel} → {apt.UpgradeLevel}, Cost: ${cost:N0}");

        OnStateChanged?.Invoke();
        // Save deferred to game save events
        return true;
    }

    /// <summary>
    /// Repair an apartment to 100% condition. Cost is $5 per condition point, rounded to nearest $50.
    /// Also clears all active events.
    /// </summary>
    public bool TryRepairApartment(ApartmentData apt)
    {
        // Validate: needs repair
        if (apt.Condition >= 95f)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Unit #{apt.UnitNumber} doesn't need repair (Condition: {apt.Condition:N0}%).");
            return false;
        }

        // Calculate repair cost: $5 per condition point, rounded to $50 increments
        float cost = (100f - apt.Condition) * 5f;
        cost = (float)(Math.Round(cost / 50) * 50);
        if (cost < 50f) cost = 50f;

        if (!_manager.PayOrDeposit("Apartment Repair", -cost, $"Repair: Unit #{apt.UnitNumber}"))
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Repair payment failed for Unit #{apt.UnitNumber} (${cost:N0}).");
            return false;
        }

        float oldCondition = apt.Condition;
        apt.Condition = 100f;

        // Clear all active events — full repair resolves everything
        int eventsCleared = apt.ActiveEvents.Count;
        apt.ActiveEvents.Clear();

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Repaired Unit #{apt.UnitNumber}: {oldCondition:N0}% → 100%, " +
                                            $"Cost: ${cost:N0}, Events cleared: {eventsCleared}");

        OnStateChanged?.Invoke();
        // Save deferred to game save events
        return true;
    }

    /// <summary>
    /// Dispatch the janitor to handle an event in an apartment.
    /// Janitor must be hired, not on cooldown, and have sufficient budget.
    /// </summary>
    /// <summary>
    /// Dispatch HPS to repair an apartment event.
    /// Manual mode: pays from player bank. Automated: pays from HPS budget.
    /// </summary>
    public bool TryDispatchRepair(ApartmentData apt, ApartmentEvent? targetEvent = null, bool fromBudget = false)
    {
        if (apt.ActiveEvents.Count == 0)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Unit #{apt.UnitNumber} has no active events.");
            return false;
        }

        var evt = targetEvent ?? apt.ActiveEvents.FirstOrDefault(e => !e.IsBeingRepaired);
        if (evt == null || evt.IsBeingRepaired)
        {
            Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] No available event to repair in Unit #{apt.UnitNumber}.");
            return false;
        }

        float cost = evt.RepairCost;

        if (fromBudget)
        {
            // Automated mode: pay from HPS budget
            if (RepairService.Budget < cost)
            {
                Melon<RealEstateModMain>.Logger.Warning($"[TRM:HPS] Insufficient budget: ${RepairService.Budget:N0} < ${cost:N0}");
                return false;
            }
            RepairService.Budget -= cost;
        }
        else
        {
            // Manual mode: pay from player bank
            if (!_manager.PayOrDeposit("HPS Repair", -cost, $"Repair: Unit #{apt.UnitNumber} — {EventName(evt.Type)}"))
            {
                Melon<RealEstateModMain>.Logger.Warning($"[TRM:HPS] Payment failed for Unit #{apt.UnitNumber} (${cost:N0}).");
                return false;
            }
        }

        RepairService.TotalSpent += cost;
        RepairService.TotalRepairsDone++;

        evt.IsBeingRepaired = true;
        evt.FixTimeRemaining = evt.FixTimeHours * 3600f;

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:HPS] Repair dispatched to Unit #{apt.UnitNumber} — " +
                                            $"Event: {EventName(evt.Type)}, Cost: ${cost:N0}, " +
                                            $"ETA: {evt.FixTimeHours:N1}h, Source: {(fromBudget ? "Budget" : "Bank")}");

        OnStateChanged?.Invoke();
        return true;
    }

    // ===================== AUTO-DISPATCH =====================

    /// <summary>
    /// Auto-dispatch HPS to unrepaired apartment events (automated mode only).
    /// Called from OnNewDay AND after RollApartmentEvents.
    /// </summary>
    private void AutoDispatchRepairs()
    {
        if (!RepairService.IsAutomated || !RepairService.AutoRepairApartmentEvents) return;
        if (RepairService.Budget <= 0) return;

        foreach (var kvp in ApartmentsByProperty)
        {
            foreach (var apt in kvp.Value)
            {
                if (apt.ActiveEvents.Count == 0) continue;

                foreach (var evt in apt.ActiveEvents)
                {
                    if (evt.IsBeingRepaired) continue;
                    if (RepairService.Budget < evt.RepairCost) continue;

                    bool dispatched = TryDispatchRepair(apt, targetEvent: evt, fromBudget: true);
                    if (dispatched)
                    {
                        Melon<RealEstateModMain>.Logger.Msg($"[TRM:HPS] Auto-dispatched repair for '{evt.Type}' in Unit #{apt.UnitNumber}");
                    }
                }
            }
        }
    }

    // ===================== EVENTS =====================

    /// <summary>
    /// Roll random apartment events. Called every EventInterval seconds.
    /// Occupied apartments have a chance to develop problems based on tenant cleanliness.
    /// </summary>
    private void RollApartmentEvents()
    {
        int totalEvents = 0;
        var eventTypes = Enum.GetValues(typeof(ApartmentEventType));

        foreach (var kvp in ApartmentsByProperty)
        {
            foreach (var apt in kvp.Value)
            {
                // Only occupied apartments can have events
                if (!apt.IsOccupied || apt.Tenant == null) continue;

                // Max 2 concurrent events per apartment
                if (apt.ActiveEvents.Count >= 2) continue;

                // Base 5% chance, modified by tenant cleanliness
                float chance = 0.05f;
                chance *= (1.3f - apt.Tenant.Cleanliness / 100f);

                if (Rng.NextDouble() >= chance) continue;

                // Pick random event type
                var type = (ApartmentEventType)eventTypes.GetValue(Rng.Next(eventTypes.Length))!;
                var evt = ApartmentEvent.Create(type);

                // Apply condition damage
                apt.Condition -= evt.ConditionDrain;
                apt.ActiveEvents.Add(evt);
                totalEvents++;

                Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Event triggered — Unit #{apt.UnitNumber}: " +
                                                    $"{EventName(type)}, Condition drain: -{evt.ConditionDrain:N0}, " +
                                                    $"Condition now: {apt.Condition:N0}%");

                // Try to send SMS from the tenant NPC in-game
                try
                {
                    var npc = S1API.Entities.NPC.All?.FirstOrDefault(n => n.FullName == apt.Tenant.NpcFullName);
                    if (npc != null && !npc.IsDead && !npc.IsKnockedOut)
                    {
                        string[] msgs = {
                        $"Hey! There's a {EventName(evt.Type)} in my apartment. Can you send someone?",
                        $"We have a {EventName(evt.Type)} situation here in Unit #{apt.UnitNumber}. Please help!",
                        $"Emergency in my unit! {EventName(evt.Type)}! Can you fix this ASAP?",
                        $"Hi, I wanted to let you know we have a {EventName(evt.Type)} issue. Please take care of it!"
                    };
                    npc.SendTextMessage(msgs[Rng.Next(msgs.Length)]);
                    }
                    else
                    {
                        _manager.Notify($"Event: {EventName(evt.Type)} in Unit #{apt.UnitNumber}");
                    }
                }
                catch (Exception ex)
                {
                    Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Failed to send tenant SMS for event: {ex.Message}");
                    try
                    {
                        _manager.Notify($"Event: {EventName(evt.Type)} in Unit #{apt.UnitNumber}");
                    }
                    catch (Exception ex2)
                    {
                        Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Fallback notification also failed: {ex2.Message}");
                    }
                }
            }
        }

        if (totalEvents > 0)
        {
            Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Event roll complete — {totalEvents} new event(s) triggered.");
            OnStateChanged?.Invoke();
        }
    }

    /// <summary>
    /// Process all active events every frame. Handles persistent condition drain
    /// and janitor repair countdown.
    /// </summary>
    /// <summary>Game time runs ~60x faster than real time in Schedule I.</summary>
    private const float GameTimeScale = 60f;

    private void ProcessActiveEvents(float deltaTime)
    {
        bool anyResolved = false;
        float gameTimeDelta = deltaTime * GameTimeScale;

        foreach (var kvp in ApartmentsByProperty)
        {
            foreach (var apt in kvp.Value)
            {
                if (apt.ActiveEvents.Count == 0) continue;

                var eventsToRemove = new List<ApartmentEvent>();

                foreach (var evt in apt.ActiveEvents)
                {
                    // Persistent drain (e.g. mold, roof leak) — only if not being repaired
                    if (evt.PersistentDrainPerDay > 0f && !evt.IsBeingRepaired)
                    {
                        float drain = evt.PersistentDrainPerDay * (gameTimeDelta / 86400f);
                        apt.Condition -= drain;
                    }

                    // Process repair countdown (in game time)
                    if (evt.IsBeingRepaired)
                    {
                        evt.FixTimeRemaining -= gameTimeDelta;
                        if (evt.FixTimeRemaining <= 0f)
                        {
                            eventsToRemove.Add(evt);
                        }
                    }
                }

                // Resolve completed repairs
                foreach (var evt in eventsToRemove)
                {
                    ResolveEvent(apt, evt);
                    anyResolved = true;
                }
            }
        }

        if (anyResolved)
        {
            OnStateChanged?.Invoke();
        }
    }

    /// <summary>
    /// Resolve (complete) a repaired event. Awards janitor XP and notifies the player.
    /// </summary>
    private void ResolveEvent(ApartmentData apt, ApartmentEvent evt)
    {
        apt.ActiveEvents.Remove(evt);

        if (RepairService.NotificationsEnabled)
            _manager.SendSMS($"HPS repair complete in Unit #{apt.UnitNumber}! ({EventName(evt.Type)})");

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:HPS] Event resolved — Unit #{apt.UnitNumber}: {EventName(evt.Type)}");
    }

    /// <summary>
    /// Convert an ApartmentEventType enum to a human-readable name.
    /// </summary>
    /// <summary>
    /// Calculate base rent per unit based on purchase price.
    /// Formula: ~3.6% monthly ROI = PurchasePrice * 0.036 / 30 / ApartmentCount per day.
    /// Houses (1 unit) get higher rent. Apartments split rent across units.
    /// </summary>
    public static float CalculateBaseRent(PropertyData property)
    {
        if (property.ApartmentCount <= 0) return 0f;
        // Same ROI as commercial: ~3.6% daily of purchase price, split across units
        float dailyTotal = property.PurchasePrice * 0.036f;
        float dailyPerUnit = dailyTotal / property.ApartmentCount;
        // Round to nearest $10, minimum $50/day
        return Math.Max(50f, (float)(Math.Round(dailyPerUnit / 10) * 10));
    }


    public static string EventName(ApartmentEventType type)
    {
        return type switch
        {
            ApartmentEventType.PipeBurst => "Pipe Burst",
            ApartmentEventType.PowerOutage => "Power Outage",
            ApartmentEventType.Mold => "Mold",
            ApartmentEventType.PestInfestation => "Pest Infestation",
            ApartmentEventType.BrokenWindow => "Broken Window",
            ApartmentEventType.HeatingFailure => "Heating Failure",
            ApartmentEventType.WaterDamage => "Water Damage",
            ApartmentEventType.CloggedDrain => "Clogged Drain",
            ApartmentEventType.BrokenLock => "Broken Lock",
            ApartmentEventType.ElectricalFault => "Electrical Fault",
            ApartmentEventType.RoofLeak => "Roof Leak",
            ApartmentEventType.ApplianceBreakdown => "Appliance Breakdown",
            _ => type.ToString()
        };
    }

    // ===================== DAILY PROCESSING =====================

    /// <summary>
    /// Called by InvestmentManager.OnNewDay(). Processes all daily tenant operations:
    /// rent collection, janitor salary, campaigns, happiness, warnings, and janitor level-ups.
    /// </summary>
    public void OnNewDay()
    {
        Melon<RealEstateModMain>.Logger.Msg("[TRM:Tenants] === New Day Processing Started ===");

        float totalRent = 0f;
        int rentPaid = 0;

        // ---- Step 1: Collect Rent ----
        foreach (var kvp in ApartmentsByProperty)
        {
            foreach (var apt in kvp.Value)
            {
                if (!apt.IsOccupied || apt.Tenant == null) continue;

                float rent = apt.EffectiveRent; // Uses condition + upgrade multipliers

                // Apply property-level upgrade multiplier (apartment complex upgrades)
                var property = _manager.Properties.FirstOrDefault(p => p.Id == apt.PropertyId);
                if (property != null)
                    rent *= property.IncomeMultiplier;

                if (_manager.PayOrDeposit("Tenant Rent", rent, $"Rent: Unit #{apt.UnitNumber}"))
                {
                    apt.Tenant.TotalRentPaid += rent;
                    totalRent += rent;
                    rentPaid++;

                    Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Rent collected: ${rent:N0} from " +
                                                        $"{apt.Tenant.NpcFullName} (Unit #{apt.UnitNumber})");
                }
                else
                {
                    Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Rent deposit failed for Unit #{apt.UnitNumber}!");
                }

                // DaysLiving incremented ONLY here (not in happiness step)
                apt.Tenant.DaysLiving++;
            }
        }

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Rent summary — Paid: {rentPaid}, Total: ${totalRent:N0}");

        // ---- Step 2: (HPS has no salary — costs are per-repair) ----

        // ---- Step 3: Process Ad Campaigns ----
        ProcessCampaigns();

        // ---- Step 4: Update Happiness ----
        foreach (var kvp in ApartmentsByProperty)
        {
            foreach (var apt in kvp.Value)
            {
                if (!apt.IsOccupied || apt.Tenant == null) continue;

                // Skip happiness penalty on first day (just moved in — DaysLiving was incremented to 1 in Step 1)
                if (apt.Tenant.DaysLiving <= 1)
                    continue;

                // Base happiness from property condition and rent
                apt.Tenant.Happiness = apt.HappinessComputed;

                // -10% per active unresolved event per day
                int unresolvedEvents = 0;
                foreach (var evt in apt.ActiveEvents)
                {
                    if (!evt.IsBeingRepaired)
                        unresolvedEvents++;
                }
                if (unresolvedEvents > 0)
                    apt.Tenant.Happiness = Math.Max(0f, apt.Tenant.Happiness - (unresolvedEvents * 10f));

                Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Happiness update — {apt.Tenant.NpcFullName} " +
                                                    $"(Unit #{apt.UnitNumber}): {apt.Tenant.Happiness:N0}%");
            }
        }

        // ---- Step 4b: Auto-Dispatch HPS to Apartment Events ----
        AutoDispatchRepairs();

        // ---- Step 5: Check Warnings & Departures ----
        // Use a separate list to avoid modifying collection during iteration
        var leavingApartments = new List<ApartmentData>();

        foreach (var kvp in ApartmentsByProperty)
        {
            foreach (var apt in kvp.Value)
            {
                if (!apt.IsOccupied || apt.Tenant == null) continue;

                // Reset warning if happiness recovered above 30
                if (apt.Tenant.Happiness >= 30f && apt.Tenant.WarningDaysRemaining > 0)
                {
                    apt.Tenant.WarningDaysRemaining = -1;
                    Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Warning cleared — {apt.Tenant.NpcFullName} happiness recovered to {apt.Tenant.Happiness:N0}%");
                }

                // Issue warning if happiness drops below 20
                if (apt.Tenant.Happiness < 20f && apt.Tenant.WarningDaysRemaining == -1)
                {
                    apt.Tenant.WarningDaysRemaining = 4; // Set to 4 because it gets decremented same day → shows 3
                    _manager.SendSMS($"{apt.Tenant.NpcFullName} is very unhappy! They may leave in 3 days!");
                    Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] WARNING issued — {apt.Tenant.NpcFullName} " +
                                                           $"(Unit #{apt.UnitNumber}), Happiness: {apt.Tenant.Happiness:N0}%");
                }

                // Decrement warning countdown
                if (apt.Tenant.WarningDaysRemaining > 0)
                {
                    apt.Tenant.WarningDaysRemaining--;
                    Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Warning countdown — {apt.Tenant.NpcFullName}: " +
                                                        $"{apt.Tenant.WarningDaysRemaining} days remaining.");
                }

                // Tenant leaves if warning expires or happiness hits zero
                if (apt.Tenant.WarningDaysRemaining == 0 || apt.Tenant.Happiness <= 0f)
                {
                    apt.Tenant.IsLeaving = true;
                    leavingApartments.Add(apt);
                    Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Tenant leaving — {apt.Tenant.NpcFullName} " +
                                                        $"(Unit #{apt.UnitNumber}), " +
                                                        $"Warning: {apt.Tenant.WarningDaysRemaining}, " +
                                                        $"Happiness: {apt.Tenant.Happiness:N0}%");
                }
            }
        }

        // Process departures after iteration
        foreach (var apt in leavingApartments)
        {
            OnTenantLeaves(apt, "unhappy");
        }

        // ---- Step 6: (reserved) ----

        // ---- Step 7: Notify total rent ----
        _manager.Notify($"Rent collected: ${totalRent:N0}");

        // ---- Step 8: Save state ----
        Melon<RealEstateModMain>.Logger.Msg("[TRM:Tenants] === New Day Processing Complete ===");
        OnStateChanged?.Invoke();
        // Save deferred to game save events
    }

    // ===================== UPDATE (EVERY FRAME) =====================

    /// <summary>
    /// Called every frame by InvestmentManager.Update().
    /// Manages event timers, active event processing, and janitor cooldown.
    /// </summary>
    public void Update(float deltaTime)
    {
        // Event roll timer
        _eventTimer += deltaTime;
        if (_eventTimer >= EventInterval)
        {
            _eventTimer = 0f;
            RollApartmentEvents();
            AutoDispatchRepairs();
        }

        // Process active events (persistent drain + repair countdown)
        ProcessActiveEvents(deltaTime);

        // HPS has no cooldowns — repairs tick via ProcessActiveEvents
    }

    // ===================== HELPER METHODS =====================

    /// <summary>
    /// Count all tenants across all properties.
    /// </summary>
    public int GetTotalTenantCount()
    {
        int count = 0;
        foreach (var apartments in ApartmentsByProperty.Values)
        {
            foreach (var apt in apartments)
            {
                if (apt.IsOccupied)
                    count++;
            }
        }
        return count;
    }

    /// <summary>
    /// Sum of CurrentRent for all occupied apartments (expected daily income from tenants).
    /// </summary>
    public float GetTotalRentIncome()
    {
        float total = 0f;
        foreach (var apartments in ApartmentsByProperty.Values)
        {
            foreach (var apt in apartments)
            {
                if (apt.IsOccupied)
                    total += apt.CurrentRent;
            }
        }
        return total;
    }

    /// <summary>
    /// Average happiness of all tenants, or 0 if there are no tenants.
    /// </summary>
    public float GetAverageHappiness()
    {
        float sum = 0f;
        int count = 0;
        foreach (var apartments in ApartmentsByProperty.Values)
        {
            foreach (var apt in apartments)
            {
                if (apt.IsOccupied && apt.Tenant != null)
                {
                    sum += apt.Tenant.Happiness;
                    count++;
                }
            }
        }
        return count > 0 ? sum / count : 0f;
    }

    /// <summary>
    /// Count tenants that have active departure warnings.
    /// </summary>
    public int GetWarningCount()
    {
        int count = 0;
        foreach (var apartments in ApartmentsByProperty.Values)
        {
            foreach (var apt in apartments)
            {
                if (apt.IsOccupied && apt.Tenant != null && apt.Tenant.WarningDaysRemaining >= 0)
                    count++;
            }
        }
        return count;
    }

    /// <summary>
    /// Get all tenants with their apartment data, paired with the associated property.
    /// Useful for UI listing all tenants across the portfolio.
    /// </summary>
    public List<(ApartmentData apt, PropertyData? property)> GetAllTenants()
    {
        var result = new List<(ApartmentData, PropertyData?)>();

        foreach (var kvp in ApartmentsByProperty)
        {
            string propertyId = kvp.Key;
            PropertyData? property = null;

            // Try to find the matching PropertyData from the manager
            try
            {
                property = _manager.Properties.FirstOrDefault(p => p.Id == propertyId);
            }
            catch (Exception ex)
            {
                Melon<RealEstateModMain>.Logger.Warning($"[TRM:Tenants] Error finding property for {propertyId}: {ex.Message}");
            }

            foreach (var apt in kvp.Value)
            {
                if (apt.IsOccupied)
                    result.Add((apt, property));
            }
        }

        return result;
    }

    /// <summary>
    /// Get all occupied apartments across all properties.
    /// </summary>
    public List<ApartmentData> GetOccupiedApartments()
    {
        var result = new List<ApartmentData>();
        foreach (var apartments in ApartmentsByProperty.Values)
        {
            foreach (var apt in apartments)
            {
                if (apt.IsOccupied)
                    result.Add(apt);
            }
        }
        return result;
    }

    // ===================== SAVE / LOAD =====================

    /// <summary>
    /// Serialize all tenant state for saving.
    /// </summary>
    public (List<ApartmentSaveEntry> apartments, List<AdCampaignSaveEntry> campaigns, RepairServiceSaveData repairService) GetSaveData()
    {
        var apartments = new List<ApartmentSaveEntry>();
        var campaigns = new List<AdCampaignSaveEntry>();

        // Serialize all apartments
        foreach (var kvp in ApartmentsByProperty)
        {
            foreach (var apt in kvp.Value)
            {
                var entry = new ApartmentSaveEntry
                {
                    Id = apt.Id,
                    PropertyId = apt.PropertyId,
                    UnitNumber = apt.UnitNumber,
                    Condition = apt.Condition,
                    UpgradeLevel = apt.UpgradeLevel,
                    CurrentRent = apt.CurrentRent,
                    ActiveEvents = new List<ApartmentEventSaveEntry>()
                };

                // Serialize tenant
                if (apt.Tenant != null)
                {
                    entry.Tenant = new TenantSaveEntry
                    {
                        NpcFullName = apt.Tenant.NpcFullName,
                        Cleanliness = apt.Tenant.Cleanliness,
                        Reliability = apt.Tenant.Reliability,
                        Patience = apt.Tenant.Patience,
                        Happiness = apt.Tenant.Happiness,
                        DaysLiving = apt.Tenant.DaysLiving,
                        TotalRentPaid = apt.Tenant.TotalRentPaid,
                        WarningDaysRemaining = apt.Tenant.WarningDaysRemaining,
                        IsLeaving = apt.Tenant.IsLeaving
                    };
                }

                // Serialize active events
                foreach (var evt in apt.ActiveEvents)
                {
                    entry.ActiveEvents.Add(new ApartmentEventSaveEntry
                    {
                        Type = evt.Type,
                        FixTimeRemaining = evt.FixTimeRemaining,
                        IsBeingRepaired = evt.IsBeingRepaired
                    });
                }

                apartments.Add(entry);
            }
        }

        // Serialize active campaigns
        foreach (var campaign in ActiveCampaigns)
        {
            campaigns.Add(new AdCampaignSaveEntry
            {
                ApartmentId = campaign.ApartmentId,
                Budget = campaign.Budget,
                DaysRemaining = campaign.DaysRemaining,
                ApplicantNpcNames = new List<string>(campaign.ApplicantNpcNames)
            });
        }

        var repairServiceSave = RepairServiceSaveData.FromRuntime(RepairService);

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Save data prepared — " +
                                            $"Apartments: {apartments.Count}, " +
                                            $"Campaigns: {campaigns.Count}, " +
                                            $"HPS: Auto={RepairService.IsAutomated}, Budget=${RepairService.Budget:N0}");

        return (apartments, campaigns, repairServiceSave);
    }

    /// <summary>
    /// Restore tenant state from saved data. Rebuilds apartments, campaigns, and janitor.
    /// </summary>
    public void LoadSaveData(
        List<ApartmentSaveEntry>? apartments,
        List<AdCampaignSaveEntry>? campaigns,
        List<PropertyData> properties,
        RepairServiceSaveData? repairService = null,
        JanitorSaveData? legacyJanitor = null,
        List<JanitorSaveData>? legacyJanitors = null)
    {
        Melon<RealEstateModMain>.Logger.Msg("[TRM:Tenants] Loading save data...");

        // Build a property lookup for BaseRent restoration
        var propertyById = new Dictionary<string, PropertyData>();
        foreach (var prop in properties)
        {
            propertyById[prop.Id] = prop;
        }

        // ---- Restore Apartments ----
        if (apartments != null && apartments.Count > 0)
        {
            ApartmentsByProperty.Clear();

            foreach (var entry in apartments)
            {
                if (!ApartmentsByProperty.TryGetValue(entry.PropertyId, out var list))
                {
                    list = new List<ApartmentData>();
                    ApartmentsByProperty[entry.PropertyId] = list;
                }

                // Determine BaseRent from catalog (based on purchase price / apartment count)
                float baseRent = 0f;
                if (propertyById.TryGetValue(entry.PropertyId, out var prop))
                    baseRent = CalculateBaseRent(prop);

                var apt = new ApartmentData
                {
                    Id = entry.Id,
                    PropertyId = entry.PropertyId,
                    UnitNumber = entry.UnitNumber,
                    Condition = entry.Condition,
                    UpgradeLevel = entry.UpgradeLevel,
                    BaseRent = baseRent,
                    CurrentRent = entry.CurrentRent
                };

                // Restore tenant
                if (entry.Tenant != null)
                {
                    apt.Tenant = new TenantData
                    {
                        NpcFullName = entry.Tenant.NpcFullName,
                        Cleanliness = entry.Tenant.Cleanliness,
                        Reliability = entry.Tenant.Reliability,
                        Patience = entry.Tenant.Patience,
                        Happiness = entry.Tenant.Happiness,
                        DaysLiving = entry.Tenant.DaysLiving,
                        TotalRentPaid = entry.Tenant.TotalRentPaid,
                        WarningDaysRemaining = entry.Tenant.WarningDaysRemaining,
                        IsLeaving = entry.Tenant.IsLeaving
                    };
                }

                // Restore active events
                if (entry.ActiveEvents != null)
                {
                    foreach (var evtEntry in entry.ActiveEvents)
                    {
                        var evt = ApartmentEvent.Create(evtEntry.Type);
                        evt.FixTimeRemaining = evtEntry.FixTimeRemaining;
                        evt.IsBeingRepaired = evtEntry.IsBeingRepaired;
                        apt.ActiveEvents.Add(evt);
                    }
                }

                list.Add(apt);
            }

            Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Restored {apartments.Count} apartment(s) across " +
                                                $"{ApartmentsByProperty.Count} property/ies.");
        }
        else
        {
            Melon<RealEstateModMain>.Logger.Msg("[TRM:Tenants] No apartment save data found — starting fresh.");
        }

        // ---- Restore Campaigns ----
        ActiveCampaigns.Clear();
        if (campaigns != null && campaigns.Count > 0)
        {
            foreach (var entry in campaigns)
            {
                var campaign = new AdCampaignData
                {
                    ApartmentId = entry.ApartmentId,
                    Budget = entry.Budget,
                    DaysRemaining = entry.DaysRemaining,
                    ApplicantNpcNames = new List<string>(entry.ApplicantNpcNames)
                };
                ActiveCampaigns.Add(campaign);
            }

            Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Restored {ActiveCampaigns.Count} active campaign(s).");
        }

        // ---- Restore HPS Repair Service ----
        if (repairService != null)
        {
            RepairService = repairService.ToRuntime();
            Melon<RealEstateModMain>.Logger.Msg($"[TRM:HPS] Restored — Auto={RepairService.IsAutomated}, Budget=${RepairService.Budget:N0}");
        }
        else if (legacyJanitors != null && legacyJanitors.Count > 0)
        {
            // Migration: convert old janitor data → HPS
            float totalBudget = 0f;
            float totalSpent = 0f;
            int totalRepairs = 0;
            float threshold = 60f;
            foreach (var js in legacyJanitors)
            {
                totalBudget += js.Budget;
                totalSpent += js.TotalRepairSpent;
                totalRepairs += js.TotalRepairsDone;
                threshold = js.RepairThreshold;
            }
            RepairService = new RepairServiceData
            {
                IsAutomated = true,
                Budget = totalBudget,
                RepairThreshold = threshold,
                AutoRepairApartmentEvents = true,
                TotalSpent = totalSpent,
                TotalRepairsDone = totalRepairs,
                NotificationsEnabled = legacyJanitors[0].NotificationsEnabled
            };
            Melon<RealEstateModMain>.Logger.Msg($"[TRM:HPS] Migrated from {legacyJanitors.Count} janitor(s) → HPS Budget=${totalBudget:N0}");
        }
        else if (legacyJanitor != null && legacyJanitor.IsHired)
        {
            RepairService = new RepairServiceData
            {
                IsAutomated = true,
                Budget = legacyJanitor.Budget,
                RepairThreshold = legacyJanitor.RepairThreshold,
                AutoRepairApartmentEvents = true,
                TotalSpent = legacyJanitor.TotalRepairSpent,
                TotalRepairsDone = legacyJanitor.TotalRepairsDone,
                NotificationsEnabled = legacyJanitor.NotificationsEnabled
            };
            Melon<RealEstateModMain>.Logger.Msg($"[TRM:HPS] Migrated from legacy janitor → HPS Budget=${legacyJanitor.Budget:N0}");
        }

        Melon<RealEstateModMain>.Logger.Msg($"[TRM:Tenants] Load complete — Tenants: {GetTotalTenantCount()}, " +
                                            $"Avg happiness: {GetAverageHappiness():N0}%, " +
                                            $"Expected rent: ${GetTotalRentIncome():N0}/day");
    }
}
