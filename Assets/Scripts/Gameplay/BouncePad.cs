using KnockoutKing.Characters;
using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>Launch pad: the host fires fighters upward; every phone animates the pad from the replicated launch.</summary>
    public class BouncePad : MonoBehaviour
    {
        public Transform Pad;
        public float LaunchSpeed = 17f;
        float _anim;
        Vector3 _padRest;
        public static System.Action<Vector3> OnBounce;

        void Awake() { if (Pad != null) _padRest = Pad.localPosition; Fighter.AnyLaunched += Launched; }
        void OnDestroy() => Fighter.AnyLaunched -= Launched;

        void OnTriggerEnter(Collider other)
        {
            if (!ArenaSync.ObstaclesLive) return;
            var f = other.GetComponentInParent<Fighter>();
            if (f == null || f.IsEliminated) return;
            f.Launch(LaunchSpeed);
        }

        void Launched(Fighter f)
        {
            Vector3 d = f.transform.position - transform.position; d.y = 0;
            if (d.sqrMagnitude > 6f) return;
            _anim = 1f;
            OnBounce?.Invoke(transform.position + Vector3.up * 0.8f);
        }

        void Update()
        {
            if (Pad == null) return;
            _anim = Mathf.MoveTowards(_anim, 0, Time.deltaTime * 4f);
            Pad.localPosition = _padRest + Vector3.up * Mathf.Sin(_anim * Mathf.PI) * 0.35f;
        }
    }
}
