using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Items;
using UnityEngine;

namespace HollowBelow.Gameplay.Puzzles
{
    public enum FuseSlotState
    {
        Empty = 0,
        Burnt = 1,
        Good = 2
    }

    /// <summary>
    /// Fuse box: replace burnt fuses, insert missing ones, then throw the main breaker. Throwing it with an
    /// incomplete panel sparks loudly (noise attracts creatures) and stays off.
    /// </summary>
    public sealed class FuseBoxPuzzle : PuzzleBase
    {
        private readonly FuseSlotState[] _slots;

        public FuseBoxPuzzle(string id, FuseSlotState[] initialSlots, PuzzleOutcome outcome) : base(id, outcome)
        {
            if (initialSlots == null || initialSlots.Length == 0)
            {
                throw new ArgumentException("A fuse box needs at least one slot.", nameof(initialSlots));
            }

            _slots = (FuseSlotState[])initialSlots.Clone();
        }

        public int SlotCount => _slots.Length;

        public float SparkNoiseRadius { get; set; } = 10f;

        public FuseSlotState GetSlot(int index) => _slots[index];

        public int MissingFuses
        {
            get
            {
                int n = 0;
                foreach (FuseSlotState s in _slots)
                {
                    if (s != FuseSlotState.Good)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        public PuzzleFeedback RemoveBurnt(int index)
        {
            if (IsSolved || !InRange(index) || _slots[index] != FuseSlotState.Burnt)
            {
                return PuzzleFeedback.Rejected("error");
            }

            _slots[index] = FuseSlotState.Empty;
            return new PuzzleFeedback(true, "fuse_out", 1.5f);
        }

        public PuzzleFeedback InsertFuse(int index, IInventoryService inventory)
        {
            if (IsSolved || !InRange(index))
            {
                return PuzzleFeedback.Rejected("error");
            }

            if (_slots[index] == FuseSlotState.Burnt)
            {
                return PuzzleFeedback.Rejected("error", "puzzle.hint.remove_burnt_fuse");
            }

            if (_slots[index] == FuseSlotState.Good)
            {
                return PuzzleFeedback.Rejected("error");
            }

            if (inventory == null || !inventory.TryRemove(ItemIds.Fuse))
            {
                return PuzzleFeedback.Rejected("error", "puzzle.hint.missing_fuse");
            }

            _slots[index] = FuseSlotState.Good;
            return new PuzzleFeedback(true, "fuse_in", 1.5f);
        }

        public PuzzleFeedback ThrowMainBreaker()
        {
            if (IsSolved)
            {
                return PuzzleFeedback.Rejected("clunk");
            }

            if (MissingFuses > 0)
            {
                return PuzzleFeedback.Rejected("spark", "puzzle.hint.circuit_incomplete", SparkNoiseRadius);
            }

            MarkSolved();
            return new PuzzleFeedback(true, "power_on", SparkNoiseRadius * 0.6f);
        }

        protected override void CaptureState(ISaveWriter writer)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                writer.WriteInt("slot" + i, (int)_slots[i]);
            }
        }

        protected override void RestoreState(ISaveReader reader)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                int v = reader.GetInt("slot" + i, (int)_slots[i]);
                _slots[i] = v >= 0 && v <= 2 ? (FuseSlotState)v : _slots[i];
            }
        }

