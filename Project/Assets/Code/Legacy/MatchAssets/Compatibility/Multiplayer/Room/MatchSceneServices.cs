using System;
using System.Collections.Generic;
using Resonance.Actors;
using Resonance.Bots;
using Resonance.Combat;
using Resonance.Core;
using Resonance.Match;
using Resonance.UI;
using Resonance.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

namespace Resonance.Multiplayer
{
    internal sealed class MatchSceneServices
    {
        private readonly Scene scene;
        private readonly Dictionary<Type, Component> services = new Dictionary<Type, Component>();

        internal MatchSceneServices(Scene scene, ProjectConfigRoot rules)
        {
            this.scene = scene;
            Rules = rules;
        }

        internal ProjectConfigRoot Rules { get; }
        internal GameController Game => Find<GameController>();
        internal LobbyMenu Menu => Find<LobbyMenu>();
        internal UIReferences Hud => Find<UIReferences>(() => UIReferences.Instance);
        internal ReticlePainter Reticle => Find<ReticlePainter>(() => ReticlePainter.Instance);
        internal EquipmentScreen Equipment => Find<EquipmentScreen>(() => EquipmentScreen.Instance);
        internal IFirearmDropService Pickups => Find<IFirearmDropService>();
        internal KillReportEntry KillReport => Find<KillReportEntry>();
        internal AIManager Bots => Find<AIManager>();
        internal AudioManager Audio => Find<AudioManager>(() => AudioManager.Instance);
        internal DamageIndicator HitIndicator => Find<DamageIndicator>(() => DamageIndicator.Instance);
        internal DeathCam KillCamera => Find<DeathCam>(() => DeathCam.Instance);
        internal ObjectRecycler Pool => Find<ObjectRecycler>(() => ObjectRecycler.Instance);

        internal static MatchSceneServices ForActor(GameObject owner)
        {
            var actor = owner.transform.root.gameObject;
            return ActorScope.ResolveOrCreate(actor,
                () => new MatchSceneServices(actor.scene, RuntimeScope.Root.Container.Resolve<ProjectConfigRoot>()));
        }

        private T Find<T>(Func<T> fallback = null) where T : class
        {
            if (services.TryGetValue(typeof(T), out var known) && known != null)
                return (T)(object)known;
            T service = null;
            if (scene.IsValid() && scene.isLoaded)
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    var candidate = root.GetComponentInChildren<T>();
                    if (candidate is not Component component || component == null) continue;
                    service = candidate;
                    break;
                }
            }
            if (service == null) service = fallback?.Invoke();
            if (service is Component found && found != null) services[typeof(T)] = found;
            return service;
        }
    }
}
