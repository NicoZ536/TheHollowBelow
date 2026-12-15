using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Engine;
using UnityEngine;
using UnityEngine.AI;

namespace HollowBelow.AI.Engine
{
    /// <summary>
    /// <see cref="INavigationAgent"/> over Unity's NavMeshAgent. The brain cannot warp the agent: movement only
    /// happens along calculated paths (the engine places enemies once when they spawn).
    /// </summary>
    public sealed class NavMeshNavigationAgent : INavigationAgent
    {
        private readonly NavMeshAgent _agent;
        private readonly NavMeshPath _path = new NavMeshPath();

        public NavMeshNavigationAgent(NavMeshAgent agent)
        {
            _agent = agent;
        }

        public Vec3 Position => _agent.transform.position.ToDomain();

        public Vec3 Forward => _agent.transform.forward.ToDomain();

        public Vec3 Velocity => _agent.velocity.ToDomain();

        public float Speed
        {
            get => _agent.speed;
            set => _agent.speed = Mathf.Max(0f, value);
        }

        public bool HasPath => _agent.isOnNavMesh && (_agent.pathPending || (_agent.hasPath && !_agent.isStopped));

        public float RemainingDistance => _agent.pathPending ? float.PositiveInfinity : _agent.remainingDistance;

        public bool SetDestination(Vec3 destination)
        {
            if (!_agent.isOnNavMesh)
            {
                return false;
            }

            _agent.isStopped = false;
            Vector3 target = destination.ToUnity();
            // Avoid re-pathing every frame towards (almost) the same point.
            if (_agent.hasPath && (_agent.destination - target).sqrMagnitude < 0.04f)
            {
                return true;
            }

            return _agent.SetDestination(target);
        }

        public void Stop()
        {
            if (_agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }
        }

        public void FaceTowards(Vec3 point, float degreesPerSecond, float deltaTime)
        {
            Vector3 dir = point.ToUnity() - _agent.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            _agent.transform.rotation = Quaternion.RotateTowards(_agent.transform.rotation, target, degreesPerSecond * deltaTime);
        }

        public bool TrySamplePosition(Vec3 position, float maxDistance, out Vec3 result)
        {
            if (NavMesh.SamplePosition(position.ToUnity(), out NavMeshHit hit, maxDistance, _agent.areaMask))
            {
                result = hit.position.ToDomain();
                return true;
            }

            result = position;
            return false;
        }

        public bool IsReachable(Vec3 destination)
        {
            return _agent.isOnNavMesh
                   && NavMesh.CalculatePath(_agent.transform.position, destination.ToUnity(), _agent.areaMask, _path)
                   && _path.status == NavMeshPathStatus.PathComplete;
        }
    }
}
