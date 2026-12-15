using System;
using System.Collections.Generic;
using HollowBelow.Core.Save;
using HollowBelow.Core.Services;

namespace HollowBelow.World.Triggers
{
    /// <summary>
    /// Remembers which one-shot story/scare triggers have fired (save section "world.triggers"), so a scare never repeats
    /// after loading a save. Owned by world-environment; story-audio keeps its own narrative state in IStoryState.
    /// </summary>
    public sealed class TriggerMemory : ISaveable, IInitializable, IDisposable
    {
        public const string SaveSectionKey = "world.triggers";
        private const string FiredKey = "fired";

        private readonly HashSet<string> _fired = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _scratch = new List<string>();
        private readonly IServiceRegistry _registry;
        private ISaveService _saveService;

        public TriggerMemory(IServiceRegistry registry)
        {
            _registry = registry;
        }

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public int Count => _fired.Count;

        public void Initialize()
        {
            if (_registry != null && _registry.TryResolve(out _saveService))
            {
                _saveService.Register(this);
            }
        }

        public void Dispose()
        {
            _saveService?.Unregister(this);
            _saveService = null;
        }

        public bool HasFired(string triggerId) => triggerId != null && _fired.Contains(triggerId);

        public void MarkFired(string triggerId)
        {
            if (!string.IsNullOrEmpty(triggerId))
            {
                _fired.Add(triggerId);
            }
        }

        public void Capture(ISaveWriter writer)
        {
            _scratch.Clear();
            _scratch.AddRange(_fired);
            _scratch.Sort(StringComparer.Ordinal);
            writer.WriteStringList(FiredKey, _scratch);
        }

        public void Restore(ISaveReader reader)
        {
            _fired.Clear();
            if (reader != null && reader.TryGetStringList(FiredKey, out IReadOnlyList<string> fired))
            {
                for (int i = 0; i < fired.Count; i++)
                {
                    _fired.Add(fired[i]);
                }
            }
        }
    }
}
