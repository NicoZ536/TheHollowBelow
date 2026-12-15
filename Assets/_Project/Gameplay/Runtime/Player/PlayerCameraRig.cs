using System;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Settings;
using HollowBelow.Gameplay.Player;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// First-person camera (no Cinemachine, ARCHITECTURE §10.2): look, subtle head bob/breathing/limp/concussion sway,
    /// landing dip, shakes from CameraImpulseRequested, FOV from settings, anchors for hiding spots and seats,
    /// and a short collapse when the player dies. All motion respects head bob / reduce motion / shake scale.
    /// Driven by <see cref="PlayerController"/> in LateUpdate (no own Update).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        [SerializeField, Tooltip("Pivot at eye height; parent of the camera.")]
        private Transform _pivot;

        [SerializeField] private Camera _camera;
        [SerializeField] private HeadBobConfig _headBob = new HeadBobConfig();

        [SerializeField, Tooltip("Seconds to blend into/out of hiding and seat anchors.")]
        private float _anchorBlendSeconds = 0.6f;

        private readonly LookModel _look = new LookModel();
        private HeadBobModel _bob;
        private readonly CameraImpulseModel _impulses = new CameraImpulseModel();
        private CameraComfort _comfort = CameraComfort.Default;
        private IDisposable _impulseSubscription;
        private Transform _anchor;
        private float _anchorBlend;
        private Vector3 _anchorStartPosition;
        private Quaternion _anchorStartRotation;
        private float _deathTime;

        public LookModel Look => _look;

        public Camera Camera => _camera;

        public Vector3 CameraPosition => _camera != null ? _camera.transform.position : transform.position;

        public Vector3 CameraForward => _camera != null ? _camera.transform.forward : transform.forward;

        private void Awake()
        {
            _bob = new HeadBobModel(_headBob);
            if (_pivot == null && _camera != null)
            {
                _pivot = _camera.transform.parent;
            }

            if (Game.IsReady)
            {
                _impulseSubscription = Game.Events.Subscribe<CameraImpulseRequested>(e => _impulses.Add(e.Intensity01, e.DurationSeconds));
            }

            _look.SetRotation(transform.eulerAngles.y, 0f);
        }

        private void OnDestroy()
        {
            _impulseSubscription?.Dispose();
        }

        public void ApplySettings(ISettingsService settings)
        {
            if (settings == null)
            {
                return;
            }

            _comfort = new CameraComfort
            {
                HeadBobEnabled = settings.GetBool(SettingKeys.HeadBob, true),
                ReduceMotion = settings.GetBool(SettingKeys.ReduceMotion, false),
                ShakeScale = settings.GetFloat(SettingKeys.CameraShakeScale, 1f)
            };
            _look.InvertY = settings.GetBool(SettingKeys.InvertY, false);
            if (_camera != null)
            {
                _camera.fieldOfView = Mathf.Clamp(settings.GetFloat(SettingKeys.FieldOfView, 70f), 60f, 100f);
            }
        }

        public void SnapTo(float yaw, float pitch)
        {
            _look.SetRotation(yaw, pitch);
            transform.rotation = Quaternion.Euler(0f, _look.Yaw, 0f);
        }

        public void OnLanded(float landingSpeed) => _bob.OnLanded(landingSpeed);

        /// <summary>Moves the view to an anchor (locker slit, seat) with limited yaw around the anchor's forward.</summary>
        public void EnterAnchor(Transform anchor, float yawHalfRange)
        {
            _anchor = anchor;
            _anchorBlend = 0f;
            _anchorStartPosition = _pivot.position;
            _anchorStartRotation = _pivot.rotation;
            _look.SetRotation(anchor.eulerAngles.y, 0f);
            _look.ConstrainYaw(anchor.eulerAngles.y, yawHalfRange);
        }

        public void ExitAnchor()
        {
            _anchor = null;
            _look.ClearYawConstraint();
        }

        public void Apply(PlayerController player, in PlayerInputFrame input, float deltaTime)
        {
            if (_pivot == null || deltaTime <= 0f)
            {
                return;
            }

            PlayerMode mode = player.Mode;
            if (mode == PlayerMode.Free || mode == PlayerMode.Hiding || mode == PlayerMode.Seated)
            {
                _look.Apply(input.LookDegrees.ToDomain());
            }

            CameraOffset shake = _impulses.Evaluate(_comfort, deltaTime);
            if (mode == PlayerMode.Dead)
            {
                ApplyDeath(player, shake, deltaTime);
                return;
            }

            _deathTime = 0f;
            if (_anchor != null && (mode == PlayerMode.Hiding || mode == PlayerMode.Seated))
            {
                _anchorBlend = Mathf.Min(1f, _anchorBlend + deltaTime / Mathf.Max(0.01f, _anchorBlendSeconds));
                float t = Mathf.SmoothStep(0f, 1f, _anchorBlend);
                Quaternion look = Quaternion.Euler(_look.Pitch + shake.EulerDegrees.x, _look.Yaw + shake.EulerDegrees.y, shake.EulerDegrees.z);
                _pivot.SetPositionAndRotation(Vector3.Lerp(_anchorStartPosition, _anchor.position, t), Quaternion.Slerp(_anchorStartRotation, look, t));
                return;
            }

            transform.rotation = Quaternion.Euler(0f, _look.Yaw, 0f);
            Vector3 horizontal = player.Velocity;
            horizontal.y = 0f;
            CameraOffset bob = _bob.Evaluate(player.Movement, horizontal.magnitude, true, _comfort, deltaTime);
            CameraOffset total = bob + shake;
            _pivot.localPosition = new Vector3(total.Position.x, player.EyeHeight + total.Position.y, total.Position.z);
            _pivot.localRotation = Quaternion.Euler(_look.Pitch + total.EulerDegrees.x, total.EulerDegrees.y, total.EulerDegrees.z);
        }

        private void ApplyDeath(PlayerController player, CameraOffset shake, float deltaTime)
        {
            // The body gives way: the view sinks and tilts over ~1.2 s (no camera snatching before that, GDD §2.3).
            _deathTime += deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, _deathTime / 1.2f);
            float height = Mathf.Lerp(player.EyeHeight, 0.25f, t);
            float roll = Mathf.Lerp(0f, _comfort.ReduceMotion ? 20f : 65f, t);
            _pivot.localPosition = new Vector3(0f, height, 0f);
            _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(_look.Pitch, 10f, t) + shake.EulerDegrees.x, 0f, roll);
        }
    }
}
