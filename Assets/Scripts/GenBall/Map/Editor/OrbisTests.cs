using GenBall.BattleSystem.AbilityWeapon;
using GenBall.BattleSystem.Framework;
using GenBall.Enemy;
using NUnit.Framework;
using UnityEngine;

namespace GenBall.Map.Editor
{
    public sealed class OrbisTests
    {
        [TestCase(OrbState.Channel)]
        [TestCase(OrbState.Tethered)]
        public void CapturePreemptsMotionAndStaleReleaseCannotStealControl(OrbState motion)
        {
            var go = new GameObject();
            try
            {
                var control = new OrbisControl(go.AddComponent<BattleEntity>(), OrbisKind.Devourer, 0);
                Assert.AreEqual(2, control.Weight);
                Assert.False(control.Take(OrbState.Flying));
                Assert.True(control.Take(motion));
                Assert.False(control.Take(OrbState.Channel));
                Assert.True(control.Take(OrbState.Stored));
                Assert.False(control.Take(OrbState.Stored));
                Assert.True(control.Take(OrbState.Flying));
                control.Release(motion);
                Assert.True(control.Contained);
                Assert.False(control.Take(OrbState.Tethered));
                control.Release(OrbState.Flying);
                Assert.False(control.Controlled);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(0, 1, true)]
        [TestCase(3.4f, 1, true)]
        [TestCase(3.41f, 1, false)]
        [TestCase(0, 3, false)]
        public void TelegraphUsesHorizontalDistanceAndHeight(float x, float y, bool inside)
        {
            Assert.AreEqual(inside, OrbisAttack.Inside(Vector3.zero, new Vector3(x, y, 0), 3.4f));
        }

        [Test]
        public void ChannelOnlyModifiesParallelMotionInsideFiniteCylinder()
        {
            var path = new FlowChannel(Vector3.zero, Vector3.forward + Vector3.up, 8);
            Assert.AreEqual(Vector3.forward * 1.7f, path.Modify(Vector3.forward, Vector3.forward));
            Assert.AreEqual(Vector3.back * .45f, path.Modify(Vector3.forward, Vector3.back));
            Assert.AreEqual(Vector3.left, path.Modify(Vector3.forward, Vector3.left));
            foreach (var pos in new[] { Vector3.back, Vector3.forward * 8, Vector3.right * 2, Vector3.up * 2 })
                Assert.AreEqual(Vector3.forward, path.Modify(pos, Vector3.forward));
        }
    }
}
