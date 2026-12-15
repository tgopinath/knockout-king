using UnityEngine;

namespace KnockoutKing.Characters
{
    /// <summary>
    /// Simple arena bot: chases the nearest fighter, punches in range, refuses to walk off edges,
    /// hops over low things and occasionally jumps for fun. Used for offline play and to fill rooms.
    /// </summary>
    public class BotBrain : MonoBehaviour, IFighterInput
    {
        [Range(0, 1)] public float Skill = 0.6f;
        public float EdgeProbe = 1.4f;
        public float SafeDrop = 3f;

        Fighter _target;
        float _retarget, _wanderTimer, _reaction;
        Vector2 _wander;
        Vector3 _home;

        void Start() => _home = Gameplay.MatchManager.Instance != null ? Gameplay.MatchManager.Instance.ArenaCentre : Vector3.zero;

        public FighterCommand Read(Fighter self, float dt)
        {
            var cmd = new FighterCommand();
            var match = Gameplay.MatchManager.Instance;
            if (match == null || !match.IsPlaying) return cmd;

            _retarget -= dt;
            if (_retarget <= 0 || _target == null || _target.IsEliminated)
            {
                _target = match.NearestOpponent(self);
                _retarget = Random.Range(1.2f, 2.5f);
            }

            Vector3 pos = self.transform.position;
            Vector3 dir;
            if (_target != null)
            {
                dir = _target.transform.position - pos;
                dir.y = 0;
                float dist = dir.magnitude;
                dir = dist > 0.01f ? dir / dist : self.transform.forward;

                // punch when close and roughly facing
                _reaction -= dt;
                if (dist < self.PunchRange + 0.6f && Vector3.Dot(self.transform.forward, dir) > 0.6f && _reaction <= 0)
                {
                    cmd.Punch = Random.value < Mathf.Lerp(0.25f, 0.9f, Skill);
                    _reaction = Mathf.Lerp(0.6f, 0.15f, Skill);
                }
                if (dist < 0.9f) dir *= 0.2f; // don't body-block forever
            }
            else
            {
                _wanderTimer -= dt;
                if (_wanderTimer <= 0) { _wander = Random.insideUnitCircle; _wanderTimer = 2f; }
                dir = new Vector3(_wander.x, 0, _wander.y);
            }

            // edge safety: probe ahead, steer to arena centre if there is no floor
            if (dir.sqrMagnitude > 0.01f && !HasFloor(pos + dir.normalized * EdgeProbe))
            {
                Vector3 toHome = _home - pos; toHome.y = 0;
                dir = toHome.normalized;
                if (Random.value < Skill * 0.02f) cmd.Jump = true;
            }

            // hop over low obstacles in front
            if (self.IsGrounded && Physics.Raycast(pos + Vector3.up * 0.3f, dir, 0.9f, ~0, QueryTriggerInteraction.Ignore)
                && !Physics.Raycast(pos + Vector3.up * 1.6f, dir, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                cmd.Jump = true;

            if (Random.value < 0.002f) cmd.Jump = true;
            cmd.Move = new Vector2(dir.x, dir.z) * Mathf.Lerp(0.75f, 1f, Skill);
            return cmd;
        }

        bool HasFloor(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 1f, Vector3.down, 1f + SafeDrop, ~0, QueryTriggerInteraction.Ignore);
    }
}
