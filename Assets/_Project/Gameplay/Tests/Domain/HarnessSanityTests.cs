using NUnit.Framework;
using UnityEngine;

namespace HollowBelow.Gameplay.Tests
{
    public sealed class HarnessSanityTests
    {
        [Test]
        public void UnityValueTypesWorkOutsideTheEditor()
        {
            Vector3 v = new Vector3(3f, 0f, 4f);
            Assert.That(v.magnitude, Is.EqualTo(5f).Within(1e-5f));
            Assert.That(Vector3.Angle(Vector3.forward, Vector3.right), Is.EqualTo(90f).Within(1e-3f));
            Assert.That(Mathf.Lerp(0f, 10f, 0.5f), Is.EqualTo(5f));
            Assert.That(Mathf.PerlinNoise(0.3f, 0.7f), Is.InRange(0f, 1f));
        }
    }
}
