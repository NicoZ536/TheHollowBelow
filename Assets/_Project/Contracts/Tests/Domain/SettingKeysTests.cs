using System.Collections.Generic;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Ids;
using NUnit.Framework;

namespace HollowBelow.Contracts.Tests
{
    public class SettingKeysTests
    {
        private static readonly HashSet<string> KnownSessions = new HashSet<string>
        {
            "lead-architecture", "rendering-performance", "gameplay-ai", "world-environment", "story-audio", "qa-integration"
        };

        [Test]
        public void AllKeys_AreValidStableIds_AndUnique()
        {
            var seen = new HashSet<string>();
            foreach (SettingDefinition definition in SettingKeys.All)
            {
                Assert.That(StableIds.IsValid(definition.Key), Is.True, definition.Key);
                Assert.That(seen.Add(definition.Key), Is.True, "Duplicate key " + definition.Key);
                Assert.That(KnownSessions.Contains(definition.OwnerSession), Is.True, definition.Key + " has unknown owner");
            }
        }

        [Test]
        public void Defaults_AreWithinRange()
        {
            foreach (SettingDefinition definition in SettingKeys.All)
            {
                if (definition.Kind == SettingKind.String)
                {
                    continue;
                }

                Assert.That(definition.DefaultNumber, Is.InRange(definition.Min, definition.Max), definition.Key);
            }
        }

        [Test]
        public void EveryConstant_HasADefinition()
        {
            foreach (System.Reflection.FieldInfo field in typeof(SettingKeys).GetFields())
            {
                if (!field.IsLiteral || field.FieldType != typeof(string))
                {
                    continue;
                }

                string key = (string)field.GetRawConstantValue();
                Assert.That(SettingKeys.TryGet(key, out _), Is.True, "No definition for " + field.Name);
            }
        }

        [Test]
        public void Clamp_UsesRange()
        {
            SettingKeys.TryGet(SettingKeys.FieldOfView, out SettingDefinition fov);
            Assert.That(fov.Clamp(200f), Is.EqualTo(100f));
            Assert.That(fov.Clamp(10f), Is.EqualTo(60f));
        }
    }
}
