using System.Collections;
using System.Linq;
using NUnit.Framework;
using Photon.Pun;
using Resonance.Core;
using Resonance.Domain.Networking;
using Resonance.Multiplayer.Fusion;
using Resonance.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;

namespace Resonance.Tests.PlayMode
{
    public sealed class MainMenuTests
    {
        private INetworkSession menuSession;
        private Scene menuMap;
        private GameModeSettings testedVisibility;
        private bool previousVisibility;
        [UnityTest]
        public IEnumerator MainMenuUsesFusionAndOpensPlayerSettings()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;

            var lobby = Object.FindObjectOfType<LobbyUI>();
            Assert.That(lobby.name, Is.EqualTo("Canvas [Default Menu]"));
            Assert.That(Object.FindObjectOfType<FusionLobbyPanel>(), Is.Not.Null);
            Assert.That(Object.FindObjectOfType<InputSystemUIInputModule>(), Is.Not.Null);
            Assert.That(Camera.allCamerasCount, Is.GreaterThan(0));
            Assert.That(PhotonNetwork.IsConnected, Is.False);
            lobby.ShowFusionHome();

            var roomList = lobby.GetComponentInChildren<LobbyRoomList>(true);
            var joined = false;
            roomList.Render(new[]
            {
                new LobbyRoomRow(new NetworkRoomSummary("regression room", 3, 4), () => joined = true),
            });
            var rendered = roomList.roomListHandler.Panel.GetComponentsInChildren<RoomListItemUI>(true)
                .Single(row => row.gameObject != roomList.roomListHandler.Prefab);
            rendered.JoinButton.GetComponent<Button>().onClick.Invoke();
            Assert.That(joined, Is.True);
            roomList.Render(System.Array.Empty<LobbyRoomRow>());
            Assert.That(rendered.gameObject.activeSelf, Is.False);

            Submit(lobby.windows.Single(window => window.Name == "host").MenuButton);
            var creator = lobby.GetComponentInChildren<LobbyRoomCreatorUI>();
            Assert.That(creator.RoomName, Is.Not.Empty);
            Assert.That(creator.MapSettingsSelector.optionsNames, Is.EqualTo(new[] { "小镇", "测试" }));
            Assert.That(creator.MaxPlayersSelector.optionsNames, Does.Contain("4 人"));
            Assert.That(creator.TimeLimitSelector.optionsNames, Is.Not.Empty);
            Assert.That(creator.GameGoalSelector.optionsNames, Is.Not.Empty);

            var top = lobby.windows.Single(window => window.Name == "top menu").UIRoot;
            Submit(top.GetComponentsInChildren<Button>(true).Single(button => button.name == "Options"));
            yield return null;
            Assert.That(Object.FindObjectOfType<SettingsManager>(), Is.Not.Null);
            Assert.That(creator.gameObject.activeInHierarchy, Is.False);

            Submit(lobby.windows.Single(window => window.Name == "home").MenuButton);
            yield return null;
            Assert.That(lobby.windows.Single(window => window.Name == "home").UIRoot.activeInHierarchy, Is.True);
            Assert.That(PhotonNetwork.IsConnected, Is.False);
        }

        [UnityTest]
        public IEnumerator MainMenuOnlyBindsKeyboardAndMouse()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;

