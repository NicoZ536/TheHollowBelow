// Compile-only stand-ins for the members of com.unity.inputsystem 1.14 that gameplay-ai uses.
// Signatures follow the package API; bodies are never executed (EngineCheck is not run).
#pragma warning disable CS0067
using System;

namespace UnityEngine.InputSystem
{
    public class InputControl
    {
        public InputDevice device => null;
        public string path => string.Empty;
    }

    public class InputDevice : InputControl
    {
    }

    public class Keyboard : InputDevice
    {
        public static Keyboard current => null;
    }

    public class Mouse : InputDevice
    {
        public static Mouse current => null;
    }

    public class Gamepad : InputDevice
    {
        public static Gamepad current => null;
        public void SetMotorSpeeds(float lowFrequency, float highFrequency) { }
        public void ResetHaptics() { }
    }

    public sealed class InputAction
    {
        public string name => string.Empty;
        public bool enabled => false;
        public bool triggered => false;
        public InputControl activeControl => null;
        public TValue ReadValue<TValue>() where TValue : struct => default;
        public bool IsPressed() => false;
        public bool WasPressedThisFrame() => false;
        public bool WasReleasedThisFrame() => false;
        public void Enable() { }
        public void Disable() { }
        public System.Collections.Generic.IReadOnlyList<InputBinding> bindings => Array.Empty<InputBinding>();
        public string GetBindingDisplayString(int bindingIndex) => string.Empty;
    }

    public struct InputBinding
    {
        public string path;
        public string groups;
        public bool isComposite;
        public bool isPartOfComposite;
        public string effectivePath => path;
    }

    public sealed class InputActionMap
    {
        public string name => string.Empty;
        public bool enabled => false;
        public InputAction FindAction(string actionNameOrId, bool throwIfNotFound = false) => null;
        public void Enable() { }
        public void Disable() { }
    }

    public class InputActionAsset : ScriptableObject
    {
        public InputActionMap FindActionMap(string nameOrId, bool throwIfNotFound = false) => null;
        public InputAction FindAction(string actionNameOrId, bool throwIfNotFound = false) => null;
        public void Enable() { }
        public void Disable() { }
        public static InputActionAsset FromJson(string json) => null;
    }

    public static class InputActionRebindingExtensions
    {
        public static void LoadBindingOverridesFromJson(this InputActionAsset asset, string json, bool removeExisting = true) { }
        public static string SaveBindingOverridesAsJson(this InputActionAsset asset) => string.Empty;
        public static void RemoveAllBindingOverrides(this InputActionAsset asset) { }
        public static RebindingOperation PerformInteractiveRebinding(this InputAction action, int bindingIndex = -1) => null;

        public sealed class RebindingOperation : IDisposable
        {
            public RebindingOperation WithCancelingThrough(string binding) => this;
            public RebindingOperation WithControlsExcluding(string path) => this;
            public RebindingOperation WithBindingGroup(string group) => this;
            public RebindingOperation OnComplete(Action<RebindingOperation> callback) => this;
            public RebindingOperation OnCancel(Action<RebindingOperation> callback) => this;
            public RebindingOperation Start() => this;
            public void Cancel() { }
            public void Dispose() { }
        }
    }
}

namespace Unity.AI.Navigation
{
    public enum CollectObjects
    {
        All = 0,
        Volume = 1,
        Children = 2
    }

    // Compile-only stand-in for com.unity.ai.navigation's NavMeshSurface (members used by editor tools).
    public class NavMeshSurface : UnityEngine.MonoBehaviour
    {
        public CollectObjects collectObjects { get; set; }
        public UnityEngine.LayerMask layerMask { get; set; }
        public void BuildNavMesh() { }
    }
}

namespace UnityEngine.UIElements
{
    // Compile-only stand-ins: UIDocument/PanelSettings are core UI Toolkit types in Unity 6 but not in the 2021.1 reference.
    public enum PanelScaleMode
    {
        ConstantPixelSize = 0,
        ConstantPhysicalSize = 1,
        ScaleWithScreenSize = 2
    }

    public class ThemeStyleSheet : StyleSheet
    {
    }

    public class PanelSettings : ScriptableObject
    {
        public ThemeStyleSheet themeStyleSheet { get; set; }
        public PanelScaleMode scaleMode { get; set; }
        public Vector2Int referenceResolution { get; set; }
        public float match { get; set; }
        public float sortingOrder { get; set; }
    }

    public class UIDocument : MonoBehaviour
    {
        public PanelSettings panelSettings { get; set; }
        public VisualElement rootVisualElement => null;
        public float sortingOrder { get; set; }
    }
}