        private bool InRange(int index) => index >= 0 && index < _slots.Length;
    }

    /// <summary>One switchable consumer on a generator panel.</summary>
    [Serializable]
    public sealed class PowerCircuit
    {
        public string Id = "circuit";
        public string PowerGridId = string.Empty;
        public float LoadKw = 20f;

        /// <summary>Must be on for the puzzle to be solved (e.g. the elevator).</summary>
        public bool Required;

        public bool StartsOn;
    }

    /// <summary>
    /// Restore power with a limited generator: the player decides which circuits to feed. Starting the generator
    /// above capacity overloads it (very loud, needs a cool-down). Each powered circuit drives a power grid.
    /// </summary>
    public sealed class PowerRoutingPuzzle : PuzzleBase
    {
        private readonly PowerCircuit[] _circuits;
        private readonly bool[] _on;
        private float _cooldown;

        public PowerRoutingPuzzle(string id, float capacityKw, PowerCircuit[] circuits, PuzzleOutcome outcome) : base(id, outcome)
        {
            if (circuits == null || circuits.Length == 0)
            {
                throw new ArgumentException("Power routing needs circuits.", nameof(circuits));
            }

            CapacityKw = capacityKw;
            _circuits = circuits;
            _on = new bool[circuits.Length];
            for (int i = 0; i < circuits.Length; i++)
            {
                _on[i] = circuits[i].StartsOn;
            }
        }

        public float CapacityKw { get; }

        public float OverloadCooldownSeconds { get; set; } = 8f;

        public float OverloadNoiseRadius { get; set; } = 18f;

        public bool GeneratorRunning { get; private set; }

        public bool IsCoolingDown => _cooldown > 0f;

        public int CircuitCount => _circuits.Length;

        public PowerCircuit GetCircuit(int index) => _circuits[index];

        public bool IsOn(int index) => _on[index];

        public float CurrentLoadKw
        {
            get
            {
                float load = 0f;
                for (int i = 0; i < _circuits.Length; i++)
                {
                    if (_on[i])
                    {
                        load += _circuits[i].LoadKw;
                    }
                }

                return load;
            }
        }

        public PuzzleFeedback Toggle(int index)
        {
            if (index < 0 || index >= _circuits.Length)
            {
                return PuzzleFeedback.Rejected("error");
            }

            _on[index] = !_on[index];
            if (GeneratorRunning)
            {
                // Live switching: overloading a running generator trips it immediately.
                if (CurrentLoadKw > CapacityKw)
                {
                    return Overload();
                }

                ApplyGrids();
            }

            return new PuzzleFeedback(true, "switch", 1f);
        }

        public PuzzleFeedback StartGenerator()
        {
            if (GeneratorRunning)
            {
                return PuzzleFeedback.Rejected("clunk");
            }

            if (_cooldown > 0f)
            {
                return PuzzleFeedback.Rejected("error", "puzzle.hint.generator_cooling");
            }

            if (CurrentLoadKw > CapacityKw)
            {
                return Overload();
            }

            GeneratorRunning = true;
            ApplyGrids();
            if (AllRequiredOn())
            {
                MarkSolved();
            }

            return new PuzzleFeedback(true, "generator_start", 8f);
        }

        public void Tick(float deltaTime)
        {
            _cooldown = Mathf.Max(0f, _cooldown - deltaTime);
        }

        protected override void CaptureState(ISaveWriter writer)
        {
            writer.WriteBool("running", GeneratorRunning);
            for (int i = 0; i < _on.Length; i++)
            {
                writer.WriteBool("on." + i, _on[i]);
            }
        }

        protected override void RestoreState(ISaveReader reader)
        {
            GeneratorRunning = reader.GetBool("running", false);
            for (int i = 0; i < _on.Length; i++)
            {
                _on[i] = reader.GetBool("on." + i, _circuits[i].StartsOn);
            }

            _cooldown = 0f;
        }

        private PuzzleFeedback Overload()
        {
            GeneratorRunning = false;
            _cooldown = OverloadCooldownSeconds;
            ApplyGrids();
            return PuzzleFeedback.Rejected("overload", "puzzle.hint.overload", OverloadNoiseRadius);
        }

        private bool AllRequiredOn()
        {
            for (int i = 0; i < _circuits.Length; i++)
            {
                if (_circuits[i].Required && !_on[i])
                {
                    return false;
                }
            }

            return true;
        }

        private void ApplyGrids()
        {
            if (Effects?.Power == null)
            {
                return;
            }

            for (int i = 0; i < _circuits.Length; i++)
            {
                if (!string.IsNullOrEmpty(_circuits[i].PowerGridId))
                {
                    Effects.Power.SetPowered(_circuits[i].PowerGridId, GeneratorRunning && _on[i]);
                }
            }
        }
    }
}
