using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.CameraControl;
using VolcanoScope.UI;
using VolcanoScope.Volcano;

// Agent automation helpers for verification (run with: unity command script run --file AgentScripts/Demo.cs --entry Demo.X)
public static class Demo
{
    public static string Build() { VolcanoScope.EditorTools.VolcanoSceneBuilder.Build(); return "built"; }

    public static string Start(int scenario, float speed)
    {
        var sim = SimulationManager.Instance;
        Object.FindFirstObjectByType<UIController>().ShowHelp(false);
        sim.SelectScenario(scenario);
        sim.SetSpeed(speed);
        sim.Play();
        return Status();
    }

    public static string Cam(int preset) { Object.FindFirstObjectByType<CameraRig>().SnapTo(CameraPresets.ByIndex(preset)); return "cam " + preset; }

    public static string Cutaway(bool on) { Object.FindFirstObjectByType<CutawayController>().SetCutaway(on); return "cutaway " + on; }

    public static string Pause() { SimulationManager.Instance.Pause(); return Status(); }

    public static string RunAll() { var ms = SimulationManager.Instance.RunAllScenariosFast(); return $"runall {ms:0} ms"; }

    public static string Status()
    {
        var s = SimulationManager.Instance.State;
        return $"T={s.Time:0.0} phase={s.Phase} ash={s.AshLevel:0.00} lava={s.LavaFront:0} pyro={s.PyroFront:0} safe={s.CountSafe} evac={s.CountEvacuating} stranded={s.CountStranded} bldg={s.BuildingStateCounts[0]}/{s.BuildingStateCounts[1]}/{s.BuildingStateCounts[2]}/{s.BuildingStateCounts[3]} fps={1f / Time.smoothDeltaTime:0}";
    }
}
public static class Demo2
{
    public static string Select(int building)
    {
        var p = Object.FindFirstObjectByType<Picker>();
        p.SelectBuilding(building);
        return "selected " + building;
    }
    public static string SelectResident(int r) { Object.FindFirstObjectByType<Picker>().SelectResident(r); return "res " + r; }
    public static string FirstCollapsed()
    {
        var s = SimulationManager.Instance.State;
        foreach (var b in s.Buildings) if (b.State == VolcanoScope.Sim.DamageState.Collapsed) return b.Id.ToString();
        return "-1";
    }
    public static string CamAt(float tx, float ty, float tz, float yaw, float pitch, float dist)
    {
        Object.FindFirstObjectByType<CameraRig>().SnapTo(new CameraPreset("x", new Vector3(tx, ty, tz), yaw, pitch, dist));
        return "ok";
    }
}
public static class Demo3
{
    public static string AudioStatus()
    {
        var a = Object.FindFirstObjectByType<VolcanoScope.Audio.AudioView>();
        var sb = new System.Text.StringBuilder($"T={SimulationManager.Instance.State.Time:0} ");
        foreach (var s in a.GetComponentsInChildren<AudioSource>())
            if (s.isPlaying) sb.Append($"{s.name.Replace("Audio_", "")}[{(s.clip ? s.clip.name : "-")} v={s.volume:0.00}] ");
        sb.Append($" listenerVol={AudioListener.volume:0.00}");
        return sb.ToString();
    }
}
