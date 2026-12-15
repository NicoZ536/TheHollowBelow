using HollowBelow.Contracts.Interaction;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Public component (placed by world-environment on terminal props, layer "Interactable"): opens the terminal session
    /// <see cref="_terminalId"/> (Story/Content/Terminals/&lt;id&gt;.json). Terminals belong to story-audio (ADR-023).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TerminalInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField, Tooltip("Terminal id, e.g. term.z2_reception")] private string _terminalId = string.Empty;

        private TerminalController _controller;

        public string InteractableId => _terminalId;

        public bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            prompt = new InteractionPrompt(InteractionKind.Use, "ui.story.interact_terminal");
            return Resolve() && _controller.Session == null;
        }

        public InteractionResult Interact(in InteractionRequest request)
        {
            if (!Resolve()) return InteractionResult.Failed;
            if (_controller.Session != null) return InteractionResult.Busy;
            return _controller.Open(_terminalId) ? InteractionResult.Success : InteractionResult.Failed;
        }

        private bool Resolve()
        {
            if (_controller == null && Game.IsReady) Game.Services.TryResolve(out _controller);
            return _controller != null;
        }
    }
}