            var lobby = Object.FindObjectOfType<LobbyUI>();
            Assert.That(lobby.GetComponentsInChildren<InputDeviceSwitcher>(true).All(switcher => !switcher.gameObject.activeSelf));
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                var module = Object.FindObjectOfType<InputSystemUIInputModule>();
                var controls = module.move.action.controls.Concat(module.submit.action.controls)
                    .Concat(module.leftClick.action.controls).ToArray();
                Assert.That(controls.Any(control => control.device == keyboard), Is.True);
                Assert.That(controls.Any(control => control.device == mouse), Is.True);
                Assert.That(controls.All(control => control.device is Keyboard || control.device is Mouse), Is.True);
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest, Explicit("Uses the configured Photon Cloud application.")]
        public IEnumerator MainMenuCreatesARoomAndReturnsWhenTheSessionCloses()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var lobby = Object.FindObjectOfType<LobbyUI>();
            lobby.EnterName(lobby.PlayerNameField);
            var home = lobby.windows.Single(window => window.Name == "home").UIRoot;
            float loginDeadline = Time.realtimeSinceStartup + 20;
            while (!home.activeInHierarchy && Time.realtimeSinceStartup < loginDeadline) yield return null;
            Assert.That(home.activeInHierarchy, Is.True, "Fusion did not finish verifying the nickname.");
            Submit(lobby.windows.Single(window => window.Name == "host").MenuButton);
            var creator = lobby.GetComponentInChildren<LobbyRoomCreatorUI>();
            menuSession = RuntimeScope.Root.Container.Resolve<INetworkSession>();
            testedVisibility = creator.CurrentGameMode;
            previousVisibility = testedVisibility.HideRoomAfterStart;
            testedVisibility.HideRoomAfterStart = true;
            Submit(creator.GetComponentsInChildren<Button>().Single(button => button.name == "Create"));

            var deadline = Time.realtimeSinceStartup + 30;
            var readyRoom = lobby.GetComponentInChildren<FusionReadyRoomView>(true);
            var start = readyRoom.GetComponentsInChildren<Button>(true).Single(button => button.name == "Master Start");
            while ((!start.gameObject.activeInHierarchy || !start.interactable) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(menuSession.IsOpen, Is.True);
            Assert.That(start.gameObject.activeInHierarchy, Is.True);
            Assert.That(Object.FindObjectOfType<FusionSandboxArena>(), Is.Null);
            Submit(start);

            FusionSandboxArena map = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                map = Object.FindObjectOfType<FusionSandboxArena>();
                if (menuSession.IsOpen && map != null && map.Object != null && map.Object.IsValid &&
                    SceneManager.GetActiveScene() == map.gameObject.scene) break;
                yield return null;
            }
            Assert.That(menuSession.IsOpen, Is.True);
            Assert.That(menuSession.IsAuthority, Is.True);
            Assert.That(map, Is.Not.Null);
            menuMap = map.gameObject.scene;
            var hud = menuMap.GetRootGameObjects().Single(root => root.name == "Fusion Match HUD(Clone)");
            var healthBar = hud.GetComponentsInChildren<Image>().Single(image => image.name == "HealthBar");
            while (healthBar.fillAmount == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(healthBar.fillAmount, Is.GreaterThan(0));
            var controls = hud.GetComponentsInChildren<CanvasRenderer>().Select(control => control.name).ToArray();
            Assert.That(controls, Does.Contain("AmmoText"));
            Assert.That(controls, Does.Contain("RoomTime"));
            Assert.That(controls, Does.Contain("ResonanceValue"));
            Assert.That(PhotonNetwork.IsConnected, Is.False);

            var equipment = hud.GetComponentsInChildren<CanvasGroup>(true)
                .Single(group => group.transform.parent.name == "Equipment");
            var actor = map.Runner.GetPlayerObject(map.Runner.LocalPlayer).GetComponent<FusionSandboxActor>();
            int slot = Enumerable.Range(0, 4).First(index => index != actor.WeaponSlot && actor.WeaponForSlot(index) != null);
            var previousInput = map.InputSource;
            map.InputSource = () => new FusionSandboxInput { WeaponSlot = (byte)(slot + 1), PlayerClass = (byte)actor.PlayerClassIndex };
            float equipmentDeadline = Time.realtimeSinceStartup + 15f;
            try
            {
                while ((!equipment.gameObject.activeInHierarchy || equipment.alpha < 0.99f) &&
                    Time.realtimeSinceStartup < equipmentDeadline) yield return null;
                Assert.That(actor.WeaponSlot, Is.EqualTo(slot));
                Assert.That(equipment.gameObject.activeInHierarchy, Is.True, "Weapon switching did not reveal the slot display.");
                Assert.That(equipment.alpha, Is.GreaterThanOrEqualTo(0.99f));
                while (equipment.gameObject.activeInHierarchy && Time.realtimeSinceStartup < equipmentDeadline) yield return null;
                Assert.That(equipment.gameObject.activeInHierarchy, Is.False, "The slot display did not hide after switching.");
            }
            finally
            {
                map.InputSource = previousInput;
            }

            deadline = Time.realtimeSinceStartup + 10f;
            while ((map.Runner.SessionInfo.IsOpen || map.Runner.SessionInfo.IsVisible) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(map.Runner.SessionInfo.IsOpen, Is.False, "The started room still accepts joins.");
            Assert.That(map.Runner.SessionInfo.IsVisible, Is.False, "The started room is still listed.");
            var warning = hud.GetComponentsInChildren<TMP_Text>(true).Single(label => label.transform.parent.name == "AFK");
            var flow = ProjectConfigRoot.Instance.rules.flow;
            bool previousWatch = flow.watchIdlePlayers;
            float previousLimit = flow.idleKickTime;
            flow.watchIdlePlayers = true;
            flow.idleKickTime = 9f;
            try
            {
                yield return null;
                yield return null;
                Assert.That(warning.gameObject.activeInHierarchy, Is.True, "The authored idle warning did not appear.");
            }
            finally
            {
                flow.watchIdlePlayers = previousWatch;
                flow.idleKickTime = previousLimit;
            }

            var transportShutdown = map.Runner.Shutdown(destroyGameObject: false);
            while (!transportShutdown.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(transportShutdown.IsCompleted, Is.True);
            transportShutdown.GetAwaiter().GetResult();

            while (SceneManager.GetActiveScene().name != "MainMenu" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MainMenu"));
            Assert.That(menuMap.isLoaded, Is.False);
        }

        private static void Submit(Button button)
        {
            ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
        }

        [UnityTearDown]
        public IEnumerator RemoveMainMenuBeforeOtherTests()
        {
            if (testedVisibility != null)
            {
                testedVisibility.HideRoomAfterStart = previousVisibility;
                testedVisibility = null;
            }
            var mainMenu = SceneManager.GetSceneByName("MainMenu");
            if (!mainMenu.isLoaded && menuSession == null) yield break;

            var isolated = SceneManager.CreateScene("After Main Menu Test");
            SceneManager.SetActiveScene(isolated);
            if (mainMenu.isLoaded) yield return SceneManager.UnloadSceneAsync(mainMenu);
            if (menuSession != null)
            {
                var closing = menuSession.CloseAsync();
                while (!closing.IsCompleted) yield return null;
                closing.GetAwaiter().GetResult();
                menuSession = null;
                Assert.That(menuMap.isLoaded, Is.False);
            }
            if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();
            var deadline = Time.realtimeSinceStartup + 5;
            while (PhotonNetwork.IsConnected && Time.realtimeSinceStartup < deadline) yield return null;
        }
    }
}
