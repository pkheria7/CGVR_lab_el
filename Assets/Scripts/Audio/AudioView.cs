using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Sim;

namespace VolcanoScope.Audio
{
    /// <summary>
    /// Sound design driven only by SimState (it never changes the sim). Loops follow the hazards they belong to
    /// (rumble at the crater, bubbling at the lava front, roar at the pyroclastic front, crowd at the centroid of
    /// evacuees); one-shots fire on sim events (eruption onset, tremors, collapses, warning, arrivals, strandings).
    /// All clips are synthesised by Tools/AudioGen/generate_sounds.py.
    /// </summary>
    public class AudioView : MonoBehaviour, ISimView
    {
        [Header("Volcano clips")]
        public AudioClip eruptionRumbleLoop;
        public AudioClip eruptionBlast;
        public AudioClip lavaBubblingLoop;
        public AudioClip tremorQuake;
        public AudioClip ashWindLoop;
        public AudioClip pyroclasticRoarLoop;
        public AudioClip buildingCollapse;

        [Header("Evacuation clips")]
        public AudioClip sirenLoop;
        public AudioClip warningAlert;
        public AudioClip crowdEvacuationLoop;
        public AudioClip shelterArrivalChime;
        public AudioClip strandedAlarm;

        [Header("Mix")]
        [Range(0, 1)] public float masterVolume = 0.85f;
        public float sirenDuration = 45f;   // sim-seconds the siren sounds after the warning
        public bool Muted { get; private set; }

        AudioSource _rumble, _lava, _ash, _pyro, _siren, _crowd, _ui;
        AudioSource[] _oneShots;
        int _nextOneShot;
        bool _initialised, _paused;

        // event tracking
        EruptionPhase _lastPhase;
        int _lastTremors, _lastSafe, _lastStranded;
        DamageState[] _lastStates;
        float _chimeCooldown, _alarmCooldown;
        bool _warningPlayed;

        void Init()
        {
            if (_initialised) return;
            _rumble = Loop("Rumble", eruptionRumbleLoop, 0.45f, 300f, 4000f);
            _lava = Loop("LavaBubbling", lavaBubblingLoop, 0.9f, 60f, 1800f);
            _ash = Loop("AshWind", ashWindLoop, 0f, 1f, 2f);                 // ambience: 2D
            _pyro = Loop("PyroclasticRoar", pyroclasticRoarLoop, 0.8f, 120f, 3000f);
            _siren = Loop("Siren", sirenLoop, 0.6f, 150f, 3500f);
            _crowd = Loop("Crowd", crowdEvacuationLoop, 0.85f, 60f, 1600f);
            _ui = Source("UI", 0f, 1f, 2f);
            _oneShots = new AudioSource[8];
            for (int i = 0; i < _oneShots.Length; i++) _oneShots[i] = Source("OneShot" + i, 0.8f, 150f, 3500f);
            _initialised = true;
        }

