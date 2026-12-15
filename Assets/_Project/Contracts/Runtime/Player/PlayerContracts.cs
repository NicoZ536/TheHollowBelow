using System;
using UnityEngine;

namespace HollowBelow.Contracts.Player
{
    public readonly struct PlayerPose
    {
        public PlayerPose(Vector3 position, Vector3 eyePosition, Vector3 forward, bool isCrouching, bool isHidden)
        {
            Position = position;
            EyePosition = eyePosition;
            Forward = forward;
            IsCrouching = isCrouching;
            IsHidden = isHidden;
        }

        /// <summary>Feet position.</summary>
        public Vector3 Position { get; }

        /// <summary>Camera position.</summary>
        public Vector3 EyePosition { get; }

        public Vector3 Forward { get; }

        public bool IsCrouching { get; }

        /// <summary>True while inside a hiding spot.</summary>
        public bool IsHidden { get; }
    }

    /// <summary>Read access to the player for streaming, audio, story and AI. Implemented by gameplay-ai.</summary>
    public interface IPlayerLocator
    {
        bool HasPlayer { get; }

        bool TryGetPose(out PlayerPose pose);

        /// <summary>Root transform for attaching/following (do not modify). Null when no player exists.</summary>
        Transform PlayerRoot { get; }
    }

    /// <summary>Spawning control for the session flow (new game, load, respawn). Implemented by gameplay-ai.</summary>
    public interface IPlayerSpawner
    {
        void Spawn(Vector3 position, Quaternion rotation);

        void Teleport(Vector3 position, Quaternion rotation);

        void Despawn();
    }

    /// <summary>
    /// Reference-counted player input lock (cutscenes, menus, document reading, loading).
    /// Dispose the returned token to release. Implemented by gameplay-ai.
    /// </summary>
    public interface IPlayerInputLock
    {
        bool IsLocked { get; }

        IDisposable Acquire(string reason);
    }

    public readonly struct PlayerSpawned
    {
        public PlayerSpawned(Vector3 position)
        {
            Position = position;
        }

        public Vector3 Position { get; }
    }

    /// <summary>Request for a short camera shake. Gameplay camera applies it, scaled by accessibility setting.</summary>
    public readonly struct CameraImpulseRequested
    {
        public CameraImpulseRequested(float intensity01, float durationSeconds)
        {
            Intensity01 = intensity01;
            DurationSeconds = durationSeconds;
        }

        public float Intensity01 { get; }

        public float DurationSeconds { get; }
    }
}
