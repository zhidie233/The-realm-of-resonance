using System;
using System.Collections.Generic;
using Resonance.Domain.Actors;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Resonance.Actors
{
    internal sealed class ActorScope : MonoBehaviour
    {
        private LifetimeScope scope;
        private AttributeSet attributes;
        private readonly Dictionary<Type, object> fallbackServices = new Dictionary<Type, object>();

        internal static AttributeSet GetAttributes(GameObject actor)
        {
            if (!actor.TryGetComponent<ActorScope>(out var binding))
                binding = actor.AddComponent<ActorScope>();
            return binding.attributes ??= new AttributeSet();
        }

        internal static T ResolveOrCreate<T>(GameObject actor, Func<T> factory) where T : class
        {
            if (!actor.TryGetComponent<ActorScope>(out var binding))
                binding = actor.AddComponent<ActorScope>();
            if (binding.scope != null && binding.scope.Container.TryResolve(typeof(T), out var service))
                return (T)service;
            if (!binding.fallbackServices.TryGetValue(typeof(T), out var cached))
                binding.fallbackServices.Add(typeof(T), cached = factory());
            return (T)cached;
        }

        internal static void Attach(GameObject actor, LifetimeScope matchScope, Action<IContainerBuilder> configure)
        {
            if (!actor.TryGetComponent<ActorScope>(out var binding))
                binding = actor.AddComponent<ActorScope>();
            binding.Release();
            binding.fallbackServices.Clear();
            binding.scope = matchScope.CreateChild(
                builder =>
                {
                    builder.Register<AttributeSet>(Lifetime.Scoped);
                    configure(builder);
                }, "ActorScope");
            binding.attributes = binding.scope.Container.Resolve<AttributeSet>();
        }

        internal void Release()
        {
            if (scope != null) scope.Dispose();
            scope = null;
            attributes = null;
        }

        private void OnDestroy() => Release();
    }
}
