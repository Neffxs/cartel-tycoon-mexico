using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Verifikasi lokalisasi ID/EN + optimasi: scan teks aktif dua
/// bahasa, transisi mode, 3 foto (MainMenu EN, Gameplay EN
/// drawer terbuka, Gameplay ID). Tanpa APK, scene tidak disimpan.
/// Batchmode: -executeMethod FotoLokalisasi.Run
/// </summary>
public static class FotoLokalisasi
{
    const int W = 1920, H = 1080;
    static string _outDir;
    static int _redErrors;
    static readonly List<string> _errorLines = new List<string>();

    // Kata Indonesia yang tidak boleh tersisa saat EN aktif
    // (di luar nama proper/serapan yang memang tampil apa adanya).
    static readonly string[] IndoWords =
    {
        "bangunan","uang","suap","letnan","wilayah","jalan","truk",
        "misi","kontrak","gaji","brankas","markas","kurir","muatan",
        "disita","pemeriksaan","bintang","teror","bersih","kotor",
        "cuci","kapasitas","produksi","rute","dermaga","kapal",
        "selam","samaran","kemakmuran","pinjaman","cicilan","pajak",
        "kebakaran","kekeringan","pekerja","kereta","terowongan",
        "suaka","skenario","warna","acak","tukar","sejarah",
        "dinasti","simpanan","simpan","muat","pengaturan","bahasa",
        "grafis","sensitivitas","geser","musik","suara","bawaan",
        "lanjutkan","kembali","tutup","buka","beli","jual","harga",
        "biaya","hadiah","klaim","selesai","gagal","berhasil",
        "terkunci","terbuka","rekrut","loyalitas","diplomasi",
        "gencatan","sekutu","serangan","penjaga","patroli","petugas",
        "pejabat","pemilu","kampanye","riset","kecepatan","waktu",
        "hari","malam","badai","pasir","cuaca","bencana","laporan",
        "pencapaian","langkah","lewati","mulai","berhenti","jeda",
        "foto","saluran","yang","untuk","dari","dengan","tanpa",
        "tidak","belum","sudah","akan","bisa","harus","saat","ketika",
        "setiap","semua","lebih","kurang","sampai","dalam","luar",
        "atas","bawah","kiri","kanan","baru","lama","besar","kecil",
        "tinggi","rendah","cepat","lambat","aman","bahaya","penting",
        "catatan","jumlah","total","sisa","penuh","kosong","aktif",
        "menunggu","siap","lolos","jatuh","naik","turun","masuk",
        "keluar","datang","pulang","berangkat","tiba","terjadi",
        "diterima","ditolak","dibatalkan","dibayar","dicuci",
        "disuap","terungkap","inspeksi","penyergapan","penyamaran",
        "pasar","pembeli","tawaran","pendapatan","kendaraan",
        "pesawat","helikopter","senjata","bahan","kimia","kantor",
        "aset","mewah","darurat","warga","penduduk","opini",
        "reputasi","jaringan","informan","agen","ganda","rahasia",
        "laut","udara","pelabuhan","bandara","perbatasan","sungai",
        "lembah","pantai","gurun","kerajaan","selamat","bebas",
        "batas","detik","menit","jam","minggu","bulan","tahun",
        "persen","poin","skor","bab","bagian","judul","daftar",
        "nama","pilihan","tujuan","sudut","kuota","denda","saldo",
        "pokok","beku","tanah","emas","bangun","manajemen",
        "operasi","ekspor","impor","kode","atur","ulang","efek",
        "volume","kota","pos","jaga","wali","bank","toko","rumah",
        "sakit","sekolah","hotel","taman","kebun","batu","kayu",
        "besi","baja","minyak","perak","tembaga","ladang","hutan",
        "gunung","kaktus","palem","aspal","jembatan","menara",
        "lampu","neon","garasi","tangki","ventilasi","antena",
        "kurs","benih","mengudara","terpasang","perlu","tekan",
        "pasang","kosong","menghasilkan","mentah","kerajaanmu",
        "parabola","kaca","biru","merah","hijau","kuning","hitam",
        "putih","cokelat","ungu","oranye","abu","perunggu","tembaga"
    };

