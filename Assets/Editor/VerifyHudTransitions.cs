using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Uji transisi PlayMode batchmode: MainMenu -> Career ->
/// MainMenu -> Hardcore -> MainMenu -> Sandbox. Di tiap Main:
/// HudOverhaul terbangun, gerbang modal Capo->Tutorial diuji,
/// tombol drawer di-invoke. Error merah dicatat; hasil ke
/// ~/workspace/game-tycoon/hud-transitions.txt.
/// Batchmode TANPA -quit: -executeMethod VerifyHudTransitions.Run
/// </summary>
[InitializeOnLoad]
public static class VerifyHudTransitions
{
    static readonly string[] Modes = { "Career", "Hardcore", "Sandbox" };
    // State persisten lintas domain reload PlayMode.
    static int _modeIndex
    {
        get => SessionState.GetInt("hud_mode", -1);
        set => SessionState.SetInt("hud_mode", value);
    }
    static int _phase
    {
        get => SessionState.GetInt("hud_phase", 0);
        set => SessionState.SetInt("hud_phase", value);
    }
    static double _phaseStart;
    static List<string> Lines
    {
        get
        {
            string raw = SessionState.GetString("hud_lines", "");
            return raw.Length == 0 ? new List<string>()
                : new List<string>(raw.Split('\n'));
        }
    }
    static void AddLine(string line)
    {
        string raw = SessionState.GetString("hud_lines", "");
        SessionState.SetString("hud_lines",
            raw.Length == 0 ? line : raw + "\n" + line);
    }
    static int _errors
    {
        get => SessionState.GetInt("hud_errors", 0);
        set => SessionState.SetInt("hud_errors", value);
    }
    static bool _running
    {
        get => SessionState.GetBool("hud_running", false);
        set => SessionState.SetBool("hud_running", value);
    }

    static VerifyHudTransitions()
    {
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    public static void Run()
    {
        SessionState.SetString("hud_lines", "");
        _errors = 0;
        _running = true;
        _modeIndex = 0;
        _phase = 0;
        _phaseStart = EditorApplication.timeSinceStartup;
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        EditorApplication.EnterPlaymode();
    }

    static void OnLog(string condition, string stack, LogType type)
    {
        if (!_running) return;
        if (type == LogType.Error || type == LogType.Exception ||
            type == LogType.Assert)
        {
            _errors++;
            AddLine("ERROR: " + condition);
        }
    }

    static void Tick()
    {
        if (!_running || !EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        string scene = SceneManager.GetActiveScene().name;
        switch (_phase)
        {
            case 0: // di MainMenu, mulai mode
                if (scene != "MainMenu" || now - _phaseStart < 2.0)
                    return;
                var menu = Object.FindFirstObjectByType<MainMenuUI>();
                if (menu == null) { Fail("MainMenuUI tidak ditemukan"); return; }
                AddLine("START " + Modes[_modeIndex]);
                if (_modeIndex == 0) menu.StartCareer();
                else if (_modeIndex == 1) menu.StartHardcore();
                else menu.StartSandbox();
                _phase = 1; _phaseStart = now;
                break;
            case 1: // tunggu Main + HudOverhaul
                if (scene != "Main") 
                {
                    if (now - _phaseStart > 120) Fail("timeout Main");
                    return;
                }
                var overhaul = HudOverhaul.Instance;
                if (overhaul == null || !overhaul.IsBuilt)
                {
                    if (now - _phaseStart > 120)
                        Fail("HudOverhaul tidak terbangun");
                    return;
                }
                AddLine(Modes[_modeIndex] +
                    " HUD_BUILT unmapped=" +
                    string.Join(",", overhaul.UnmappedButtons));
                TestGateAndDrawers(overhaul);
                _phase = 2; _phaseStart = now;
                break;
            case 2: // beri beberapa detik gameplay, lalu kembali
                if (now - _phaseStart < 4.0) return;
                AddLine(Modes[_modeIndex] + " OK errors=" + _errors);
                _modeIndex++;
                if (_modeIndex >= Modes.Length) { Finish(); return; }
                SceneManager.LoadScene("MainMenu");
                _phase = 0; _phaseStart = now;
                break;
        }
    }

    static void TestGateAndDrawers(HudOverhaul overhaul)
    {
        var lieutenants =
            Object.FindFirstObjectByType<LieutenantSystem>();
        var lieutenantUi =
            Object.FindFirstObjectByType<LieutenantUI>();
        var tutorialUi =
            Object.FindFirstObjectByType<GuidedTutorialUI>();
        if (lieutenants != null && lieutenantUi != null)
        {
            lieutenants.BeginSuccession("Uji gerbang modal");
            lieutenantUi.ShowSuccession();
            overhaul.EnforceModalGate();
            AddLine("GATE capoVisible=" +
                lieutenantUi.IsSuccessionVisible +
                " tutorialCard=" +
                (tutorialUi != null && tutorialUi.IsCardVisible) +
                " gateOpen=" + HudOverhaul.ModalGateOpen);
            lieutenantUi.SuccessionRoot.SetActive(false);
            overhaul.EnforceModalGate();
            if (tutorialUi != null)
            {
                tutorialUi.ShowCard();
                tutorialUi.Refresh();
            }
            AddLine("GATE_AFTER tutorialCard=" +
                (tutorialUi != null && tutorialUi.IsCardVisible) +
                " gateOpen=" + HudOverhaul.ModalGateOpen);
        }
        for (int d = 0; d < 4; d++)
        {
            overhaul.OpenDrawer(d);
            AddLine("DRAWER " + d + " open=" +
                overhaul.OpenDrawerIndex);
        }
        overhaul.CloseDrawers();
        overhaul.TogglePause();
        overhaul.TogglePause();
    }

    static void Fail(string message)
    {
        AddLine("FAIL " + message);
        Finish();
    }

    static void Finish()
    {
        _running = false;
        AddLine("TOTAL_ERRORS=" + _errors);
        string path = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.UserProfile) +
            "/workspace/game-tycoon/hud-transitions.txt";
        File.WriteAllText(path, string.Join("\n", Lines));
        Debug.Log("VERIFY_HUD_TRANSITIONS_DONE errors=" + _errors);
        EditorApplication.ExitPlaymode();
        EditorApplication.Exit(_errors == 0 ? 0 : 1);
    }
}
