using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

/// <summary>Verifikasi cepat orientasi banner markas Tahap 42.</summary>
public static class VerifyTahap42Banner
{
    public static void Run()
    {
        var rig = PreviewKit.Open("tahap42verify");
        var branding =
            Object.FindFirstObjectByType<CartelBrandingSystem>();
        branding.Init();
        branding.ResetBranding();
        foreach (var option in rig.Placement.buildingOptions)
        {
            var bb = option.GetComponent<BuildingBase>();
            if (bb == null || bb.buildingName != "Laundromat")
                continue;
            rig.Placement.StartPlacement(option);
            rig.Placement.MovePreviewTo(new Vector3(-86f, 0f, 16f));
            rig.Placement.ConfirmPlacement();
            break;
        }
        branding.SetName("Kartel El Faro");
        branding.RefreshBranding();
        var hq = branding.Headquarters;
        var bounds = new Bounds(hq.transform.position, Vector3.zero);
        bool any = false;
        foreach (var r in hq.GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponent<TextMesh>() != null) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        rig.Iso.SetDesired(new Vector3(-86f, 0f, 4f), 0f, 64f);
        rig.Iso.SnapToDesired();
        Debug.Log("VERIFY42 hqPos=" + hq.transform.position +
                  " hqRotY=" + hq.transform.eulerAngles.y +
                  " boundsCenter=" + bounds.center +
                  " boundsSize=" + bounds.size +
                  " boundsMin=" + bounds.min +
                  " boundsMax=" + bounds.max +
                  " camPos=" + rig.Cam.transform.position +
                  " banner=" + branding.BannerVisible);
        PreviewKit.Capture(rig, 0);
        PreviewKit.Close(rig);
    }
}