    public static void Run()
    {
        Application.logMessageReceived += OnLog;
        _outDir = System.Environment.GetFolderPath(
                      System.Environment.SpecialFolder.UserProfile)
                  + "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(_outDir);
        int prevLang = PlayerPrefs.GetInt("set_language", 0);

        // ---------- FOTO 1: Main Menu EN ----------
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        var settings = Object.FindFirstObjectByType<GameSettingsManager>();
        if (settings == null)
            settings = new GameObject("SettingsFoto")
                .AddComponent<GameSettingsManager>();
        settings.Init();
        var loc = new GameObject("LocalizationFoto")
            .AddComponent<LocalizationManager>();
        var menu = Object.FindFirstObjectByType<MainMenuUI>();
        var menuCanvas = Object.FindFirstObjectByType<Canvas>();
        if (menu != null) menu.Init(menuCanvas);
        settings.SetLanguage(GameSettingsManager.GameLanguage.English);
        if (menu != null) { menu.RefreshLanguage(); menu.RefreshContinue(); }
        loc.ForceRefresh();
        Scan("MainMenu-EN", english: true);
        Shoot(menuCanvas, "lokalisasi-foto1-mainmenu-en.png");

        // ---------- Gameplay ----------
        var rig = PreviewKit.Open("lokalisasi");
        var canvas = Object.FindFirstObjectByType<Canvas>();
        settings = Object.FindFirstObjectByType<GameSettingsManager>();
        if (settings == null)
            settings = new GameObject("SettingsFoto")
                .AddComponent<GameSettingsManager>();
        settings.Init();
        loc = new GameObject("LocalizationFoto")
            .AddComponent<LocalizationManager>();
        var hud = new GameObject("HudOverhaulFoto")
            .AddComponent<HudOverhaul>();
        hud.BuildNow(canvas);
        hud.RefreshTopBar();
        hud.OpenDrawer(0); // BANGUN / BUILD
        settings.SetLanguage(GameSettingsManager.GameLanguage.English);
        hud.RefreshTopBar();
        loc.ForceRefresh();
        Scan("Gameplay-EN", english: true);
        Shoot(canvas, "lokalisasi-foto2-gameplay-en.png", rig);

        // ---------- FOTO 3: Gameplay ID ----------
        settings.SetLanguage(GameSettingsManager.GameLanguage.Indonesian);
        hud.RefreshTopBar();
        loc.ForceRefresh();
        Scan("Gameplay-ID", english: false);
        Shoot(canvas, "lokalisasi-foto3-gameplay-id.png", rig);
        PreviewKit.Close(rig);

        PlayerPrefs.SetInt("set_language", prevLang);
        PlayerPrefs.Save();
        Application.logMessageReceived -= OnLog;
        Debug.Log("LOKALISASI_VERIFY_DONE redErrors=" + _redErrors +
                  " entri=" + loc.DictionaryEntryCount +
                  " komponen=" + loc.LocalizedCount);
        foreach (var line in _errorLines)
            Debug.Log("LOKALISASI_RED " + line);
    }

    static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception ||
            type == LogType.Assert)
        {
            _redErrors++;
            if (_errorLines.Count < 20)
                _errorLines.Add(condition);
        }
    }

    static void Scan(string label, bool english)
    {
        int total = 0, hits = 0;
        var samples = new List<string>();
        foreach (var t in Object.FindObjectsByType<Text>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (!t.gameObject.activeInHierarchy) continue;
            total++;
            string s = t.text ?? "";
            if (english)
            {
                foreach (var w in IndoWords)
                {
                    if (Regex.IsMatch(s, @"\b" + Regex.Escape(w) + @"\b",
                            RegexOptions.IgnoreCase))
                    {
                        hits++;
                        if (samples.Count < 15)
                            samples.Add("[" + w + "] " +
                                        s.Replace("\n", " / "));
                        break;
                    }
                }
            }
        }
        Debug.Log("LOKALISASI_SCAN " + label + " teksAktif=" + total +
                  " sisaIndonesia=" + hits);
        foreach (var s in samples)
            Debug.Log("LOKALISASI_SISA " + label + " " + s);
    }

    static void Shoot(Canvas canvas, string fileName,
                      PreviewKit.Rig rig = null)
    {
        var cam = rig != null ? rig.Cam
                              : Object.FindFirstObjectByType<Camera>();
        if (cam == null) { Debug.Log("LOKALISASI_FOTO_GAGAL noCam"); return; }
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var prevMode = canvas != null ? canvas.renderMode
                                      : RenderMode.ScreenSpaceOverlay;
        var prevCam = canvas != null ? canvas.worldCamera : null;
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
        }
        cam.targetTexture = rt;
        cam.aspect = (float)W / H;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(_outDir, fileName),
                           tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        cam.targetTexture = rig != null ? rig.Rt : null;
        if (canvas != null)
        {
            canvas.renderMode = prevMode;
            canvas.worldCamera = prevCam;
        }
        Object.DestroyImmediate(rt);
        Debug.Log("LOKALISASI_FOTO " + fileName);
    }
}
