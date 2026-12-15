using System;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using HollowBelow.World.Audio;
using HollowBelow.World.Bootstrap;
using HollowBelow.World.Domain;
using HollowBelow.World.Hum;
using HollowBelow.World.Lighting;
using HollowBelow.World.Power;
using HollowBelow.World.Spawning;
using HollowBelow.World.Streaming;
using HollowBelow.World.Triggers;
using UnityEngine;

[assembly: ServiceInstaller(typeof(WorldInstaller), ServiceInstallOrder.World)]

namespace HollowBelow.World.Bootstrap
{
    /// <summary>
    /// Registers the world-environment services. Contracts: <see cref="ILevelStreamingService"/>, <see cref="ISpawnPointRegistry"/>,
    /// <see cref="IPowerGridService"/>, <see cref="IHumField"/>. Additional world services (resolvable by concrete type): <see cref="FacilityLayout"/>,
    /// <see cref="TriggerMemory"/>, <see cref="FlickerDriver"/>, <see cref="ZoneAmbienceDirector"/>.
    /// </summary>
    public sealed class WorldInstaller : IServiceInstaller
    {
        /// <summary>Resources path of the facility layout (Assets/_Project/World/Resources/World/FacilityLayout.json).</summary>
        public const string LayoutResourcePath = "World/FacilityLayout";

        public void Install(IServiceRegistry registry, InstallContext context)
        {
            FacilityLayout layout = LoadLayout();
            registry.Register(layout);

            var power = new PowerGridService(layout, context.EventBus, registry);
            registry.Register<IPowerGridService>(power);

            var hum = new HumFieldService(layout, context.EventBus, registry);
            registry.Register<IHumField>(hum);
            registry.Register(hum);

            var spawns = new SpawnPointRegistry(layout);
            registry.Register<ISpawnPointRegistry>(spawns);

            var streaming = new LevelStreamingService(layout, context.EventBus, new UnitySceneLoader(), StreamingBudget.MacBookNeo, registry);
            registry.Register<ILevelStreamingService>(streaming);
            registry.Register(streaming);

            registry.Register(new TriggerMemory(registry));
            registry.Register(new FlickerDriver(registry, context.EventBus));
            registry.Register(new ZoneAmbienceDirector(layout, context.EventBus, registry));
        }

        public static FacilityLayout LoadLayout()
        {
            TextAsset asset = Resources.Load<TextAsset>(LayoutResourcePath);
            if (asset == null)
            {
                throw new InvalidOperationException("Facility layout not found at Resources/" + LayoutResourcePath + ".json");
            }

            FacilityLayout layout = FacilityLayoutReader.Parse(asset.text);
            Resources.UnloadAsset(asset);
            Log.Info(WorldLog.Channel, "Facility layout: " + layout.Zones.Count + " zones, " + layout.Rooms.Count + " rooms, " + layout.Connections.Count + " connections.");
            return layout;
        }
    }
}
