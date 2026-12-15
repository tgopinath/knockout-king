using KnockoutKing.Characters;
using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>Tile that shakes when stood on, drops away, then comes back. State comes from ArenaSync's trigger tick.</summary>
    public class FallingTile : MonoBehaviour
    {
        public float ShakeTime = 0.7f;
        public float FallTime = 1.5f;
        public float RespawnTime = 4f;
        [HideInInspector] public int Index = -1;
        public float CycleTime => ShakeTime + FallTime + RespawnTime;

        Vector3 _rest;
        Collider[] _solids;
        Renderer[] _renderers;
        bool _solid = true, _visible = true;

        void Awake()
        {
            _rest = transform.position;
            _solids = System.Array.FindAll(GetComponentsInChildren<Collider>(), c => !c.isTrigger);
            _renderers = GetComponentsInChildren<Renderer>();
        }

        void OnTriggerStay(Collider other)
        {
            if (!ArenaSync.ObstaclesLive || ArenaSync.Instance == null) return;
            if (other.GetComponentInParent<Fighter>() == null) return;
            ArenaSync.Instance.TriggerTile(Index);
        }

        /// <summary>elapsed &lt; 0 = idle.</summary>
        public void Pose(float elapsed)
        {
            Vector3 pos = _rest; bool solid = true, visible = true;
            if (elapsed >= 0 && elapsed < CycleTime)
            {
                if (elapsed < ShakeTime)
                    pos = _rest + new Vector3(Mathf.Sin(elapsed * 70f), 0, Mathf.Cos(elapsed * 63f)) * 0.05f;
                else if (elapsed < ShakeTime + FallTime)
                {
                    float t = elapsed - ShakeTime;
                    pos = _rest + Vector3.down * (9f * t * t);
                    solid = t <= 0.25f;
                }
                else { solid = false; visible = false; }
            }
            transform.position = pos;
            if (solid != _solid) { _solid = solid; foreach (var c in _solids) c.enabled = solid; }
            if (visible != _visible) { _visible = visible; foreach (var r in _renderers) r.enabled = visible; }
        }
    }
}
