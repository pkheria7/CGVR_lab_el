using UnityEngine;
using UnityEngine.UIElements;
using VolcanoScope.Core;
using VolcanoScope.Sim;

namespace VolcanoScope.UI
{
    public static class UIColors
    {
        public static readonly Color[] Status =
        {
            new Color(0.353f, 0.663f, 1f),    // AtHome blue
            new Color(0.949f, 0.788f, 0.298f),// Waiting yellow
            new Color(1f, 0.549f, 0.165f),    // Evacuating orange
            new Color(0.298f, 0.816f, 0.490f),// Safe green
            new Color(0.878f, 0.208f, 0.169f) // Stranded red
        };
        public static readonly Color[] Damage =
        {
            new Color(0.55f, 0.58f, 0.62f), new Color(0.949f, 0.788f, 0.298f), new Color(1f, 0.549f, 0.165f), new Color(0.878f, 0.208f, 0.169f)
        };
        public static readonly Color[] Scenario =
        {
            new Color(0.878f, 0.208f, 0.169f), new Color(1f, 0.70f, 0.20f), new Color(0.30f, 0.82f, 0.62f)
        };
        public static readonly Color Lava = new Color(1f, 0.416f, 0.102f);
    }

    /// <summary>Right-dock live dashboard. Every number is read from SimState.</summary>
    public class DashboardPresenter
    {
        readonly Label _time, _total, _phase, _intensity, _run, _warning, _heading, _evacTime, _bldTitle, _top;
        readonly Label[] _r = new Label[5];
        readonly Label[] _b = new Label[4];
        readonly VisualElement _timeFill;
        readonly VisualElement[] _lights = new VisualElement[4];
        readonly Label[] _hzStatus = new Label[4];
        readonly StackedBar _resBar, _bldBar;
        readonly LineChart _chart;
        readonly int[] _resCounts = new int[5];
        int _lastSeriesCount = -1;
        static readonly string[] HazardNames = { "Ashfall", "Lava flow", "Pyroclastic flow", "Tremors" };

        public DashboardPresenter(VisualElement root)
        {
            _top = root.Q<Label>("top-status");
            _time = root.Q<Label>("sim-time");
            _total = root.Q<Label>("sim-total");
            _timeFill = root.Q("time-fill");
            _phase = root.Q<Label>("phase-pill");
            _intensity = root.Q<Label>("intensity-pill");
            _run = root.Q<Label>("state-pill");
            _warning = root.Q<Label>("warning-status");
            _heading = root.Q<Label>("pyro-heading");
            _evacTime = root.Q<Label>("evac-time");
            _bldTitle = root.Q<Label>("bld-title");
            string[] rn = { "r-total", "r-evac", "r-safe", "r-stranded", "r-remaining" };
            for (int i = 0; i < 5; i++) _r[i] = root.Q<Label>(rn[i]);
            for (int i = 0; i < 4; i++) _b[i] = root.Q<Label>("b-" + i);

            var rows = root.Q("hazard-rows");
            for (int h = 0; h < 4; h++)
            {
                var row = new VisualElement(); row.AddToClassList("hazard-row");
                var name = new VisualElement(); name.AddToClassList("hazard-name");
                _lights[h] = new VisualElement(); _lights[h].AddToClassList("light");
                name.Add(_lights[h]); name.Add(new Label(HazardNames[h]));
                _hzStatus[h] = new Label("Inactive"); _hzStatus[h].AddToClassList("hazard-status");
                row.Add(name); row.Add(_hzStatus[h]);
                rows.Add(row);
            }
            _resBar = new StackedBar(root.Q("resident-bar"), new[] { UIColors.Status[3], UIColors.Status[2], UIColors.Status[1], UIColors.Status[0], UIColors.Status[4] });
            _bldBar = new StackedBar(root.Q("building-bar"), UIColors.Damage);
            _chart = new LineChart();
            _chart.series.Add(new LineChart.Series { color = UIColors.Status[3], width = 2.5f });
            root.Q("mini-chart-host").Add(_chart);
        }

