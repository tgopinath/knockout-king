using System.Linq;
using Fusion;
using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>
    /// Keeps the arena's moving parts identical on every phone: spinners, discs and hammers are posed from network time
    /// (no per-device drift), falling tiles from the tick the host saw someone step on them.
    /// Obstacle triggers only act on the host; their visual reactions follow replicated fighter events.
    /// </summary>
    public class ArenaSync : NetworkBehaviour
    {
        public static ArenaSync Instance { get; private set; }

        /// <summary>True on the host (and offline). Obstacles only push fighters where this is true.</summary>
        public static bool HasAuthority => Instance == null || Instance.Runner == null || Instance.Runner.IsServer;

        /// <summary>Obstacles push fighters only on the host and only while a round is being played (not during countdown).</summary>
        public static bool ObstaclesLive => HasAuthority && MatchManager.Instance != null && MatchManager.Instance.IsPlaying;

        [Networked, Capacity(16)] public NetworkArray<int> TileTicks => default;

        Rotator[] _rotators;
        Pendulum[] _pendulums;
        FallingTile[] _tiles;
        static int _posedTick = -1;
        static NetworkRunner _posedRunner;

        void Awake()
        {
            Instance = this;
            _rotators = FindObjectsByType<Rotator>(FindObjectsSortMode.None);
            _pendulums = FindObjectsByType<Pendulum>(FindObjectsSortMode.None);
            _tiles = FindObjectsByType<FallingTile>(FindObjectsSortMode.None)
                .OrderBy(t => t.transform.position.x).ThenBy(t => t.transform.position.z).ToArray();
            for (int i = 0; i < _tiles.Length; i++) _tiles[i].Index = i;
        }

        void OnDestroy() { if (Instance == this) Instance = null; _posedTick = -1; }

        /// <summary>Pose all obstacles for the tick being simulated (idempotent per tick). Called by fighters before they move.</summary>
        public static void PoseForTick(NetworkRunner runner)
        {
            var a = Instance;
            if (a == null || a.Object == null || !a.Object.IsValid) return;
            int tick = runner.Tick;
            if (tick == _posedTick && runner == _posedRunner) return;
            _posedTick = tick; _posedRunner = runner;
            a.PoseAll(tick * runner.DeltaTime, tick);
            Physics.SyncTransforms();
        }

        public override void FixedUpdateNetwork() => PoseForTick(Runner);

        public override void Render() => PoseAll(Runner.LocalRenderTime, Runner.LocalRenderTime / Runner.DeltaTime);

        void PoseAll(float time, float tick)
        {
            foreach (var r in _rotators) r.Pose(time);
            foreach (var p in _pendulums) p.Pose(time);
            for (int i = 0; i < _tiles.Length; i++)
            {
                int t0 = TileTicks[i];
                _tiles[i].Pose(t0 == 0 ? -1f : (tick - t0) * Runner.DeltaTime);
            }
        }

        /// <summary>Host: someone stood on tile i.</summary>
        public void TriggerTile(int i)
        {
            if (!HasStateAuthority || i < 0 || i >= _tiles.Length) return;
            int t0 = TileTicks[i];
            float elapsed = t0 == 0 ? float.MaxValue : (Runner.Tick - t0) * Runner.DeltaTime;
            if (elapsed < _tiles[i].CycleTime) return; // already shaking / falling / gone
            TileTicks.Set(i, Runner.Tick);
        }
    }
}
