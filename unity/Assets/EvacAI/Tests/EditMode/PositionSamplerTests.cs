using NUnit.Framework;
using EvacAI.DataLogging;

namespace EvacAI.Tests.EditMode
{
    public class PositionSamplerTests
    {
        [Test]
        public void SkippedFramesInterpolateWithoutDrift()
        {
            var s = new PositionSampler(0, 1, 0);
            s.Observe(2.5f, 5, 6, 0);
            s.Observe(3, 6, 7, 0);
            var r = new SessionRecordData();
            s.WriteTo(r, 6);
            Assert.AreEqual(4, r.route.Length);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(i, r.route[i].t);
                Assert.AreEqual(2f * i, r.route[i].x);
                Assert.AreEqual(1f + 2f * i, r.route[i].y);
            }
            Assert.AreEqual(1f, r.pathEfficiency);
        }

        [Test]
        public void IncludesTurnsAndFractionalFinish()
        {
            var s = new PositionSampler(0, 0, 0);
            s.Observe(.5f, 3, 0, 0);
            s.Observe(1.25f, 3, 0, 4);
            var r = new SessionRecordData();
            s.WriteTo(r, 5);
            Assert.AreEqual(7f, r.actualPathLengthM);
            Assert.AreEqual(5f / 7f, r.pathEfficiency);
            Assert.AreEqual(1.25f, r.completionTimeSec);
            Assert.AreEqual(2, r.route.Length);
        }

        [Test]
        public void NoTravelOrMissingBaselineHasNoEfficiency()
        {
            var s = new PositionSampler(1, 0, 1);
            s.Observe(1, 1, 2, 1);
            var r = new SessionRecordData();
            s.WriteTo(r, 4);
            Assert.AreEqual(0f, r.actualPathLengthM);
            Assert.AreEqual(-1f, r.pathEfficiency);
            s.Observe(2, 2, 2, 1);
            s.WriteTo(r, -1);
            Assert.AreEqual(-1f, r.pathEfficiency);
        }
    }
}
