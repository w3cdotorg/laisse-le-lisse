using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse.Tests
{
    public class SkipReadoutTests
    {
        GameObject host;
        SkipReadout readout;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("skip-readout-test");
            readout = host.AddComponent<SkipReadout>();
            readout.Group = host.AddComponent<CanvasGroup>();
            readout.Label = new GameObject("label").AddComponent<Text>();
            readout.Label.transform.SetParent(host.transform, false);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(host);

        [Test]
        public void Show_SetsTheText_AndTheLineRises()
        {
            readout.Show("x");
            readout.Tick(0.2f);
            Assert.That(readout.Label.text, Is.EqualTo("x"));
            Assert.That(readout.Alpha, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(readout.Group.alpha, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(readout.Showing, Is.True);
        }

        [Test]
        public void TheLineIsGoneAfterTwoSeconds()
        {
            readout.Show("x");
            readout.Tick(2f);
            Assert.That(readout.Alpha, Is.EqualTo(0f));
            Assert.That(readout.Group.alpha, Is.EqualTo(0f));
            Assert.That(readout.Showing, Is.False);
        }

        [Test]
        public void Dim_Dims()
        {
            readout.Show("x");
            readout.Dim = 0.25f;
            readout.Tick(0.5f);
            Assert.That(readout.Alpha, Is.EqualTo(0.25f).Within(1e-4f));
            readout.Dim = 0f;
            readout.Tick(0.1f);
            Assert.That(readout.Alpha, Is.EqualTo(0f));
        }

        [Test]
        public void Clear_HidesAtOnce()
        {
            readout.Show("x");
            readout.Tick(0.5f);
            readout.Clear();
            Assert.That(readout.Alpha, Is.EqualTo(0f));
            Assert.That(readout.Group.alpha, Is.EqualTo(0f));
            Assert.That(readout.Showing, Is.False);
            readout.Tick(0.1f);
            Assert.That(readout.Alpha, Is.EqualTo(0f), "a cleared line stays gone");
        }

        [Test]
        public void ShowAgain_StartsOver()
        {
            readout.Show("a");
            readout.Tick(1.9f);
            readout.Show("b");
            Assert.That(readout.Shown, Is.EqualTo(2));
            readout.Tick(0.2f);
            Assert.That(readout.Label.text, Is.EqualTo("b"));
            Assert.That(readout.Alpha, Is.EqualTo(1f).Within(1e-4f), "the clock went back to 0");
            Assert.That(readout.Showing, Is.True);
        }

        [Test]
        public void WithoutLabelOrGroup_NothingThrows()
        {
            var bare = new GameObject("bare").AddComponent<SkipReadout>();
            try
            {
                Assert.DoesNotThrow(() => { bare.Show("x"); bare.Tick(0.3f); bare.Clear(); });
                Assert.That(bare.Shown, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(bare.gameObject); }
        }

        [Test]
        public void BeforeAnyShow_NothingShows()
        {
            readout.Tick(1f);
            Assert.That(readout.Alpha, Is.EqualTo(0f));
            Assert.That(readout.Showing, Is.False);
            Assert.That(readout.Shown, Is.EqualTo(0));
        }

        [Test]
        public void PastTheTwoSeconds_TheClockStops_AndAShowStillWorks()
        {
            readout.Show("x");
            readout.Tick(3f);
            for (int i = 0; i < 100; i++) readout.Tick(1f);
            Assert.That(readout.Alpha, Is.EqualTo(0f));
            Assert.That(readout.Showing, Is.False);
            Assert.That(readout.Shown, Is.EqualTo(1));
            readout.Show("y");
            readout.Tick(0.2f);
            Assert.That(readout.Alpha, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(readout.Showing, Is.True);
        }

        [Test]
        public void ItTicksAfterTheSession_WhichWritesItsDim()
        {
            var attr = (DefaultExecutionOrder)System.Attribute.GetCustomAttribute(typeof(SkipReadout), typeof(DefaultExecutionOrder));
            Assert.That(attr, Is.Not.Null);
            Assert.That(attr.order, Is.GreaterThan(10));
        }
    }
}
