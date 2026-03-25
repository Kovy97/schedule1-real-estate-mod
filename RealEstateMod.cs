using System;
using KowyxUI;
using MelonLoader;
using UnityEngine.Events;
using S1API.GameTime;
using Il2CppScheduleOne.Persistence;

[assembly: MelonInfo(typeof(RealEstateMod.RealEstateModMain), "T.R.M - The Real Estate Mod", "2.0.1", "Kowyx")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace RealEstateMod;

public class RealEstateModMain : MelonMod
{
    public static RealEstateModMain Instance { get; private set; } = null!;
    public InvestmentManager InvestmentManager { get; private set; } = null!;

    private bool _initialized;
    private bool _initFailed;
    private float _initCheckTimer;
    private bool _gameReady;
    private bool _dayPassSubscribed;
    private bool _dayPassWarnLogged;
    private Action? _dayPassAction;
    private bool _saveHooked;
    private UnityAction? _saveAction;

    public override void OnInitializeMelon()
    {
        Instance = this;
        InvestmentManager = new InvestmentManager();
        LoggerInstance.Msg($"T.R.M - The Real Estate Mod v{Info.Version} loaded. Waiting for game...");

        // v3.0: Initialize KowyxUI systems
        try { Sound.Initialize(); } catch (Exception ex) { LoggerInstance.Warning($"Sound init failed: {ex.Message}"); }
        try { Toast.Initialize(); } catch (Exception ex) { LoggerInstance.Warning($"Toast init failed: {ex.Message}"); }
        try { WindowApp.InitializeHarmony(HarmonyInstance); } catch (Exception ex) { LoggerInstance.Warning($"WindowApp harmony init failed: {ex.Message}"); }
    }

    public override void OnUpdate()
    {
        if (_initFailed) return;

        if (!_initialized)
        {
            if (!_gameReady)
            {
                _initCheckTimer += UnityEngine.Time.deltaTime;
                if (_initCheckTimer < 10f) return;
                _gameReady = true;
            }

            try
            {
                InvestmentManager.Initialize();
                _initialized = true;
                LoggerInstance.Msg($"T.R.M ready! {InvestmentManager.Properties.Count} properties available.");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"T.R.M initialization failed: {ex}");
                _initFailed = true;
            }
            return;
        }

        // Subscribe to OnDayPass once TimeManager is ready
        if (!_dayPassSubscribed)
        {
            try
            {
                _ = TimeManager.ElapsedDays;
                _dayPassAction = new Action(OnDayPass);
                TimeManager.OnDayPass = (Action)Delegate.Combine(TimeManager.OnDayPass, _dayPassAction);
                _dayPassSubscribed = true;
                LoggerInstance.Msg("Subscribed to TimeManager.OnDayPass.");
            }
            catch (Exception ex)
            {
                if (!_dayPassWarnLogged)
                {
                    LoggerInstance.Warning($"TimeManager not ready yet: {ex.Message}");
                    _dayPassWarnLogged = true;
                }
            }
        }

        // Hook into SaveManager.onSaveStart — the game's actual save event (door console + sleep)
        if (!_saveHooked)
        {
            try
            {
                var saveManager = SaveManager.Instance;
                if (saveManager != null && saveManager.onSaveStart != null)
                {
                    _saveAction = (UnityAction)OnGameSave;
                    saveManager.onSaveStart.AddListener(_saveAction);
                    _saveHooked = true;
                    LoggerInstance.Msg("Hooked into SaveManager.onSaveStart.");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"SaveManager not ready yet: {ex.Message}");
            }
        }

        InvestmentManager.Update(UnityEngine.Time.deltaTime);

        // v3.0: Handle ESC key for KowyxUI windows
        Window.Update();
    }

    private void OnDayPass()
    {
        try
        {
            InvestmentManager?.OnNewDay();
        }
        catch (Exception ex)
        {
            LoggerInstance.Error($"OnDayPass error: {ex}");
        }
    }

    /// <summary>
    /// Called ONLY when the game saves (door console or sleep).
    /// This is the ONLY place where TRM data is persisted to disk.
    /// </summary>
    private void OnGameSave()
    {
        try
        {
            InvestmentManager?.Save();
            LoggerInstance.Msg("TRM data saved (game save triggered).");
        }
        catch (Exception ex)
        {
            LoggerInstance.Warning($"Save error: {ex.Message}");
        }
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        // Do NOT save here — only save when the game saves (OnGameSave)

        // Unsubscribe save listener
        if (_saveHooked && _saveAction != null)
        {
            try
            {
                var saveManager = SaveManager.Instance;
                if (saveManager != null && saveManager.onSaveStart != null)
                    saveManager.onSaveStart.RemoveListener(_saveAction);
            }
            catch { }
        }

        // Unsubscribe to prevent delegate leaks
        if (_dayPassSubscribed && _dayPassAction != null)
        {
            try { TimeManager.OnDayPass = (Action?)Delegate.Remove(TimeManager.OnDayPass, _dayPassAction); }
            catch { }
        }

        _initialized = false;
        _initFailed = false;
        _gameReady = false;
        _initCheckTimer = 0f;
        _dayPassSubscribed = false;
        _dayPassWarnLogged = false;
        _dayPassAction = null;
        _saveHooked = false;
    }

    // Do NOT save on application quit — only save when the game explicitly saves
}
