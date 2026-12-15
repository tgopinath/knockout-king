using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using KnockoutKing.Characters;
using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>
    /// Round flow, run by the host: (online) wait for players → countdown → fight → last fighter standing is the
    /// Knockout King → results → next round. Each human gets a fighter; bots fill the arena to six.
    /// Phase, timer and winner are networked; every phone keeps a local list of fighters for HUD/camera/VFX.
    /// Offline play runs the same code in Fusion Single mode.
    /// </summary>
    public class MatchManager : NetworkBehaviour, IPlayerJoined, IPlayerLeft
    {
        public static MatchManager Instance { get; private set; }

        public enum Phase { Waiting, Countdown, Playing, Results }

        public NetworkFighter PlayerPrefab;      // colour of the first human
        public NetworkFighter[] BotPrefabs;      // the other five colours
        public Transform[] SpawnPoints;
        public int ArenaSize = 6;
        public float WaitSeconds = 8f;
        public float CountdownSeconds = 3f;
        public float ResultsSeconds = 6f;
        public float KillHeight = -12f;
        public Vector3 ArenaCentre;

        [Networked] public Phase State { get; set; }
        [Networked] public TickTimer Timer { get; set; }
        [Networked] public NetworkId WinnerId { get; set; }
        [Networked] public int Round { get; set; }

        public bool IsReady => Object != null && Object.IsValid;
        public float CountdownLeft => IsReady ? (Timer.RemainingTime(Runner) ?? 0f) : 0f;
        public Fighter Player => _fighters.FirstOrDefault(f => f != null && f.IsLocalPlayer);
        public Fighter Winner { get; private set; }
        public int PlayerPlace { get; private set; }
        public bool IsPlaying => IsReady && State == Phase.Playing;
        public IReadOnlyList<Fighter> Fighters => _fighters;
        public int AliveCount => _fighters.Count(f => f != null && !f.IsEliminated);
        public int HumanCount => Runner != null ? Runner.ActivePlayers.Count() : 1;
        public bool IsHost => Runner != null && Runner.IsServer;

        public event Action<Fighter> FighterSpawned;
        public event Action<Fighter> FighterEliminated;
        public event Action<Fighter> RoundWon;

        static readonly List<Fighter> _fighters = new();
        static readonly string[] BotNames = { "Bonk", "Wobble", "Biff", "Thud", "Pow", "Zippy", "Kaboom", "Squish" };
        Phase _lastPhase = (Phase)(-1);
        int _lastRound = -1;
        bool _restartRequested;

        void Awake()
        {
            Instance = this;
            Fighter.KillHeight = KillHeight;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _fighters.Clear();
        }

        // -------------------------------------------------------------- fighter registry (every peer)
        public static void Register(NetworkFighter nf)
        {
            if (!_fighters.Contains(nf.Fighter)) _fighters.Add(nf.Fighter);
            nf.Fighter.Eliminated += OnFighterEliminated;
            if (Instance != null) Instance.FighterSpawned?.Invoke(nf.Fighter);
        }

        public static void Unregister(NetworkFighter nf)
        {
            nf.Fighter.Eliminated -= OnFighterEliminated;
            _fighters.Remove(nf.Fighter);
        }

        static void OnFighterEliminated(Fighter f)
        {
            var m = Instance;
            if (m == null) return;
            if (f.IsLocalPlayer) m.PlayerPlace = m.AliveCount + 1;
            m.FighterEliminated?.Invoke(f);
        }

        // -------------------------------------------------------------- host
        public override void Spawned()
        {
            if (!HasStateAuthority) return;
            if (Runner.IsSinglePlayer) StartRound();
            else { State = Phase.Waiting; Timer = TickTimer.CreateFromSeconds(Runner, WaitSeconds); }
        }

        public void PlayerJoined(PlayerRef player)
        {
            if (!HasStateAuthority) return;
            Debug.Log($"[KK] Player joined: {player} (humans now {HumanCount})");
        }

        public void PlayerLeft(PlayerRef player)
        {
            if (!HasStateAuthority) return;
            Debug.Log($"[KK] Player left: {player}");
            // their fighter keeps playing as a bot until the round ends
            foreach (var f in _fighters)
                if (f != null && f.Net != null && f.Net.Object.InputAuthority == player)
                {
                    f.Net.Object.RemoveInputAuthority();
                    f.Net.MakeBot(0.5f);
                }
        }

        /// <summary>Host: start the next round now (Play again button).</summary>
        public void RequestRestart() { if (HasStateAuthority) _restartRequested = true; }

        void StartRound()
        {
            foreach (var f in _fighters.ToArray())
                if (f != null && f.Net != null) Runner.Despawn(f.Net.Object);

            var spawns = SpawnPoints.Take(6).OrderBy(_ => UnityEngine.Random.value).ToList();
            var prefabs = new[] { PlayerPrefab }.Concat(BotPrefabs).ToList();
            int slot = 0;

            foreach (var p in Runner.ActivePlayers.OrderBy(p => p.RawEncoded))
            {
                if (slot >= ArenaSize) break;
                Spawn(prefabs[slot % prefabs.Count], spawns[slot % spawns.Count], p, $"Player {slot + 1}", false, slot);
                slot++;
            }
            int bot = 0;
            while (slot < ArenaSize)
            {
                Spawn(prefabs[slot % prefabs.Count], spawns[slot % spawns.Count], PlayerRef.None, BotNames[bot++ % BotNames.Length], true, slot);
                slot++;
            }

            WinnerId = default;
            Round++;
            State = Phase.Countdown;
            Timer = TickTimer.CreateFromSeconds(Runner, CountdownSeconds);
            Debug.Log($"[KK] Round {Round}: {HumanCount} player(s) + {ArenaSize - Mathf.Min(HumanCount, ArenaSize)} bot(s)");
        }

        void Spawn(NetworkFighter prefab, Transform at, PlayerRef owner, string name, bool bot, int slot)
        {
            Vector3 face = ArenaCentre - at.position; face.y = 0;
            var rot = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : at.rotation;
            PlayerRef? input = owner == PlayerRef.None ? null : owner;
            Runner.Spawn(prefab, at.position, rot, input, (r, o) =>
            {
                var nf = o.GetComponent<NetworkFighter>();
                nf.Name = name; nf.IsBot = bot; nf.Slot = slot;
                nf.State = default;
            });
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;
            switch (State)
            {
                case Phase.Waiting:
                    if ((Timer.ExpiredOrNotRunning(Runner) && HumanCount >= KnockoutKing.Net.NetSession.RequiredHumans) || HumanCount >= ArenaSize) StartRound();
                    break;
                case Phase.Countdown:
                    if (Timer.Expired(Runner)) State = Phase.Playing;
                    break;
                case Phase.Playing:
                    if (AliveCount <= 1)
                    {
                        var w = _fighters.FirstOrDefault(f => f != null && !f.IsEliminated);
                        WinnerId = w != null ? w.Net.Object.Id : default;
                        State = Phase.Results;
                        Timer = TickTimer.CreateFromSeconds(Runner, ResultsSeconds);
                        Debug.Log($"[KK] Round {Round} winner: {(w != null ? w.Net.Name.ToString() : "none")}");
                    }
                    break;
                case Phase.Results:
                    if (_restartRequested || (!Runner.IsSinglePlayer && Timer.Expired(Runner))) { _restartRequested = false; StartRound(); }
                    break;
            }
        }

        // -------------------------------------------------------------- every peer
        public override void Render()
        {
            if (Round != _lastRound) { _lastRound = Round; Winner = null; PlayerPlace = 0; }
            if (State == _lastPhase) return;
            _lastPhase = State;
            if (State != Phase.Results) return;
            Winner = null;
            if (WinnerId.IsValid && Runner.TryFindObject(WinnerId, out var wo)) Winner = wo.GetComponent<Fighter>();
            if (Winner != null && Winner.IsLocalPlayer) PlayerPlace = 1;
            if (Winner != null)
            {
                var anim = Winner.GetComponentInChildren<FighterAnimator>();
                if (anim != null) anim.PlayVictory();
            }
            RoundWon?.Invoke(Winner);
        }

        public Fighter NearestOpponent(Fighter self)
        {
            Fighter best = null; float bestD = float.MaxValue;
            foreach (var f in _fighters)
            {
                if (f == null || f == self || f.IsEliminated) continue;
                float d = (f.transform.position - self.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }
    }
}
