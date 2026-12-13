using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace WaltzAndJamUltrawide;

[BepInPlugin("community.waltzandjam.ultrawide", "WaltzAndJam Ultrawide", "1.0.0")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource L;
    internal static ConfigEntry<bool> Enabled;
    internal static ConfigEntry<int> CfgWidth;
    internal static ConfigEntry<int> CfgHeight;
    internal static ConfigEntry<bool> FixHud;

    public override void Load()
    {
        L = Log;
        Enabled = Config.Bind("Resolution", "Enabled", true, "Force the resolution below while the game is in fullscreen.");
        CfgWidth = Config.Bind("Resolution", "Width", 0, "Width in pixels. 0 = native monitor width.");
        CfgHeight = Config.Bind("Resolution", "Height", 0, "Height in pixels. 0 = native monitor height.");
        FixHud = Config.Bind("UI", "ScaleWithHeight", true, "On screens wider than 16:9, scale the UI by height (same size as 16:9) instead of width.");

        var h = new Harmony("community.waltzandjam.ultrawide");
        TryPatch(h, typeof(GameApplyResolutionPatch));
        TryPatch(h, typeof(ScreenSetResolutionPatch));

        AddComponent<Enforcer>();
        L.LogInfo("Loaded.");
    }

    static void TryPatch(Harmony h, Type t)
    {
        try { h.PatchAll(t); }
        catch (Exception e) { L.LogError("Patch failed: " + t.Name + ": " + e); }
    }

    // Target resolution: the configured one, or the monitor's native size.
    internal static bool Target(out int w, out int h)
    {
        w = CfgWidth.Value; h = CfgHeight.Value;
        if (!Enabled.Value) return false;
        if (w <= 0 || h <= 0)
        {
            var d = Display.main;
            w = d.systemWidth; h = d.systemHeight;
        }
        return w > 0 && h > 0;
    }
}

// The game's own method that applies the resolution chosen in the menu or loaded from the config file.
[HarmonyPatch(typeof(GGameSettingManager), nameof(GGameSettingManager.ApplyResolution))]
static class GameApplyResolutionPatch
{
    static void Prefix(ref int width, ref int height, GGraphicWindowMode windowMode)
    {
        if (windowMode != GGraphicWindowMode.FullScreen) return;
        if (!Plugin.Target(out var w, out var h)) return;
        width = w; height = h;
    }
}

// Safety net: any other direct call into Unity.
[HarmonyPatch]
static class ScreenSetResolutionPatch
{
    [HarmonyPatch(typeof(Screen), nameof(Screen.SetResolution), new[] { typeof(int), typeof(int), typeof(FullScreenMode), typeof(RefreshRate) })]
    [HarmonyPrefix]
    static void Full(ref int width, ref int height, FullScreenMode fullscreenMode)
    {
        if (fullscreenMode == FullScreenMode.Windowed) return;
        Fix(ref width, ref height);
    }

    [HarmonyPatch(typeof(Screen), nameof(Screen.SetResolution), new[] { typeof(int), typeof(int), typeof(FullScreenMode) })]
    [HarmonyPrefix]
    static void Mode(ref int width, ref int height, FullScreenMode fullscreenMode)
    {
        if (fullscreenMode == FullScreenMode.Windowed) return;
        Fix(ref width, ref height);
    }

    [HarmonyPatch(typeof(Screen), nameof(Screen.SetResolution), new[] { typeof(int), typeof(int), typeof(bool) })]
    [HarmonyPrefix]
    static void Bool(ref int width, ref int height, bool fullscreen)
    {
        if (!fullscreen) return;
        Fix(ref width, ref height);
    }

    static void Fix(ref int width, ref int height)
    {
        if (!Plugin.Target(out var w, out var h)) return;
        width = w; height = h;
    }
}

public class Enforcer : MonoBehaviour
{
    public Enforcer(IntPtr ptr) : base(ptr) { }

    float _nextEnforce = 1f;
    float _nextUi = 1.5f;
    readonly HashSet<int> _seen = new();

    void Update()
    {
        Enforce();
        FixUi();
    }

    // The game starts at the last resolution Unity saved and does not always call SetResolution,
    // so check periodically and correct it when it differs from the target.
    void Enforce()
    {
        if (Time.realtimeSinceStartup < _nextEnforce) return;
        _nextEnforce = Time.realtimeSinceStartup + 1f;
        try
        {
            var mode = Screen.fullScreenMode;
            if (mode == FullScreenMode.Windowed) return;
            if (!Plugin.Target(out var w, out var h)) return;
            if (Screen.width == w && Screen.height == h) return;
            Plugin.L.LogInfo($"Fixing {Screen.width}x{Screen.height} -> {w}x{h} ({mode})");
            Screen.SetResolution(w, h, mode);
        }
        catch (Exception e) { Plugin.L.LogWarning("[enforce] " + e.Message); }
    }

    // Some canvases scale with width; at 21:9 that makes them ~34% too big.
    // On screens wider than 16:9, make them scale with height instead.
    void FixUi()
    {
        if (!Plugin.FixHud.Value || Time.realtimeSinceStartup < _nextUi) return;
        _nextUi = Time.realtimeSinceStartup + 1.5f;
        try
        {
            if ((float)Screen.width / Screen.height <= 16f / 9f + 0.01f) return;
            var scalers = UnityEngine.Object.FindObjectsOfType<CanvasScaler>(true);
            for (int n = 0; n < scalers.Length; n++)
            {
                var s = scalers[n];
                if (!_seen.Add(s.GetInstanceID())) continue;
                if (s.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                    && s.screenMatchMode == CanvasScaler.ScreenMatchMode.MatchWidthOrHeight
                    && s.matchWidthOrHeight < 0.99f)
                {
                    s.matchWidthOrHeight = 1f;
                }
            }
        }
        catch (Exception e) { Plugin.L.LogWarning("[ui] " + e.Message); }
    }
}
