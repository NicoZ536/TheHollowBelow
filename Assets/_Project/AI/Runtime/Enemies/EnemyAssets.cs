using System.Collections.Generic;
using HollowBelow.AI.Brain;
using HollowBelow.AI.Director;
using HollowBelow.AI.Horror;
using UnityEngine;

namespace HollowBelow.AI.Engine
{
    /// <summary>
    /// Enemy archetype (ARCHITECTURE §10.6): senses, speeds, timings and attack of one creature type.
    /// Defaults per <see cref="CreatureKind"/> come from <see cref="CreatureProfile"/> (context menu "Reset to defaults").
    /// </summary>
    [CreateAssetMenu(menuName = "Hollow Below/AI/Enemy Archetype", fileName = "ENEMY_New")]
    public sealed class EnemyArchetypeAsset : ScriptableObject
    {
        [Tooltip("enemy.listener / enemy.watcher / enemy.hunter (STORY_BIBLE §5)")] public string ArchetypeId = "enemy.hunter";
        public CreatureProfile Profile = CreatureProfile.DefaultHunter();

        [ContextMenu("Reset to defaults for kind")]
        public void ResetToDefaults()
        {
            switch (Profile.Kind)
            {
                case CreatureKind.Listener:
                    Profile = CreatureProfile.DefaultListener();
                    break;
                case CreatureKind.Watcher:
                    Profile = CreatureProfile.DefaultWatcher();
                    break;
                default:
                    Profile = CreatureProfile.DefaultHunter();
                    break;
            }
        }
    }

    /// <summary>Story → enemy reactions (lead requirement: enemies react to story events).</summary>
    [CreateAssetMenu(menuName = "Hollow Below/AI/Enemy Story Reactions", fileName = "AI_StoryReactions")]
    public sealed class EnemyStoryReactionsAsset : ScriptableObject
    {
        public List<EnemyReaction> Reactions = new List<EnemyReaction>();
    }

    /// <summary>Authored world horror events (visual/world kinds; acoustic phantoms belong to story-audio).</summary>
    [CreateAssetMenu(menuName = "Hollow Below/AI/Horror Event Catalog", fileName = "AI_HorrorEvents")]
    public sealed class HorrorEventCatalogAsset : ScriptableObject
    {
        public PacingConfig Pacing = new PacingConfig();
        public List<HorrorEventDefinition> Events = new List<HorrorEventDefinition>();
    }

    /// <summary>Patrol route: the child transforms in hierarchy order are the waypoints (public asset for world).</summary>
    public sealed class PatrolRouteComponent : MonoBehaviour
    {
        [SerializeField] private bool _randomOrder = true;

        public PatrolRoute Build()
        {
            var points = new List<Gameplay.Vec3>(transform.childCount);
            for (int i = 0; i < transform.childCount; i++)
            {
                Vector3 p = transform.GetChild(i).position;
                points.Add(new Gameplay.Vec3(p.x, p.y, p.z));
            }

            return new PatrolRoute(points, _randomOrder);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.8f);
            for (int i = 0; i < transform.childCount; i++)
            {
                Vector3 a = transform.GetChild(i).position;
                Gizmos.DrawWireSphere(a, 0.3f);
                if (!_randomOrder && transform.childCount > 1)
                {
                    Gizmos.DrawLine(a, transform.GetChild((i + 1) % transform.childCount).position);
                }
            }
        }
    }
}
