using KnockoutKing.Characters;
using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>Squishes when a fighter next to it gets knocked (replicated, so it plays on every phone).</summary>
    public class BumperBounce : MonoBehaviour
    {
        public Transform Visual;
        public static readonly System.Collections.Generic.List<BumperBounce> All = new();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        float _anim;
        Vector3 _rest;
        void Awake() { if (Visual == null) Visual = transform; _rest = Visual.localScale; Fighter.AnyKnocked += Hit; }
        void OnDestroy() => Fighter.AnyKnocked -= Hit;
        void Hit(Fighter f, Vector3 imp) { Vector3 d = f.transform.position - transform.position; d.y = 0; if (d.sqrMagnitude < 6f) _anim = 1f; }
        void Update()
        {
            _anim = Mathf.MoveTowards(_anim, 0, Time.deltaTime * 4f);
            float s = Mathf.Sin(_anim * Mathf.PI) * 0.2f;
            Visual.localScale = new Vector3(_rest.x * (1 + s), _rest.y * (1 - s), _rest.z * (1 + s));
        }
    }
}
