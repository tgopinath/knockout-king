using System.Collections;
using System.Linq;
using Fusion;
using KnockoutKing.Characters;
using KnockoutKing.Gameplay;
using KnockoutKing.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace KnockoutKing.Tests
{
    /// <summary>
    /// Boots the real arena through Fusion (Single mode = offline, same code as online) and plays it:
    /// spawn, movement, standing still, a full round to a winner.
    /// </summary>
    public class ArenaPlayTests
    {
        [UnitySetUp]
        public IEnumerator Load()
        {
            Time.timeScale = 1;
            NetSession.StayOnShutdown = true;
            var start = NetSession.Begin(GameMode.Single);
            yield return new WaitUntil(() => start.IsCompleted);
            Assert.IsTrue(start.Result.Ok, "Offline session failed: " + start.Result.ShutdownReason);
            float limit = Time.realtimeSinceStartup + 20f;
            yield return new WaitUntil(() => (MatchManager.Instance != null && MatchManager.Instance.IsReady && MatchManager.Instance.Fighters.Count == 6)
                                             || Time.realtimeSinceStartup > limit);
            Assert.IsTrue(MatchManager.Instance != null && MatchManager.Instance.Fighters.Count == 6, "Arena didn't start with 6 fighters within 20 s");
        }

        [UnityTearDown]
        public IEnumerator Reset()
        {
            Time.timeScale = 1;
            PlayerInputSource.Clear();
            if (NetSession.Current != null)
            {
                var stop = NetSession.Current.Runner.Shutdown();
                yield return new WaitUntil(() => stop.IsCompleted);
            }
            // back to the title scene so the next test's session loads a fresh arena
            UnityEngine.SceneManagement.SceneManager.LoadScene(NetSession.MenuSceneName);
            yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator SpawnsSixFightersAndCountsDown()
        {
            var m = MatchManager.Instance;
            Assert.AreEqual(6, m.Fighters.Count);
            Assert.AreEqual(MatchManager.Phase.Countdown, m.State);
            Assert.NotNull(m.Player, "local player's fighter");
            Assert.AreEqual(5, m.Fighters.Count(f => f.Net.IsBot));
            yield return WaitForPlaying(m);
            Assert.AreEqual(6, m.AliveCount);
        }

        [UnityTest]
        public IEnumerator PlayerMovesWithTouchJoystick()
        {
            var m = MatchManager.Instance;
            yield return WaitForPlaying(m);
            var start = m.Player.transform.position;
            PlayerInputSource.TouchMove = new Vector2(0, 1);
            yield return new WaitForSeconds(0.6f);
            PlayerInputSource.TouchMove = Vector2.zero;
            if (m.Player.IsEliminated) Assert.Pass("knocked off while moving");
            Assert.Greater(Vector3.Distance(start, m.Player.transform.position), 1.5f);
        }

        static IEnumerator WaitForPlaying(MatchManager m)
        {
            float limit = Time.realtimeSinceStartup + 15f;
            yield return new WaitUntil(() => m.State == MatchManager.Phase.Playing || Time.realtimeSinceStartup > limit);
            Assert.AreEqual(MatchManager.Phase.Playing, m.State, "Countdown never finished");
        }

        [UnityTest]
        public IEnumerator PlayerStaysOnIslandWhenIdle()
        {
            var m = MatchManager.Instance;
            yield return WaitForPlaying(m);
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(m.Player.transform.position.y, -1f);
        }

        [UnityTest]
        public IEnumerator RoundEndsWithAWinner()
        {
            var m = MatchManager.Instance;
            KnockoutKing.Audio.GameAudio.Played.Clear();
            Time.timeScale = 4f;
            float limit = Time.realtimeSinceStartup + 120f;
            yield return new WaitUntil(() => m.State == MatchManager.Phase.Results || Time.realtimeSinceStartup > limit);
            Assert.AreEqual(MatchManager.Phase.Results, m.State, $"No winner after 120 s real time; alive = {m.AliveCount}");
            Assert.LessOrEqual(m.AliveCount, 1);
            yield return null; yield return null; // let Render pick up the winner
            Debug.Log($"[KK] Winner: {(m.Winner ? m.Winner.DisplayName : "none")}, player place #{m.PlayerPlace}");

            // audio: the round should have produced the core sounds and battle music
            var played = KnockoutKing.Audio.GameAudio.Played;
            Debug.Log("[KK] Sounds played: " + string.Join(", ", played.OrderBy(x => x)) + " | music: " + KnockoutKing.Audio.GameAudio.CurrentMusic?.name);
            foreach (var need in new[] { "KK_Count", "KK_Go", "KK_PunchSwing", "KK_KnockedOut" })
                Assert.IsTrue(played.Contains(need), "missing sound " + need);
            Assert.IsTrue(played.Any(p => p.StartsWith("KK_Hit")), "no hit sound");
            bool won = m.Winner != null && m.Winner.IsLocalPlayer;
            Assert.IsTrue(played.Contains(won ? "KK_Victory" : "KK_Defeat"), "wrong or missing end-of-round jingle (won=" + won + ")");
            Assert.AreEqual("KK_Battle", KnockoutKing.Audio.GameAudio.CurrentMusic?.name);
        }
    }
}
