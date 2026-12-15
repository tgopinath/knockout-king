using UnityEngine;

namespace KnockoutKing.Gameplay
{
    /// <summary>Forwards trigger events from a child volume to a component on another object (usually the prefab root).</summary>
    public class TriggerRelay : MonoBehaviour
    {
        public GameObject Target;
        void OnTriggerEnter(Collider other) { if (Target != null) Target.SendMessage("OnTriggerEnter", other, SendMessageOptions.DontRequireReceiver); }
        void OnTriggerStay(Collider other) { if (Target != null) Target.SendMessage("OnTriggerStay", other, SendMessageOptions.DontRequireReceiver); }
    }
}
