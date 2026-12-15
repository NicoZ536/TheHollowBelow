using System;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Items;

namespace HollowBelow.Gameplay.Puzzles
{
    /// <summary>One step of a repair: needs an item (tool or part), optionally consumes it, takes time.</summary>
    [Serializable]
    public sealed class RepairStep
    {
        public string Id = "step";
        public string LabelKey = "puzzle.repair.step";
        public string RequiredItemId = string.Empty;
        public bool ConsumesItem;
        public float HoldSeconds = 1.5f;
        public float NoiseRadius = 4f;

        /// <summary>Hint shown when the item is missing.</summary>
        public string MissingItemHintKey = "puzzle.hint.missing_part";
    }

    /// <summary>
    /// Repair a mechanical device in a fixed, logical order (open panel → replace gear → reconnect wire → crank).
    /// Each step is a hold interaction; the engine shows the current step's label.
    /// </summary>
    public sealed class MechanicalRepairPuzzle : PuzzleBase
    {
        private readonly RepairStep[] _steps;

        public MechanicalRepairPuzzle(string id, RepairStep[] steps, PuzzleOutcome outcome) : base(id, outcome)
        {
            if (steps == null || steps.Length == 0)
            {
                throw new ArgumentException("A repair needs at least one step.", nameof(steps));
            }

            _steps = steps;
        }

        public int StepCount => _steps.Length;

        public int CompletedSteps { get; private set; }

        public RepairStep CurrentStep => IsSolved ? null : _steps[CompletedSteps];

        public bool CanPerformCurrent(IInventoryQuery inventory)
        {
            RepairStep step = CurrentStep;
            return step != null && (string.IsNullOrEmpty(step.RequiredItemId) || (inventory != null && inventory.HasItem(step.RequiredItemId)));
        }

        public PuzzleFeedback PerformCurrentStep(IInventoryService inventory)
        {
            RepairStep step = CurrentStep;
            if (step == null)
            {
                return PuzzleFeedback.Rejected("error");
            }

            if (!CanPerformCurrent(inventory))
            {
                return PuzzleFeedback.Rejected("error", step.MissingItemHintKey);
            }

            if (step.ConsumesItem && !string.IsNullOrEmpty(step.RequiredItemId) && !inventory.TryRemove(step.RequiredItemId))
            {
                return PuzzleFeedback.Rejected("error", step.MissingItemHintKey);
            }

            CompletedSteps++;
            if (CompletedSteps >= _steps.Length)
            {
                MarkSolved();
                return new PuzzleFeedback(true, "repaired", step.NoiseRadius);
            }

            return new PuzzleFeedback(true, "step_" + step.Id, step.NoiseRadius);
        }

        protected override void CaptureState(ISaveWriter writer) => writer.WriteInt("steps", CompletedSteps);

        protected override void RestoreState(ISaveReader reader)
        {
            CompletedSteps = Math.Min(Math.Max(0, reader.GetInt("steps", 0)), _steps.Length);
            if (IsSolved)
            {
                CompletedSteps = _steps.Length;
            }
        }
    }

    /// <summary>
    /// Card reader access control: needs power and a keycard of at least the required level (higher levels include lower).
    /// Can be bypassed by hot-wiring (wire cutter + copper wire, loud) when the reader is powered.
    /// </summary>
    public sealed class AccessControlPuzzle : PuzzleBase
    {
        private static readonly string[] KeycardsByLevel = { ItemIds.KeycardLevel1, ItemIds.KeycardLevel2, ItemIds.KeycardLevel3 };
        private readonly IPowerGridService _power;

        public AccessControlPuzzle(string id, int requiredLevel, string powerGridId, IPowerGridService power, PuzzleOutcome outcome) : base(id, outcome)
        {
            RequiredLevel = Math.Max(1, Math.Min(3, requiredLevel));
            PowerGridId = powerGridId ?? string.Empty;
            _power = power;
        }

        public int RequiredLevel { get; }

        public string PowerGridId { get; }

        public bool AllowBypass { get; set; } = true;

        public float BypassNoiseRadius { get; set; } = 7f;

        public bool HasPower => string.IsNullOrEmpty(PowerGridId) || (_power != null && _power.IsPowered(PowerGridId));

        public static int HighestKeycardLevel(IInventoryQuery inventory)
        {
            if (inventory == null)
            {
                return 0;
            }

            for (int level = KeycardsByLevel.Length; level >= 1; level--)
            {
                if (inventory.HasItem(KeycardsByLevel[level - 1]))
                {
                    return level;
                }
            }

            return 0;
        }

        public PuzzleFeedback Swipe(IInventoryQuery inventory)
        {
            if (IsSolved)
            {
                return new PuzzleFeedback(true, "accept");
            }

            if (!HasPower)
            {
                return PuzzleFeedback.Rejected("dead", "puzzle.hint.no_power");
            }

            int level = HighestKeycardLevel(inventory);
            if (level == 0)
            {
                return PuzzleFeedback.Rejected("deny", "puzzle.hint.need_keycard", 2f);
            }

            if (level < RequiredLevel)
            {
                return PuzzleFeedback.Rejected("deny", "puzzle.hint.keycard_level", 2f);
            }

            MarkSolved();
            return new PuzzleFeedback(true, "accept", 2f);
        }

        public bool CanBypass(IInventoryQuery inventory) =>
            AllowBypass && !IsSolved && HasPower && inventory != null && inventory.HasItem(ItemIds.WireCutter) && inventory.HasItem(ItemIds.CopperWire);

        public PuzzleFeedback Bypass(IInventoryService inventory)
        {
            if (!CanBypass(inventory))
            {
                return PuzzleFeedback.Rejected("error", HasPower ? "puzzle.hint.bypass_tools" : "puzzle.hint.no_power");
            }

            inventory.TryRemove(ItemIds.CopperWire);
            MarkSolved();
            return new PuzzleFeedback(true, "spark", BypassNoiseRadius);
        }

        protected override void CaptureState(ISaveWriter writer)
        {
        }

        protected override void RestoreState(ISaveReader reader)
        {
        }
    }
}
