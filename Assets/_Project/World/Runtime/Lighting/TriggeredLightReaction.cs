using System;
using System.Collections;
using HollowBelow.Contracts.Settings;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Settings;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.World.Lighting
{
    public enum LightReactionKind
    {
        /// <summary>All lights of the group go dark, then recover one after another (something passed the fuse box).</summary>
        Blackout = 0,

        /// <summary>Violent flicker burst (power surge). Becomes a slow dim/brighten with reduce-flashing.</summary>
        Surge = 1,

        /// <summary>Lights switch off one after another away from the player ("something is walking towards you").</summary>
        Chase = 2
    }

    /// <summary>
    /// Staged lighting scare bound to a story trigger id. Works on a <see cref="PoweredLightGroup"/> and restores its
    /// real power state afterwards, so power logic and scares never fight over a light.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TriggeredLightReaction : MonoBehaviour
    {
        [SerializeField, Tooltip("trigger.* id that starts the reaction")]
        private string _triggerId = string.Empty;

        [SerializeField] private PoweredLightGroup _group;
        [SerializeField] private LightReactionKind _kind = LightReactionKind.Blackout;

        [SerializeField, Tooltip("Seconds until the group is fully restored.")]
        private float _duration = 4f;

        [SerializeField, Tooltip("Chase: delay between consecutive lights.")]
        private float _stepDelay = 0.35f;

        private IDisposable _subscription;
        private Coroutine _running;

        private void OnEnable()
        {
            if (Game.IsReady)
            {
                _subscription = Game.Events.Subscribe<StoryTriggerActivated>(OnTrigger);
            }
        }

        private void OnDisable()
        {
            _subscription?.Dispose();
            _subscription = null;
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
                Restore();
            }
        }

        private void OnTrigger(StoryTriggerActivated evt)
        {
            if (_group == null || !string.Equals(evt.TriggerId, _triggerId, StringComparison.Ordinal) || !_group.IsPowered)
            {
                return; // An unpowered group has nothing to react with.
            }

            if (_running != null)
            {
                StopCoroutine(_running);
            }

            _running = StartCoroutine(Run(ReduceFlashing()));
        }

        private static bool ReduceFlashing() =>
            Game.IsReady && Game.Services.TryResolve(out ISettingsService settings) && settings.GetBool(SettingKeys.ReduceFlashing, false);

        private IEnumerator Run(bool reduceFlashing)
        {
            Light[] lights = _group.MainLights;
            float[] baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++)
            {
                baseIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
            }

            switch (_kind)
            {
                case LightReactionKind.Chase:
                    for (int i = 0; i < lights.Length; i++)
                    {
                        if (lights[i] != null)
                        {
                            lights[i].enabled = false;
                        }

                        yield return new WaitForSeconds(_stepDelay);
                    }

                    yield return new WaitForSeconds(_duration);
                    break;

                case LightReactionKind.Surge:
                    float t = 0f;
                    while (t < _duration)
                    {
                        t += Time.deltaTime;
                        float k = reduceFlashing
                            ? 0.6f + 0.4f * Mathf.Cos(t * Mathf.PI / _duration * 2f)
                            : (UnityEngine.Random.value < 0.5f ? 0.05f : 1.6f);
                        for (int i = 0; i < lights.Length; i++)
                        {
                            if (lights[i] != null)
                            {
                                lights[i].intensity = baseIntensity[i] * k;
                            }
                        }

                        yield return reduceFlashing ? null : new WaitForSeconds(0.06f);
                    }

                    break;

                default:
                    _group.Apply(false);
                    yield return new WaitForSeconds(_duration * 0.6f);
                    for (int i = 0; i < lights.Length; i++)
                    {
                        yield return new WaitForSeconds(_duration * 0.4f / Mathf.Max(1, lights.Length));
                        if (lights[i] != null)
                        {
                            lights[i].enabled = true;
                        }
                    }

                    break;
            }

            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                {
                    lights[i].intensity = baseIntensity[i];
                }
            }

            Restore();
            _running = null;
        }

        private void Restore()
        {
            bool powered = Game.IsReady && Game.Services.TryResolve(out HollowBelow.Contracts.World.IPowerGridService grid) && grid.IsPowered(_group.GridId);
            _group.Apply(powered);
        }
    }
}
