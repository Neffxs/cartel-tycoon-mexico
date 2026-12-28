using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>HUD saldo Clean/Dirty, bar Heat, dan banner raid polisi.</summary>
    public class TycoonHUDManager : MonoBehaviour
    {
        public Text cleanCashText;
        public Text dirtyCashText;
        public Text heatText;
        public Image heatFill;
        public GameObject raidBanner;
        public Text raidBannerText;

        EconomyAndHeatManager _economy;
        // Cache nilai terakhir: Refresh dipicu event ekonomi dan
        // selama raid Tick ekonomi menembak event TIAP FRAME;
        // teks hanya diformat/di-set bila nilainya berubah.
        int _lastClean = int.MinValue;
        int _lastDirty = int.MinValue;
        int _lastHeat = int.MinValue;
        float _lastHeatFill = -1f;
        int _lastRaidSeconds = int.MinValue;
        bool? _lastRaidShown;

        void Start() => Bind(EconomyAndHeatManager.Instance);

        public void Bind(EconomyAndHeatManager economy)
        {
            if (_economy != null) _economy.OnEconomyChanged -= Refresh;
            _economy = economy;
            if (_economy != null) _economy.OnEconomyChanged += Refresh;
            Refresh();
        }

        public void Refresh()
        {
            if (_economy == null) return;
            if (cleanCashText != null &&
                _economy.CleanCash != _lastClean)
            {
                _lastClean = _economy.CleanCash;
                cleanCashText.text = "Clean: $" +
                    _lastClean.ToString("N0");
            }
            int dirty = _economy.TotalDirtyCash;
            if (dirtyCashText != null && dirty != _lastDirty)
            {
                // Tahap 18: total termasuk tas uang di brankas + konvoi.
                _lastDirty = dirty;
                dirtyCashText.text = "Dirty: $" +
                    dirty.ToString("N0");
            }
            int heat = Mathf.RoundToInt(_economy.GlobalHeat);
            if (heatText != null && heat != _lastHeat)
            {
                _lastHeat = heat;
                heatText.text = "Heat: " + heat + "/100";
            }
            float heatFillValue = _economy.GlobalHeat / 100f;
            if (heatFill != null &&
                Mathf.Abs(heatFillValue - _lastHeatFill) > 0.001f)
            {
                _lastHeatFill = heatFillValue;
                heatFill.fillAmount = heatFillValue;
                heatFill.color = Color.Lerp(new Color(0.2f, 0.8f, 0.3f),
                    new Color(0.9f, 0.15f, 0.15f), heatFillValue);
            }
            float remaining = _economy.RaidSecondsRemaining;
            bool raidShown = remaining > 0f;
            if (raidBanner != null && raidShown != _lastRaidShown)
            {
                _lastRaidShown = raidShown;
                raidBanner.SetActive(raidShown);
            }
            int raidSeconds = Mathf.CeilToInt(remaining);
            if (raidBannerText != null && raidShown &&
                raidSeconds != _lastRaidSeconds)
            {
                _lastRaidSeconds = raidSeconds;
                raidBannerText.text = "RAID POLISI! Ditutup " +
                    raidSeconds + " dtk";
            }
        }
    }
}
