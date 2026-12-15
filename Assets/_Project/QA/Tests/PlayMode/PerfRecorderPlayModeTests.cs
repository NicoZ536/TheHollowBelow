// THE HOLLOW BELOW - QA (Owner: qa-integration, Session 6)
using System.Collections;
using System.IO;
using System.Linq;
using HollowBelow.QA.Perf;
using HollowBelow.QA.UnityIntegration;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HollowBelow.QA.Tests
{
    public class PerfRecorderPlayModeTests
    {
        [UnityTest]
        public IEnumerator RecordsOneRowPerFrameWithMemoryAndMarkers()
        {
            string path = Path.Combine(Application.temporaryCachePath, "qa_recorder_test.csv");
            var rec = PerfRecorder.StartRecording(path, logErrorsAsMarkers: false);
            rec.Mark("event:test");
            for (int i = 0; i < 30; i++) yield return null;
            rec.StopRecording();
            yield return null;

            var lines = File.ReadAllLines(path);
            Assert.That(lines[0], Is.EqualTo("# " + PerfLogWriter.FormatTag));
            int header = System.Array.IndexOf(lines, PerfLogWriter.Header);
            Assert.That(header, Is.GreaterThan(0), "column header missing");
            var rows = lines.Skip(header + 1).ToArray();
            Assert.That(rows.Length, Is.GreaterThanOrEqualTo(30));
            Assert.That(rows.Any(r => r.EndsWith("event:test")), Is.True);
            Assert.That(rows.Last(), Does.EndWith("recording_end"));
            var cols = rows[1].Split(',');
            Assert.That(double.Parse(cols[1], System.Globalization.CultureInfo.InvariantCulture), Is.GreaterThan(0));
            Assert.That(cols[5], Is.Not.Empty, "reserved memory column must be filled");
        }

        [UnityTest]
        public IEnumerator ErrorLogsBecomeErrorMarkers()
        {
            string path = Path.Combine(Application.temporaryCachePath, "qa_recorder_errors.csv");
            var rec = PerfRecorder.StartRecording(path);
            LogAssert.Expect(LogType.Error, "qa synthetic error");
            Debug.LogError("qa synthetic error");
            yield return null;
            yield return null;
            rec.StopRecording();
            yield return null;
            Assert.That(File.ReadAllText(path), Does.Contain("error:Error:qa synthetic error"));
        }
    }
}
