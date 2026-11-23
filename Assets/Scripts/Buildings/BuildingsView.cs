using System.Collections.Generic;
using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Sim;

namespace VolcanoScope.Buildings
{
    /// <summary>Owns all BuildingViews, a pooled debris set and a pooled dust-burst particle system.</summary>
    public class BuildingsView : MonoBehaviour, ISimView
    {
        public MaterialLibrary library;
        public ParticleSystem dust;
        public int builtSeed = int.MinValue;
        public List<BuildingView> views = new List<BuildingView>();
        public int debrisPoolSize = 90;

        class Debris { public Transform t; public Vector3 v; public Vector3 spin; public float groundY; public bool resting; public float age; }
        readonly List<Debris> _debris = new List<Debris>();
        int _nextDebris;
        Transform _debrisRoot;

        public BuildingView Find(int id) => id >= 0 && id < views.Count ? views[id] : null;

        /// <summary>(Re)creates the town's buildings for a layout. Used by the scene builder and at runtime when the seed changes.</summary>
        public void Rebuild(WorldLayout layout, MaterialLibrary lib)
        {
            library = lib;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name == "DustBurst" || c.name == "Debris") continue;
                if (Application.isPlaying) Destroy(c.gameObject); else DestroyImmediate(c.gameObject);
            }
            views.Clear();
            foreach (var b in layout.Buildings) views.Add(BuildingGenerator.Build(b, lib, transform));
            builtSeed = layout.Seed;
        }

        public void EnsureSetup(MaterialLibrary lib)
        {
            dust = ParticleFactory.Ensure(transform, "DustBurst", lib.dust, 2500, Vector3.zero);
            var m = dust.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 10f);
            m.startSize = new ParticleSystem.MinMaxCurve(6f, 14f);
            m.startColor = new Color(0.62f, 0.57f, 0.5f, 1f);
            m.gravityModifier = -0.05f;
            var sh = dust.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 10f;
            var sz = dust.sizeOverLifetime; sz.enabled = true; sz.size = ParticleFactory.Grow(0.5f, 2.2f);
            var col = dust.colorOverLifetime; col.enabled = true; col.color = ParticleFactory.FadeGradient(Color.white, 0.75f, 0.05f, 0.4f);
            var em = dust.emission; em.rateOverTime = 0;
        }

        void EnsureDebrisPool()
        {
            if (_debris.Count > 0) return;
            _debrisRoot = new GameObject("Debris").transform;
            _debrisRoot.SetParent(transform, false);
            for (int i = 0; i < debrisPoolSize; i++)
            {
                var go = new GameObject("Chunk");
                go.transform.SetParent(_debrisRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = library.debrisMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = library.rubble;
                go.SetActive(false);
                _debris.Add(new Debris { t = go.transform });
            }
        }

        public void OnSimReset(SimulationManager sim)
        {
            if (builtSeed != sim.Layout.Seed || views.Count != sim.Layout.Buildings.Count || views.Exists(v => v == null))
                Rebuild(sim.Layout, sim.library);
            EnsureDebrisPool();
            foreach (var v in views) v.ResetVisual();
            foreach (var d in _debris) d.t.gameObject.SetActive(false);
            if (dust) dust.Clear();
        }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State;
            if (s == null) return;
            for (int i = 0; i < views.Count && i < s.Buildings.Length; i++)
            {
                var v = views[i];
                if (v.Tick(s.Buildings[i], dt, out var started))
                {
                    if (started == DamageState.SeverelyDamaged) SpawnDebris(v, 5);
                    else if (started == DamageState.Collapsed) { SpawnDebris(v, 8); DustBurst(v.transform.position); }
                }
            }
            StepDebris(dt);
        }

        void SpawnDebris(BuildingView v, int n)
        {
            EnsureDebrisPool();
            var info = SimulationManager.Instance.Layout.Buildings[v.buildingId];
            for (int k = 0; k < n; k++)
            {
                var d = _debris[_nextDebris];
                _nextDebris = (_nextDebris + 1) % _debris.Count;
                var top = v.transform.position + Vector3.up * (float)info.Height * Random.Range(0.4f, 0.9f);
                d.t.position = top + new Vector3(Random.Range(-1f, 1f) * (float)info.Width * 0.4f, 0, Random.Range(-1f, 1f) * (float)info.Depth * 0.4f);
                d.t.localScale = Vector3.one * Random.Range(0.8f, 2.2f);
                d.t.rotation = Random.rotation;
                d.v = new Vector3(Random.Range(-6f, 6f), Random.Range(2f, 7f), Random.Range(-6f, 6f));
                d.spin = Random.insideUnitSphere * 220f;
                d.groundY = v.transform.position.y + 0.5f;
                d.resting = false; d.age = 0;
                d.t.gameObject.SetActive(true);
            }
        }

        void StepDebris(float dt)
        {
            for (int i = 0; i < _debris.Count; i++)
            {
                var d = _debris[i];
                if (d.resting || !d.t.gameObject.activeSelf) continue;
                d.age += dt;
                d.v += Physics.gravity * dt;
                var p = d.t.position + d.v * dt;
                if (p.y <= d.groundY) { p.y = d.groundY; d.v = Vector3.zero; d.resting = true; }
                d.t.position = p;
                d.t.Rotate(d.spin * dt, Space.World);
            }
        }

        void DustBurst(Vector3 pos)
        {
            if (!dust) return;
            var ep = new ParticleSystem.EmitParams { position = pos + Vector3.up * 4f, applyShapeToPosition = true };
            dust.Emit(ep, Mathf.RoundToInt(70 * VisualQuality.ParticleMultiplier));
        }

        public void Shake(float amp, float duration)
        {
            foreach (var v in views) v.Shake(amp, duration);
        }

        public int ParticleCount => ParticleFactory.Count(dust);
    }
}
