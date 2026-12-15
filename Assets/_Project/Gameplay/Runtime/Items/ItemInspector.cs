using System;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Core.Engine;
using HollowBelow.Gameplay.Items;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Inspection view: the item is shown in front of the camera on the FirstPersonView layer; look input rotates it,
    /// Interact/Inventory closes it. Opened for inventory items (ItemInspectRequested) and world objects
    /// (<see cref="InspectableInteractable"/>). The player cannot move while inspecting.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class ItemInspector : MonoBehaviour
    {
        public const int FirstPersonViewLayer = HollowBelow.Contracts.Ids.GameLayers.FirstPersonView;

        [SerializeField] private float _distance = 0.45f;
        [SerializeField] private float _rotateDegreesPerInput = 1.4f;
        [SerializeField] private GameplayContentLoader _content;

        private PlayerController _player;
        private GameObject _instance;
        private IDisposable _subscription;
        private float _openedAt;

        public bool IsInspecting => _instance != null;

        /// <summary>Localization keys of the shown object (UI shows name/description/lore).</summary>
        public string CurrentNameKey { get; private set; } = string.Empty;

        public string CurrentDescriptionKey { get; private set; } = string.Empty;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            if (Game.IsReady)
            {
                _subscription = Game.Events.Subscribe<ItemInspectRequested>(OnInspectRequested);
            }
        }

        private void OnDestroy() => _subscription?.Dispose();

        public bool Open(GameObject prefab, string nameKey, string descriptionKey)
        {
            if (prefab == null || _player.Mode != PlayerMode.Free || _player.CameraRig == null)
            {
                return false;
            }

            Transform cam = _player.CameraRig.Camera != null ? _player.CameraRig.Camera.transform : _player.transform;
            _instance = Instantiate(prefab, cam);
            _instance.transform.localPosition = new Vector3(0f, 0f, _distance);
            _instance.transform.localRotation = Quaternion.identity;
            SetLayerRecursively(_instance.transform, FirstPersonViewLayer);
            foreach (Collider c in _instance.GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }

            CurrentNameKey = nameKey ?? string.Empty;
            CurrentDescriptionKey = descriptionKey ?? string.Empty;
            _openedAt = Time.unscaledTime;
            _player.SetMode(PlayerMode.Inspecting);
            return true;
        }

        public void Close()
        {
            if (_instance != null)
            {
                Destroy(_instance);
                _instance = null;
            }

            if (_player.Mode == PlayerMode.Inspecting)
            {
                _player.SetMode(PlayerMode.Free);
            }
        }

        private void Update()
        {
            if (_instance == null)
            {
                return;
            }

            PlayerInputFrame input = _player.Input.Sample(Time.deltaTime);
            Vector2 look = input.LookDegrees * _rotateDegreesPerInput;
            Transform t = _instance.transform;
            Transform cam = t.parent;
            t.Rotate(cam.up, -look.x, Space.World);
            t.Rotate(cam.right, look.y, Space.World);

            // Ignore the press that opened the view.
            if (Time.unscaledTime - _openedAt > 0.2f && (input.InteractPressed || input.InventoryPressed))
            {
                Close();
            }
        }

        private void OnInspectRequested(ItemInspectRequested request)
        {
            if (_content == null || _content.Items == null || !_content.Items.TryGetAsset(request.ItemId, out ItemDefinitionAsset asset))
            {
                Debug.LogWarning("[Gameplay] No inspect prefab for " + request.ItemId);
                return;
            }

            ItemDefinition def = asset.ToDefinition();
            Open(asset.InspectPrefab, def.NameKey, def.DescriptionKey);
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayerRecursively(root.GetChild(i), layer);
            }
        }
    }

    /// <summary>World object the player can pick up and turn in their hands without taking it (public asset).</summary>
    public sealed class InspectableInteractable : InteractableBehaviour
    {
        public const string LabelInspect = "ui.interact.inspect";

        [SerializeField, Tooltip("Visual copy shown in the inspection view")] private GameObject _inspectPrefab;
        [SerializeField] private string _nameKey = string.Empty;
        [SerializeField] private string _descriptionKey = string.Empty;
        [SerializeField, Tooltip("Knowledge revealed by examining it closely (serial number, scratched code)")] private string _revealsKnowledge = string.Empty;

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            prompt = new InteractionPrompt(InteractionKind.Inspect, LabelInspect);
            return _inspectPrefab != null;
        }

        public override InteractionResult Interact(in InteractionRequest request)
        {
            PlayerController player = Player();
            ItemInspector inspector = player != null ? player.GetComponent<ItemInspector>() : null;
            if (inspector == null || !inspector.Open(_inspectPrefab, _nameKey, _descriptionKey))
            {
                return InteractionResult.Failed;
            }

            if (!string.IsNullOrEmpty(_revealsKnowledge))
            {
                Resolve<Documents.KnowledgeLog>()?.Unlock(_revealsKnowledge);
            }

            PlayCue("sfx.item_inspect", 0.4f);
            return InteractionResult.Success;
        }
    }
}
