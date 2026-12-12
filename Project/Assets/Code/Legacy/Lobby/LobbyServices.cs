using System;
using System.Collections.Generic;
using Resonance.Core;
using Resonance.UI;
using Resonance.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

namespace Resonance.Multiplayer
{
    internal sealed class LobbyServices
    {
        private readonly Scene scene;
        private readonly IObjectResolver root;
        private readonly Dictionary<Type, Component> views = new Dictionary<Type, Component>();

        internal LobbyServices(Scene scene, IObjectResolver root)
        {
            this.scene = scene;
            this.root = root;
        }

        internal ProjectConfigRoot Rules => root.Resolve<ProjectConfigRoot>();
        internal NetworkWrapper Network => NetworkWrapper.GetOrCreate();
        internal AudioManager Audio => Find<AudioManager>() ?? UnityEngine.Object.FindObjectOfType<AudioManager>();
        internal LobbyUI View => Find<LobbyUI>();
        internal LobbyLoadingScreen Loading => Find<LobbyLoadingScreen>();
        internal ILobbyChat Messenger => Find<ILobbyChat>();
        internal ReadyRoomHandler ReadyRoom => Find<ReadyRoomHandler>();
        internal LobbyRoomCreatorUI RoomCreatorView => Find<LobbyRoomCreatorUI>() ?? View?.GetComponentInChildren<LobbyRoomCreatorUI>(true);
        internal LobbyRoomList RoomList => Find<LobbyRoomList>();
        internal LobbyRoomCreator RoomCreator => Find<LobbyRoomCreator>();

        private T Find<T>() where T : class
        {
            if (views.TryGetValue(typeof(T), out var prior) && prior != null)
                return (T)(object)prior;

            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var rootObject in scene.GetRootGameObjects())
            {
                var view = rootObject.GetComponentInChildren<T>();
                if (view is not Component component) continue;
                views[typeof(T)] = component;
                return view;
            }
            return null;
        }
    }
}