        AudioSource Source(string name, float spatial, float minD, float maxD)
        {
            var go = new GameObject("Audio_" + name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minD;
            s.maxDistance = maxD;
            s.dopplerLevel = 0f;
            s.volume = 0f;
            return s;
        }

        AudioSource Loop(string name, AudioClip clip, float spatial, float minD, float maxD)
        {
            var s = Source(name, spatial, minD, maxD);
            s.clip = clip;
            s.loop = true;
            return s;
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            AudioListener.volume = muted ? 0f : masterVolume;
        }

        public void OnSimReset(SimulationManager sim)
        {
            Init();
            AudioListener.volume = Muted ? 0f : masterVolume;
            foreach (var s in new[] { _rumble, _lava, _ash, _pyro, _siren, _crowd }) { s.Stop(); s.volume = 0f; }
            foreach (var s in _oneShots) s.Stop();
            _ui.Stop();
            var st = sim.State;
            _lastPhase = st.Phase;
            _lastTremors = st.Tremors.Count;
            _lastSafe = st.CountSafe;
            _lastStranded = st.CountStranded;
            _lastStates = new DamageState[st.Buildings.Length];
            _warningPlayed = st.WarningIssued;
            _paused = false;
        }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            if (!_initialised) return;
            var s = sim.State; var p = sim.Profile;
            if (s == null) return;

            // Loops pause with the simulation and resume where they left off.
            bool running = sim.IsPlaying;
            if (!running && !_paused) { PauseLoops(true); _paused = true; }
            else if (running && _paused) { PauseLoops(false); _paused = false; }
            if (!running) return;

            _chimeCooldown -= dt; _alarmCooldown -= dt;
            float lvl = (float)s.Intensity;
            bool erupting = s.Phase == EruptionPhase.Eruption;

            // ---------------- volcano rumble (grows through the precursor, roars during the eruption)
            float precursor = Mathf.Clamp01((float)(s.Time / p.precursorEnd));
            float rumbleTarget = erupting ? 0.55f + 0.15f * lvl : 0.08f + 0.3f * precursor;
            Drive(_rumble, rumbleTarget, dt, 0.5f, new Vector3(0, TerrainHeight.SummitHeight, 0));
            _rumble.pitch = 0.9f + 0.1f * lvl;

            // ---------------- ash: wind and falling ash ambience
            float ash = s.HazardEnabled[(int)HazardType.Ash] ? (float)s.AshLevel : 0f;
            Drive(_ash, ash * 0.55f, dt, 0.4f, Vector3.zero);

            // ---------------- lava: bubbling at the advancing front
            bool lavaOn = s.HazardEnabled[(int)HazardType.Lava] && s.LavaActive && s.LavaFront > 0.5;
            Vector3 lavaPos = Vector3.zero;
            if (lavaOn)
            {
                var fp = sim.Layout.LavaPath.Sample(s.LavaFront);
                lavaPos = new Vector3((float)fp.x, TerrainHeight.Height((float)fp.x, (float)fp.z) + 3f, (float)fp.z);
            }
            Drive(_lava, lavaOn ? 0.75f : 0f, dt, 0.6f, lavaPos);

            // ---------------- pyroclastic flow: roar at the front centre, loudest while advancing
            bool pyroOn = s.HazardEnabled[(int)HazardType.Pyroclastic] && s.PyroActive && s.PyroFront > 1;
            Vector3 pyroPos = Vector3.zero;
            float pyroTarget = 0f;
            if (pyroOn)
            {
                float f = (float)s.PyroFront;
                float px = (float)sim.Layout.PyroDirection.x * f, pz = (float)sim.Layout.PyroDirection.z * f;
                pyroPos = new Vector3(px, TerrainHeight.Height(px, pz) + 20f, pz);
                bool advancing = p.pyroEnabled && f < (float)p.pyroReach - 0.5f;
                float age = (float)(s.Time - s.PyroStartTime);
                pyroTarget = advancing ? 1f : Mathf.Max(0.25f, 1f - (age - (float)(p.pyroReach / p.pyroSpeed)) / 25f);
            }
            Drive(_pyro, pyroTarget, dt, 1.0f, pyroPos);

            // ---------------- siren: from the warning for sirenDuration sim-seconds, from the town centre
            bool sirenOn = s.WarningIssued && s.Time < s.WarningTime + sirenDuration;
            float sirenFade = sirenOn ? Mathf.Clamp01((float)(s.WarningTime + sirenDuration - s.Time) / 6f) : 0f;
            Drive(_siren, 0.7f * sirenFade, dt, 0.8f, new Vector3(0, 30f, 600f));

            // ---------------- crowd: footsteps + murmur at the centroid of people on the move
            int moving = s.CountEvacuating;
            Vector3 centroid = new Vector3(0, 0, 600);
            if (moving > 0)
            {
                double cx = 0, cz = 0;
                foreach (var r in s.Residents) if (r.Status == EvacStatus.Evacuating) { cx += r.Position.x; cz += r.Position.z; }
                cx /= moving; cz /= moving;
                centroid = new Vector3((float)cx, TerrainHeight.Height((float)cx, (float)cz) + 2f, (float)cz);
            }
            Drive(_crowd, Mathf.Clamp01(moving / 18f) * 0.8f, dt, 0.8f, centroid);
            _crowd.pitch = 0.95f + 0.1f * Mathf.Clamp01(moving / 50f);   // more people, more hurried

            // ---------------- one-shot events
            if (_lastPhase == EruptionPhase.Precursor && erupting)
                Play(eruptionBlast, new Vector3(0, TerrainHeight.SummitHeight, 0), 1f, 0.3f);
            _lastPhase = s.Phase;

            while (_lastTremors < s.Tremors.Count)
            {
                var e = s.Tremors[_lastTremors++];
                if (!s.HazardEnabled[(int)HazardType.Tremor]) continue;
                float m = (float)HazardModels.TremorMagnitudeFactor(e.Magnitude);
                Play(tremorQuake, Vector3.zero, 0.35f + 0.65f * m, 0f, 0.9f + 0.2f * (1f - m));
            }

            for (int i = 0; i < s.Buildings.Length && i < _lastStates.Length; i++)
            {
                var b = s.Buildings[i];
                if (b.State == DamageState.Collapsed && _lastStates[i] != DamageState.Collapsed)
                {
                    var pos = new Vector3((float)b.Info.Position.x, TerrainHeight.Height((float)b.Info.Position.x, (float)b.Info.Position.z) + 5f, (float)b.Info.Position.z);
                    Play(buildingCollapse, pos, 1f, 0.85f, Random.Range(0.85f, 1.1f));
                }
                _lastStates[i] = b.State;
            }

            if (s.WarningIssued && !_warningPlayed)
            {
                _warningPlayed = true;
                _ui.PlayOneShot(warningAlert, 0.8f);
            }

            if (s.CountSafe > _lastSafe && _chimeCooldown <= 0f)
            {
                _ui.PlayOneShot(shelterArrivalChime, 0.35f);
                _chimeCooldown = 0.35f;
            }
            _lastSafe = s.CountSafe;

            if (s.CountStranded > _lastStranded && _alarmCooldown <= 0f)
            {
                _ui.PlayOneShot(strandedAlarm, 0.45f);
                _alarmCooldown = 1.2f;
            }
            _lastStranded = s.CountStranded;
        }

        /// <summary>Smoothly drive a loop's volume and position; start/stop it at the edges.</summary>
        void Drive(AudioSource src, float target, float dt, float rate, Vector3 pos)
        {
            if (src.clip == null) return;
            if (target > 0.001f) src.transform.position = pos;
            src.volume = Mathf.MoveTowards(src.volume, target, dt * rate);
            if (src.volume > 0.001f && !src.isPlaying) src.Play();
            else if (src.volume <= 0.001f && src.isPlaying) src.Stop();
        }

        void Play(AudioClip clip, Vector3 pos, float volume, float spatial, float pitch = 1f)
        {
            if (clip == null) return;
            var s = _oneShots[_nextOneShot];
            _nextOneShot = (_nextOneShot + 1) % _oneShots.Length;
            s.transform.position = pos;
            s.spatialBlend = spatial;
            s.pitch = pitch;
            s.clip = clip;
            s.volume = volume;
            s.Play();
        }

        void PauseLoops(bool pause)
        {
            foreach (var s in new[] { _rumble, _lava, _ash, _pyro, _siren, _crowd })
                if (pause) s.Pause(); else s.UnPause();
            foreach (var s in _oneShots) if (pause) s.Pause(); else s.UnPause();
        }
    }
}
