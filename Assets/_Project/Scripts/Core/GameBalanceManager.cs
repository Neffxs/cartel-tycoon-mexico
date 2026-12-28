using System;
using UnityEngine;

namespace GameTycoon.Core
{
/// <summary>
/// Komponen scene Tahap 50: memuat GameBalanceConfig.json
/// saat game mulai dan menerapkannya ke bangunan scene.
/// </summary>
public class GameBalanceManager : MonoBehaviour
{
    public static GameBalanceManager Instance { get; private set; }
    bool _initialized;

    void Awake() => Init();
    void Start() => Init();

    public void Init()
    {
        Instance = this;
        // Fix crash Android v2: kegagalan balancing tidak
        // boleh menjatuhkan transisi MainMenu -> Main.
        try
        {
            GameBalanceConfig.Load();
            if (_initialized) return;
            _initialized = true;
            GameBalanceConfig.ApplyAll();
        }
        catch (Exception ex)
        {
            Debug.LogError("FIXV2 GameBalanceManager.Init " +
                           "gagal (lanjut bawaan): " + ex);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
}
