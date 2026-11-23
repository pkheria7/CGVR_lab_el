using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace VolcanoScope.UI
{
    /// <summary>Vector line chart drawn with Painter2D in generateVisualContent (no chart dependencies).</summary>
    public class LineChart : VisualElement
    {
        public class Series { public Color color; public List<int> data = new List<int>(); public float width = 2f; public bool dashed; }
        public readonly List<Series> series = new List<Series>();
        public float maxX = 240f;     // seconds
        public float sampleInterval = 2f;
        public float maxY = 50f;
        readonly Label[] _yLabels = new Label[3];
        readonly Label[] _xLabels = new Label[3];

        public LineChart()
        {
            style.flexGrow = 1;
            generateVisualContent += Draw;
            for (int i = 0; i < 3; i++)
            {
                _yLabels[i] = new Label { pickingMode = PickingMode.Ignore }; _yLabels[i].AddToClassList("axis-label"); Add(_yLabels[i]);
                _xLabels[i] = new Label { pickingMode = PickingMode.Ignore }; _xLabels[i].AddToClassList("axis-label"); Add(_xLabels[i]);
            }
            RegisterCallback<GeometryChangedEvent>(_ => LayoutLabels());
        }

        const float PadL = 24f, PadB = 14f, PadT = 4f, PadR = 4f;

        void LayoutLabels()
        {
            var r = contentRect;
            for (int i = 0; i < 3; i++)
            {
                float fy = i / 2f;
                _yLabels[i].text = Mathf.RoundToInt(maxY * fy).ToString();
                _yLabels[i].style.left = 0; _yLabels[i].style.top = PadT + (1 - fy) * (r.height - PadT - PadB) - 7;
                float fx = i / 2f;
                _xLabels[i].text = Mathf.RoundToInt(maxX * fx) + "s";
                _xLabels[i].style.left = PadL + fx * (r.width - PadL - PadR) - (i == 2 ? 22 : i == 1 ? 10 : 0);
                _xLabels[i].style.top = r.height - PadB + 1;
            }
        }

        public void Refresh() { LayoutLabels(); MarkDirtyRepaint(); }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width < 10 || r.height < 10) return;
            var p = mgc.painter2D;
            float x0 = PadL, x1 = r.width - PadR, y0 = PadT, y1 = r.height - PadB;
            // grid
            p.strokeColor = new Color(1, 1, 1, 0.08f);
            p.lineWidth = 1f;
            for (int i = 0; i <= 4; i++)
            {
                float y = Mathf.Lerp(y1, y0, i / 4f);
                p.BeginPath(); p.MoveTo(new Vector2(x0, y)); p.LineTo(new Vector2(x1, y)); p.Stroke();
            }
            p.strokeColor = new Color(1, 1, 1, 0.25f);
            p.BeginPath(); p.MoveTo(new Vector2(x0, y0)); p.LineTo(new Vector2(x0, y1)); p.LineTo(new Vector2(x1, y1)); p.Stroke();

            foreach (var s in series)
            {
                if (s.data.Count < 2) continue;
                p.strokeColor = s.color;
                p.lineWidth = s.width;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                for (int i = 0; i < s.data.Count; i++)
                {
                    float x = Mathf.Lerp(x0, x1, Mathf.Clamp01(i * sampleInterval / maxX));
                    float y = Mathf.Lerp(y1, y0, Mathf.Clamp01(s.data[i] / Mathf.Max(1f, maxY)));
                    if (i == 0) p.MoveTo(new Vector2(x, y)); else p.LineTo(new Vector2(x, y));
                }
                p.Stroke();
                // filled area under the first series for readability
                if (series.Count == 1)
                {
                    p.fillColor = new Color(s.color.r, s.color.g, s.color.b, 0.15f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(x0, y1));
                    for (int i = 0; i < s.data.Count; i++)
                        p.LineTo(new Vector2(Mathf.Lerp(x0, x1, Mathf.Clamp01(i * sampleInterval / maxX)), Mathf.Lerp(y1, y0, Mathf.Clamp01(s.data[i] / Mathf.Max(1f, maxY)))));
                    p.LineTo(new Vector2(Mathf.Lerp(x0, x1, Mathf.Clamp01((s.data.Count - 1) * sampleInterval / maxX)), y1));
                    p.ClosePath();
                    p.Fill();
                }
            }
        }
    }

    /// <summary>One metric with one bar per scenario; bar heights are percentages of the group maximum.</summary>
    public class BarGroup : VisualElement
    {
        readonly VisualElement[] _fills = new VisualElement[3];
        readonly Label[] _values = new Label[3];
        readonly Label[] _missing = new Label[3];

        public BarGroup(string title, Color[] colors)
        {
            AddToClassList("bar-group");
            var t = new Label(title); t.AddToClassList("bar-group-title"); Add(t);
            var bars = new VisualElement(); bars.AddToClassList("bars"); Add(bars);
            for (int i = 0; i < 3; i++)
            {
                var col = new VisualElement(); col.AddToClassList("bar-col");
                _values[i] = new Label("–"); _values[i].AddToClassList("bar-value");
                var track = new VisualElement(); track.AddToClassList("bar-track");
                _fills[i] = new VisualElement(); _fills[i].AddToClassList("bar-fill");
                _fills[i].style.backgroundColor = colors[i];
                _missing[i] = new Label("not run yet"); _missing[i].AddToClassList("bar-missing");
                track.Add(_missing[i]);
                track.Add(_fills[i]);
                var lbl = new Label("S" + (i + 1)); lbl.AddToClassList("bar-label");
                col.Add(_values[i]); col.Add(track); col.Add(lbl);
                bars.Add(col);
            }
        }

        /// <summary>values[i] &lt; 0 means "not run yet". text[i] overrides the printed value.</summary>
        public void Set(float[] values, string[] text, float max)
        {
            for (int i = 0; i < 3; i++)
            {
                bool has = values[i] >= 0;
                _missing[i].style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
                _fills[i].style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
                _fills[i].style.height = Length.Percent(has ? Mathf.Clamp(values[i] / Mathf.Max(1e-3f, max) * 100f, 1.5f, 100f) : 0f);
                _values[i].text = has ? text[i] : "–";
            }
        }
    }

    /// <summary>Horizontal stacked bar made of VisualElements sized by percentage.</summary>
    public class StackedBar
    {
        readonly VisualElement[] _segs;
        public StackedBar(VisualElement host, Color[] colors)
        {
            _segs = new VisualElement[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                _segs[i] = new VisualElement();
                _segs[i].AddToClassList("seg-fill");
                _segs[i].style.backgroundColor = colors[i];
                _segs[i].style.width = Length.Percent(0);
                host.Add(_segs[i]);
            }
        }

        public void Set(int[] counts, int total)
        {
            for (int i = 0; i < _segs.Length; i++)
                _segs[i].style.width = Length.Percent(total > 0 ? counts[i] * 100f / total : 0f);
        }
    }
}
