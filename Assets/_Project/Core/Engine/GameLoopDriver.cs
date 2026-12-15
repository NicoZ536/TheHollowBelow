using HollowBelow.Core.Ticking;
using UnityEngine;

namespace HollowBelow.Core.Engine
{
    /// <summary>
    /// Single MonoBehaviour that drives all <see cref="ITickable"/> systems (one native→managed call per phase).
    /// Created by <see cref="GameBootstrap"/>; lives in DontDestroyOnLoad.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class GameLoopDriver : MonoBehaviour
    {
        private TickScheduler _scheduler;

        internal void Bind(TickScheduler scheduler)
        {
            _scheduler = scheduler;
        }

        private void Update()
        {
            if (_scheduler == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            _scheduler.Run(TickPhase.EarlyUpdate, dt);
            _scheduler.Run(TickPhase.Update, dt);
        }

        private void LateUpdate()
        {
            _scheduler?.Run(TickPhase.LateUpdate, Time.deltaTime);
        }

        private void FixedUpdate()
        {
            _scheduler?.Run(TickPhase.FixedUpdate, Time.fixedDeltaTime);
        }

        private void OnApplicationQuit()
        {
            GameBootstrap.Shutdown();
        }
    }
}
