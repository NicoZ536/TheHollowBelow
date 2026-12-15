using HollowBelow.Contracts.Interaction;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Logging;
using HollowBelow.Story.Domain;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Readable document in the world (public component for world-environment). Put it on an object with a collider on
    /// layer "Interactable" and set <see cref="DocumentId"/> ("doc.*", Content/Documents). Interacting archives the
    /// document, applies its "sets" effects on the first read and opens the reading view (which locks input).
    /// The object stays in the world (documents can be re-read).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DocumentPickup : MonoBehaviour, IInteractable
    {
        public const string PromptKey = "ui.story.interact_read";

        [SerializeField, Tooltip("Stable id of the document, e.g. doc.ch02_osei_ghost_steps.")]
        private string _documentId = string.Empty;

        [SerializeField, Tooltip("Optional interactable id for story triggers; empty = the document id.")]
        private string _interactableId = string.Empty;

        private StoryDirector _director;

        public string DocumentId => _documentId;

        public string InteractableId => string.IsNullOrEmpty(_interactableId) ? _documentId : _interactableId;

        private void OnEnable()
        {
            if (Game.IsReady)
            {
                Game.Services.TryResolve(out _director);
            }

            if (_director == null)
            {
                Log.Error(StoryLog.Channel, "DocumentPickup '" + name + "': StoryDirector not available (game not booted?).");
            }
        }

        public bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            if (_director == null || string.IsNullOrEmpty(_documentId))
            {
                prompt = default;
                return false;
            }

            prompt = new InteractionPrompt(InteractionKind.Read, PromptKey);
            return true;
        }

        public InteractionResult Interact(in InteractionRequest request)
        {
            if (_director == null)
            {
                return InteractionResult.Failed;
            }

            return _director.ReadDocument(_documentId) ? InteractionResult.Success : InteractionResult.Failed;
        }

        private void OnValidate()
        {
            if (!string.IsNullOrEmpty(_documentId) && !HollowScriptParser.IsId(_documentId, "doc"))
            {
                Debug.LogWarning("DocumentPickup '" + name + "': '" + _documentId + "' is not a doc.* id.", this);
            }
        }
    }
}