        public void Update(SimulationManager sim)
        {
            var s = sim.State; var w = sim.Layout;
            if (s == null) return;
            _top.text = $"{sim.Scenario.shortName} · {sim.Scenario.title} · {s.Intensity} · seed {sim.Settings.Seed}";
            _time.text = $"T = {s.Time:0.0} s";
            _total.text = $"/ {s.Duration:0} s";
            _timeFill.style.width = Length.Percent((float)(s.Time / s.Duration * 100.0));

            bool erupt = s.Phase == EruptionPhase.Eruption;
            _phase.text = erupt ? "ERUPTION" : "PRECURSOR";
            _phase.EnableInClassList("pill-red", erupt); _phase.EnableInClassList("pill-amber", !erupt);
            _intensity.text = s.Intensity.ToString().ToUpperInvariant();
            _run.text = s.Finished ? "FINISHED" : sim.IsPlaying ? $"RUNNING {sim.Clock.Speed:0}×" : "PAUSED";
            _run.EnableInClassList("pill-green", sim.IsPlaying); _run.EnableInClassList("pill-dim", !sim.IsPlaying);

            var st = new[] { HazardModels.AshStatus(s), HazardModels.LavaStatus(s, w), HazardModels.PyroStatus(s), HazardModels.TremorStatus(s) };
            for (int h = 0; h < 4; h++)
            {
                bool enabled = s.HazardEnabled[h];
                var hs = enabled ? st[h] : HazardStatus.Inactive;
                _lights[h].EnableInClassList("disabled", !enabled);
                _lights[h].EnableInClassList("active", enabled && hs == HazardStatus.Active);
                _lights[h].EnableInClassList("arrived", enabled && hs == HazardStatus.ArrivedAtTown);
                string txt;
                if (!enabled) txt = "Disabled";
                else if (h == 3) txt = s.Tremors.Count == 0 ? "Inactive" : (hs == HazardStatus.ArrivedAtTown ? $"SHAKING  M {s.LastTremor.Magnitude:0.0}" : $"Last M {s.LastTremor.Magnitude:0.0} · {s.Tremors.Count} events");
                else if (h == 0) txt = hs == HazardStatus.Inactive ? "Inactive" : $"Arrived · I = {s.AshLevel:0.00}";
                else if (h == 1) txt = hs == HazardStatus.Inactive ? "Inactive" : (hs == HazardStatus.ArrivedAtTown ? $"Arrived at town · {s.LavaFront:0} m" : $"Active · front {s.LavaFront:0} m");
                else txt = hs == HazardStatus.Inactive ? (sim.Profile.pyroEnabled ? "Inactive" : "None at this intensity") : (hs == HazardStatus.ArrivedAtTown ? $"Arrived at town · {s.PyroFront:0} m" : $"Active · front {s.PyroFront:0} m");
                _hzStatus[h].text = txt;
            }
            _heading.text = s.PyroActive && s.HazardEnabled[2] ? $"Pyroclastic heading: SSE (towards the east side of town; sector ±{sim.Profile.pyroHalfAngleDeg:0}°, reach {sim.Profile.pyroReach:0} m)" : "";

            _warning.text = s.WarningIssued ? $"Warning: ISSUED at T = {s.WarningTime:0.0} s" : $"Warning: not issued (scheduled T = {sim.Scenario.warningTime:0} s)";
            _warning.EnableInClassList("issued", s.WarningIssued);

            int total = s.Residents.Length;
            int remaining = total - s.CountSafe - s.CountStranded;
            _r[0].text = total.ToString(); _r[1].text = s.CountEvacuating.ToString(); _r[2].text = s.CountSafe.ToString();
            _r[3].text = s.CountStranded.ToString(); _r[4].text = remaining.ToString();
            _resCounts[0] = s.CountSafe; _resCounts[1] = s.CountEvacuating; _resCounts[2] = s.CountWaiting; _resCounts[3] = s.CountAtHome; _resCounts[4] = s.CountStranded;
            _resBar.Set(_resCounts, total);
            if (s.CountSafe == total) _evacTime.text = $"Evacuation completed at T = {s.LastSafeTime:0.0} s";
            else if (s.Finished) _evacTime.text = $"Evacuation incomplete — {total - s.CountSafe} not safe";
            else _evacTime.text = s.LastSafeTime >= 0 ? $"In progress · last arrival T = {s.LastSafeTime:0.0} s" : "Evacuation completion: —";

            _bldTitle.text = $"Buildings ({s.Buildings.Length})";
            for (int i = 0; i < 4; i++) _b[i].text = s.BuildingStateCounts[i].ToString();
            _bldBar.Set(s.BuildingStateCounts, s.Buildings.Length);

            var series = _chart.series[0];
            if (series.data != s.EvacuatedSeries) { series.data = s.EvacuatedSeries; _lastSeriesCount = -1; }
            if (_lastSeriesCount != s.EvacuatedSeries.Count)
            {
                _lastSeriesCount = s.EvacuatedSeries.Count;
                _chart.maxY = total; _chart.maxX = (float)s.Duration;
                _chart.Refresh();
            }
        }
    }
}
