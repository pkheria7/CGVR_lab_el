using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using VolcanoScope.Core;
using VolcanoScope.Sim;

namespace VolcanoScope.UI
{
    /// <summary>Bottom drawer: grouped bars per metric, overlaid evacuated-over-time lines, and a generated explanation.</summary>
    public class ComparisonPresenter
    {
        readonly VisualElement _drawer;
        readonly BarGroup _evac, _stranded, _damaged, _collapsed, _time;
        readonly LineChart _chart;
        readonly Label _explain, _meta;
        public bool IsOpen => _drawer.ClassListContains("open");

        public ComparisonPresenter(VisualElement root)
        {
            _drawer = root.Q("drawer");
            _explain = root.Q<Label>("explain");
            _meta = root.Q<Label>("cmp-meta");
            var groups = root.Q("bar-groups");
            _evac = new BarGroup("Evacuated", UIColors.Scenario);
            _stranded = new BarGroup("Stranded", UIColors.Scenario);
            _damaged = new BarGroup("Buildings damaged (any)", UIColors.Scenario);
            _collapsed = new BarGroup("Collapsed", UIColors.Scenario);
            _time = new BarGroup("Evacuation time (s)  — = not all reached", UIColors.Scenario);
            groups.Add(_evac); groups.Add(_stranded); groups.Add(_damaged); groups.Add(_collapsed); groups.Add(_time);
            _chart = new LineChart();
            for (int i = 0; i < 3; i++) _chart.series.Add(new LineChart.Series { color = UIColors.Scenario[i], width = 2.5f });
            root.Q("cmp-chart-host").Add(_chart);
            var legend = root.Q("cmp-legend");
            string[] names = { "S1 Limited", "S2 Early warning", "S3 Warning + infra" };
            for (int i = 0; i < 3; i++)
            {
                var item = new VisualElement(); item.AddToClassList("legend-item");
                var sw = new VisualElement(); sw.AddToClassList("legend-swatch"); sw.style.backgroundColor = UIColors.Scenario[i];
                var l = new Label(names[i]); l.AddToClassList("muted");
                item.Add(sw); item.Add(l); legend.Add(item);
            }
        }

        public void SetOpen(bool open) { _drawer.EnableInClassList("open", open); }
        public void Toggle() => SetOpen(!IsOpen);

        public void Refresh(SimulationManager sim)
        {
            var res = new ScenarioResult[3];
            for (int i = 0; i < 3; i++) sim.Results.TryGetValue(i + 1, out res[i]);
            float[] v = new float[3]; string[] t = new string[3];
            int total = sim.State.Residents.Length, bTotal = sim.State.Buildings.Length;

            Fill(res, v, t, r => r.evacuated, r => r.evacuated.ToString()); _evac.Set(v, t, total);
            Fill(res, v, t, r => r.stranded, r => r.stranded.ToString()); _stranded.Set(v, t, total);
            Fill(res, v, t, r => r.damagedAnyLevel, r => r.damagedAnyLevel.ToString()); _damaged.Set(v, t, bTotal);
            Fill(res, v, t, r => r.collapsed, r => r.collapsed.ToString()); _collapsed.Set(v, t, Mathf.Max(1, MaxOf(res, r => r.collapsed)));
            Fill(res, v, t, r => r.evacuationComplete ? (float)r.evacuationCompletionTime : (float)sim.Settings.Duration,
                r => r.evacuationComplete ? r.evacuationCompletionTime.ToString("0") : "—");
            _time.Set(v, t, (float)sim.Settings.Duration);

            for (int i = 0; i < 3; i++) _chart.series[i].data = res[i] != null ? res[i].evacuatedSeries : new List<int>();
            _chart.maxY = total; _chart.maxX = (float)sim.Settings.Duration;
            _chart.Refresh();

            int count = 0; string intensity = null; bool mixed = false;
            foreach (var r in res) if (r != null) { count++; if (intensity == null) intensity = r.intensity; else if (intensity != r.intensity) mixed = true; }
            _meta.text = count == 0 ? "No runs yet — finish a run or use Run All Scenarios (fast)" :
                $"{count}/3 scenarios · seed {sim.Settings.Seed} · intensity {(mixed ? "MIXED (not a fair comparison)" : intensity)}";
            _explain.text = Explain(res);
        }

        static int MaxOf(ScenarioResult[] res, System.Func<ScenarioResult, int> f)
        {
            int m = 0; foreach (var r in res) if (r != null) m = Mathf.Max(m, f(r)); return m;
        }

        static void Fill(ScenarioResult[] res, float[] v, string[] t, System.Func<ScenarioResult, float> val, System.Func<ScenarioResult, string> txt)
        {
            for (int i = 0; i < 3; i++)
            {
                if (res[i] == null) { v[i] = -1; t[i] = ""; }
                else { v[i] = val(res[i]); t[i] = txt(res[i]); }
            }
        }

        /// <summary>Explanation sentence built only from the stored numbers.</summary>
        public static string Explain(ScenarioResult[] r)
        {
            var sb = new StringBuilder();
            var s1 = r[0]; var s2 = r[1]; var s3 = r[2];
            if (s1 != null && s2 != null)
            {
                int d = s2.evacuated - s1.evacuated;
                sb.Append(d > 0 ? $"Early warning saved {d} more residents than Limited Preparedness ({s2.evacuated} vs {s1.evacuated} evacuated). "
                                : d < 0 ? $"Early warning evacuated {-d} fewer residents than Limited Preparedness. " : "Early warning alone did not change the number evacuated. ");
            }
            if (s2 != null && s3 != null)
            {
                int d = s3.evacuated - s2.evacuated;
                if (d != 0) sb.Append($"Adding infrastructure (third shelter, east bridge, managed routing, faster movement) evacuated {d} {(d > 0 ? "more" : "fewer")} than early warning alone. ");
                if (s3.evacuationComplete) sb.Append($"S3 finished evacuating at T = {s3.evacuationCompletionTime:0} s. ");
            }
            var baseRun = s1 ?? s2;
            if (baseRun != null && s3 != null)
            {
                int c = baseRun.collapsed - s3.collapsed;
                int dmg = baseRun.damagedAnyLevel - s3.damagedAnyLevel;
                sb.Append(c > 0 ? $"Reinforced buildings prevented {c} collapse{(c == 1 ? "" : "s")}" : "Reinforcement did not change the number of collapses");
                sb.Append(dmg != 0 ? $" and {Mathf.Abs(dmg)} {(dmg > 0 ? "fewer" : "more")} buildings were damaged." : ".");
            }
            if (sb.Length == 0)
                sb.Append(r[0] == null && r[1] == null && r[2] == null ? "Run scenarios to compare outcomes." : "Run more scenarios to compare them.");
            return sb.ToString().Trim();
        }
    }
}
