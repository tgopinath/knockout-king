using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>Third-person follow camera from a fixed high angle (readable on phones, no camera stick needed).</summary>
    public class FollowCamera : MonoBehaviour
    {
        public Vector3 Offset = new(0, 11f, -11f);
        public float Smooth = 6f;
        public Transform OverrideTarget;

        void LateUpdate()
        {
            var m = MatchManager.Instance;
            Transform target = OverrideTarget;
            if (target == null && m != null)
            {
                if (m.Winner != null) target = m.Winner.transform;
                else if (m.Player != null && !m.Player.IsEliminated) target = m.Player.transform;
                else if (m.Player != null) { var n = m.NearestOpponent(m.Player); if (n != null) target = n.transform; }
            }
            Vector3 focus = target != null ? target.position : (m != null ? m.ArenaCentre : Vector3.zero);
            Vector3 offset = m != null && m.Winner != null ? Offset * 0.55f : Offset;
            Vector3 want = focus + offset;
            transform.position = Vector3.Lerp(transform.position, want, 1 - Mathf.Exp(-Smooth * Time.deltaTime));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(focus + Vector3.up - transform.position), 1 - Mathf.Exp(-Smooth * Time.deltaTime));
        }

        public void SnapTo(Vector3 focus)
        {
            transform.position = focus + Offset;
            transform.rotation = Quaternion.LookRotation(focus + Vector3.up - transform.position);
        }
    }
}
