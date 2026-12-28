using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 15, 1280x720 30fps, 27 detik:
/// Valle Inicial dekat (bangun 4 bangunan + jalan, titiknya muncul di
/// minimap kanan atas) -> zoom vista peta penuh 800x800 (10 wilayah,
/// 3 highway, semua prop tampil) -> KETUK minimap Costa Esmeralda,
/// kamera meluncur halus ke sana -> ketuk Sierra Seca di ujung timur
/// -> ketuk balik Valle (zoom dekat, prop jauh ter-cull) -> SERET
/// minimap ke Llanos del Centro -> ketuk balik Valle.
/// Ketukan/seretan memakai jalur kode yang sama dengan sentuhan fisik
/// (MinimapUI.TapWorld/DragWorld -> HandleTap/DragNormalized).
/// Modal demo CleanCash ditambah khusus rekaman.
/// Batchmode: -executeMethod RecordTahap15Preview.Run
/// </summary>
public static class RecordTahap15Preview
{
    const float Duration = 27f;
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-116f, 0f, -10f),
    };
    static readonly Vector3 Valle = new Vector3(-100f, 0f, 0f);
    static readonly Vector3 Costa = new Vector3(-300f, 0f, 0f);
    static readonly Vector3 Sierra = new Vector3(300f, 0f, 0f);
    static readonly Vector3 Llanos = new Vector3(100f, 0f, 0f);

    public static void Run()
    {
        RoadNetwork.Clear();
        var rig = PreviewKit.Open("tahap15");
        var research = Object.FindFirstObjectByType<ResearchTreeManager>();
        research.Init();
        var lieutenants = Object.FindFirstObjectByType<LieutenantSystem>();
        lieutenants.Init();
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        territory.Init();
        var rival = Object.FindFirstObjectByType<RivalCartelManager>();
        rival.Init();
        rival.AutoAttacksEnabled = false;
        var canvas = Object.FindFirstObjectByType<Canvas>();
        Object.FindFirstObjectByType<ResearchTreeUI>().Init(canvas);
        Object.FindFirstObjectByType<LieutenantUI>().Init(canvas);
        Object.FindFirstObjectByType<RivalThreatUI>().Init(canvas);
        Object.FindFirstObjectByType<BuildingUpgradeUI>().Init(canvas);
        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        roads.Init();
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        fleet.EnsureSpawned();
        var audio = Object.FindFirstObjectByType<GameAudioManager>();
        if (audio != null) audio.Init();
        var saveUi = Object.FindFirstObjectByType<SaveLoadUI>();
        if (saveUi != null) saveUi.Init(canvas);
        var minimap = Object.FindFirstObjectByType<MinimapUI>();
        minimap.Init(canvas);
        var culling = Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null) culling.Init();

        // Modal demo perekaman (diungkap di ringkasan).
        rig.Economy.AddCleanCash(20000);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Valle, 45f, 56f);
        rig.Iso.SnapToDesired();

        int placed = 0;
        float nextPlace = 0.5f;
        int step = 0;
        int vistaVisible = -1, closeCulled = -1, closeVisible = -1;
        string regionCosta = "", regionSierra = "", regionValle = "",
               regionLlanos = "";

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            if (placed < Layout.Length && t >= nextPlace)
            {
                rig.Placement.StartPlacement(
                    rig.Placement.buildingOptions[placed]);
                rig.Placement.MovePreviewTo(Layout[placed]);
                rig.Placement.ConfirmPlacement();
                placed++;
                nextPlace = t + 0.55f;
                if (placed == Layout.Length)
                {
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.DragTo(new Vector3(-114f, 0f, 0f));
                    roads.DragTo(new Vector3(-88f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                }
            }

            if (step == 0 && t >= 3.5f)
            {   // Vista peta penuh.
                rig.Iso.SetDesired(Vector3.zero, 45f, 760f);
                step = 1;
            }
            else if (step == 1 && t >= 7.2f)
            {
                if (culling != null)
                {
                    culling.Refresh();
                    vistaVisible = culling.VisibleProps;
                }
                minimap.TapWorld(Costa); // ketuk minimap: pantai barat
                step = 2;
            }
            else if (step == 2 && t >= 11f)
            {
                regionCosta = minimap.CurrentRegionName;
                minimap.TapWorld(Sierra); // ketuk minimap: ujung timur
                step = 3;
            }
            else if (step == 3 && t >= 15.8f)
            {
                regionSierra = minimap.CurrentRegionName;
                minimap.TapWorld(Valle, 54f); // balik + zoom dekat
                step = 4;
            }
            else if (step == 4 && t >= 20.3f)
            {
                regionValle = minimap.CurrentRegionName;
                if (culling != null)
                {
                    culling.Refresh();
                    closeVisible = culling.VisibleProps;
                    closeCulled = culling.CulledProps;
                }
                step = 5;
            }
            else if (step == 5 && t >= 24.6f)
            {
                regionLlanos = minimap.CurrentRegionName;
                minimap.TapWorld(Valle, 62f);
                step = 6;
            }

            // Seret minimap Valle -> Llanos (22,0 - 24,5 dtk).
            if (t >= 22f && t < 24.5f)
            {
                float f = (t - 22f) / 2.5f;
                f = f * f * (3f - 2f * f);
                minimap.DragWorld(Vector3.Lerp(Valle, Llanos, f));
            }

            rig.Label.text =
                t < 3.5f ? "TAHAP 15 — Minimap interaktif di kanan atas HUD" :
                t < 7.2f ? "Peta raksasa 800x800: 10 wilayah + 3 highway" :
                t < 11f ? "Ketuk minimap: kamera meluncur ke Costa Esmeralda" :
                t < 15.8f ? "Ketuk minimap lagi: Sierra Seca, ujung timur" :
                t < 20.3f ? "Balik Valle Inicial: prop jauh otomatis ter-cull" :
                t < 22f ? "Titik bangunan & truk bergerak di minimap" :
                t < 24.6f ? "Seret minimap: kamera mengikuti ke Llanos" :
                            "Ketuk Valle: pulang. Minimap + culling beres";
            rig.Stats.text =
                minimap.CurrentRegionName +
                "  Zoom " + Mathf.RoundToInt(rig.Iso.DesiredZoom) +
                "  Prop " + (culling != null ? culling.VisibleProps : 0) +
                "/" + (culling != null ? culling.TotalProps : 0) +
                "  Ketuk: " + minimap.TapCount + "x";

            minimap.Tick(dt);
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            PreviewKit.TickWorld(rig, dt);
            rival.Tick(dt);
            lieutenants.Tick(dt);
            if (t >= 2f) fleet.Tick(dt);
            if (audio != null) audio.Tick(dt);
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        Vector3 finalTarget = rig.Iso.DesiredTarget;
        bool ok = minimap.TapCount == 4 &&
                  minimap.DragCount > 30 &&
                  minimap.RegionRectCount == 10 &&
                  minimap.BuildingDotCount >= 4 &&
                  regionCosta == "Costa Esmeralda" &&
                  regionSierra == "Sierra Seca" &&
                  regionValle == "Valle Inicial" &&
                  regionLlanos == "Llanos del Centro" &&
                  Vector3.Distance(finalTarget, Valle) < 1f &&
                  vistaVisible > closeVisible &&
                  closeCulled > 0;
        Debug.Log("RECORD_TAHAP15_OK frames=" + frames +
                  " ok=" + ok +
                  " taps=" + minimap.TapCount +
                  " drags=" + minimap.DragCount +
                  " regionRects=" + minimap.RegionRectCount +
                  " buildingDots=" + minimap.BuildingDotCount +
                  " truckDots=" + minimap.TruckDotCount +
                  " kunjungan=[" + regionCosta + " -> " + regionSierra +
                  " -> " + regionValle + " -> " + regionLlanos + "]" +
                  " finalTarget=" + finalTarget +
                  " vistaVisible=" + vistaVisible +
                  " closeVisible=" + closeVisible +
                  " closeCulled=" + closeCulled +
                  " totalProps=" + (culling != null ? culling.TotalProps : 0) +
                  " clean=" + rig.Economy.CleanCash);
    }
}
