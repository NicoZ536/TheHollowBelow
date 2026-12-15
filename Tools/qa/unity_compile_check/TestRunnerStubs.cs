// Signature stubs of the Unity Test Framework types used by QA PlayMode tests (com.unity.test-framework).
// Only for the offline compile check; never part of the Unity project.
using System;
using System.Text.RegularExpressions;

namespace UnityEngine.TestTools
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class UnityTestAttribute : NUnit.Framework.TestAttribute { }

    public static class LogAssert
    {
        public static void Expect(UnityEngine.LogType type, string message) { }
        public static void Expect(UnityEngine.LogType type, Regex message) { }
        public static void NoUnexpectedReceived() { }
    }
}
