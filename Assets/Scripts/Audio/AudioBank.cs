using UnityEngine;

namespace KnockoutKing.Audio
{
    /// <summary>All game sounds in one asset (Resources/KK_AudioBank), so any scene can play them.</summary>
    [CreateAssetMenu(menuName = "Knockout King/Audio Bank")]
    public class AudioBank : ScriptableObject
    {
        public AudioClip PunchSwing;
        public AudioClip[] Hits;
        public AudioClip Whoosh, Jump, Land, BouncePad, Bumper, KnockedOut;
        public AudioClip Count, Go, Victory, Defeat, Click;
        public AudioClip MenuMusic, BattleMusic;
        [Range(0, 1)] public float MusicVolume = 0.45f;
    }
}
