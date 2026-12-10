using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Il2CppInterop.Runtime;
using MelonLoader;
using TrainGoesRight.ModKit;
using TrainGoesRight.ModKit.Core;
using TrainGoesRight.ModKit.Game;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Il2CppTMPro;

namespace TrainGoesRight.MultiplayerMod
{
    /// <summary>
    /// Native-looking main-menu button and lobby panel, built by cloning the
    /// game's own New Game button and Settings parchment panel.
    /// </summary>
    public sealed class MultiplayerUI
    {
        private const string MenuButtonPath = "Canvas/AspectRatioFilter/ButtonRegion/Four/WishlistButton/Button";
        private const string SettingsPanelPath = "Canvas/Panel";

        private readonly MultiplayerMod _mod;
        private GameObject _canvasRoot;
        private GameObject _panel;
        private GameObject _content;
        private GameObject _hostBar;
        private GameObject _hostBarContent;
        private bool _menuButtonCreated;
        private bool _panelBuilt;
        private bool _waitingForSettingsPanel;
        private bool _hostBarBuilt;
        private bool _lobbyOpen;
        private readonly List<string> _saves = new List<string>();
        private int _saveIndex;
        private int _maxPlayers = 4;
        private bool _privateLobby;
        private bool _cheats;
        private bool _timeLock;
        private GameObject _menuButton;
        private bool _pendingBrowser;
        private GameObject _saveButton;
        private GameObject _maxButton;
        private GameObject _privacyButton;
        private GameObject _cheatsButton;
        private GameObject _timeButton;
        private GameObject _codeText;
        private GameObject _privacyHostButton;
        private GameObject _createButton;
        private GameObject _backButton;
        private GameObject _browseButton;
        private GameObject _inviteButton;
        private GameObject _leaveButton;
        private GameObject _hideButton;
        private GameObject _browserPanel;
        private GameObject _browserContent;
        private GameObject _browserStatus;
        private GameObject _publicTab;
        private GameObject _friendsTab;
        private readonly List<GameObject> _browserRows = new List<GameObject>();
        private static readonly Dictionary<GameObject, string> TextCache =
            new Dictionary<GameObject, string>();
        private float _lastBrowserRefresh;
        private bool _browserOpen;
        private bool _browserFriends;

        public MultiplayerUI(MultiplayerMod mod)
        {
            _mod = mod;
            LoadSaves();
        }

        public void Update()
        {
            try
            {
                if (SceneManager.GetActiveScene().name == "MainMenu")
                {
                    EnsureMenuButton();
                }

                if (_menuButton != null)
                {
                    SetText(_menuButton, "MULTIPLAYER");
                }

                if (_pendingBrowser && _panelBuilt)
                {
                    _pendingBrowser = false;
                    OpenBrowser();
                }

                if (Coop.IsHost)
                {
                    EnsureHostBar();
                    UpdateHostBar();
                }

                if (_waitingForSettingsPanel && !_panelBuilt)
                {
                    var template = ReflectionUtil.FindGameObject(SettingsPanelPath);
                    if (template != null)
                    {
                        _waitingForSettingsPanel = false;
                        BuildLobbyPanel();
                        if (_panel != null)
                        {
                            _lobbyOpen = true;
                            _panel.SetActive(true);
                        }
                    }
                }

                if (_lobbyOpen && _panel != null && !_panel.activeSelf)
                {
                    _panel.SetActive(true);
                }

                if (_lobbyOpen && _panelBuilt && Time.realtimeSinceStartup - _lastBrowserRefresh > 0.5f)
                {
                    RefreshLobbyLabels();
                    _lastBrowserRefresh = Time.realtimeSinceStartup;
                }

                if (_browserOpen && Time.realtimeSinceStartup - _lastBrowserRefresh > 0.5f)
                {
                    RefreshBrowser();
                    _lastBrowserRefresh = Time.realtimeSinceStartup;
                }

                if (_panelBuilt)
                {
                    var originalPanel = ReflectionUtil.FindGameObject(SettingsPanelPath);
                    if (originalPanel != null && originalPanel != _panel && originalPanel.activeSelf)
                    {
                        originalPanel.SetActive(false);
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Multiplayer UI: " + ex.Message);
            }
        }

        private void EnsureMenuButton()
        {
            if (_menuButtonCreated)
            {
                return;
            }

            var original = ReflectionUtil.FindGameObject(MenuButtonPath);
            if (original == null)
            {
                return;
            }

            // Clone the Wishlist button into its own slot. Keep the original
            // parent scripts intact for the menu layout, and disable only the
            // clone's non-UI scripts so its store click/re-localization cannot
            // run.
            var clone = UnityEngine.Object.Instantiate(original, original.transform.parent);
            var go = ReflectionUtil.AsGameObject(clone);
            go.name = "MultiplayerButton";
            go.SetActive(true);
            _menuButton = go;
            var originalRect = original.GetComponent<RectTransform>();
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = originalRect.anchorMin;
            rect.anchorMax = originalRect.anchorMax;
            rect.pivot = originalRect.pivot;
            rect.anchoredPosition = originalRect.anchoredPosition;
            rect.sizeDelta = originalRect.sizeDelta;
            original.SetActive(false);
            DisableClonedScripts(go);
            SetText(go, "MULTIPLAYER");

            _menuButtonCreated = true;
            try
            {
                var button = go.GetComponent<Button>();
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    AddClick(button, OpenLobby);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Multiplayer button listener: " + ex.Message);
            }

            MelonLogger.Msg("Multiplayer main-menu button created");
        }

        private void EnsureCanvas()
        {
            if (_canvasRoot != null)
            {
                return;
            }

            _canvasRoot = new GameObject("MultiplayerCanvas");
            UnityEngine.Object.DontDestroyOnLoad(_canvasRoot);
            var canvas = _canvasRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = _canvasRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRoot.AddComponent<GraphicRaycaster>();
        }

        private void OpenLobby()
        {
            EnsureCanvas();
            if (!_panelBuilt)
            {
                var template = ReflectionUtil.FindGameObject(SettingsPanelPath);
                if (template == null)
                {
                    // The settings panel is instantiated by the Settings button;
                    // click it, then clone on the next frame.
                    var settingsButton = ReflectionUtil.FindGameObject(
                        "Canvas/AspectRatioFilter/ButtonRegion/Two/SettingsButton/Button");
                    var button = settingsButton?.GetComponent<Button>();
                    if (button != null)
                    {
                        button.onClick.Invoke();
                        _waitingForSettingsPanel = true;
                        return;
                    }
                }

                BuildLobbyPanel();
            }

            if (_panel == null)
            {
                return;
            }

            _lobbyOpen = true;
            _panel.SetActive(true);
            RefreshLobbyLabels();
        }

        private void BuildLobbyPanel()
        {
            var template = ReflectionUtil.FindGameObject(SettingsPanelPath);
            if (template == null)
            {
                MelonLogger.Warning("Settings panel template not found");
                return;
            }

            var clone = UnityEngine.Object.Instantiate(template, _canvasRoot.transform);
            _panel = ReflectionUtil.AsGameObject(clone);
            if (_panel == null)
            {
                return;
            }

            _panel.name = "MultiplayerLobbyPanel";
            _panel.SetActive(true);
            DisableClonedScripts(_panel);
            template.SetActive(false);
            var rect = _panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(760, 600);

            var tabView = FindChild(_panel, "OuterContainer/InnerContainer/TabView");
            if (tabView != null)
            {
                tabView.SetActive(false);
            }

            var title = FindChild(_panel, "OuterContainer/InnerContainer/Header/SettingsText");
            SetText(title, "MULTIPLAYER");

            _content = new GameObject("LobbyContent", Il2CppType.From(typeof(RectTransform)));
            _content.transform.SetParent(_panel.transform.Find("OuterContainer/InnerContainer"), false);
            var contentRect = _content.GetComponent<RectTransform>();
            contentRect.anchorMin = Vector2.zero;
            contentRect.anchorMax = Vector2.one;
            contentRect.offsetMin = new Vector2(40, 30);
            contentRect.offsetMax = new Vector2(-40, -70);

            var buttonTemplate = FindDescendant(_panel, "CloseButton");
            _saveButton = CreateButton(buttonTemplate, _content.transform, "SaveButton", "Save: ...",
                new Vector2(0, 105), new Vector2(520, 44), CycleSave);
            _maxButton = CreateButton(buttonTemplate, _content.transform, "MaxButton", "Max players: 4",
                new Vector2(0, 50), new Vector2(520, 44), CycleMax);
            _privacyButton = CreateButton(buttonTemplate, _content.transform, "PrivacyButton", "Lobby: Public",
                new Vector2(0, -5), new Vector2(520, 44), TogglePrivacy);
            _cheatsButton = CreateButton(buttonTemplate, _content.transform, "CheatsButton", "Cheats: OFF",
                new Vector2(0, -60), new Vector2(520, 44), ToggleCheats);
            _timeButton = CreateButton(buttonTemplate, _content.transform, "TimeButton", "Time lock: OFF",
                new Vector2(0, -115), new Vector2(520, 44), ToggleTime);

            _browseButton = CreateButton(buttonTemplate, _content.transform, "BrowseButton", "BROWSE LOBBIES",
                new Vector2(0, -165), new Vector2(520, 44), OpenBrowser);
            _createButton = CreateButton(buttonTemplate, _content.transform, "CreateButton", "CREATE LOBBY",
                new Vector2(-140, -220), new Vector2(250, 48), CreateLobby);
            _backButton = CreateButton(buttonTemplate, _content.transform, "BackButton", "BACK",
                new Vector2(140, -220), new Vector2(250, 48), CloseLobby);

            _panelBuilt = true;
        }

        private void EnsureHostBar()
        {
            if (_hostBarBuilt)
            {
                return;
            }

            var template = _panel ?? ReflectionUtil.FindGameObject(SettingsPanelPath);
            if (template == null)
            {
                return;
            }

            EnsureCanvas();
            var clone = UnityEngine.Object.Instantiate(template, _canvasRoot.transform);
            _hostBar = ReflectionUtil.AsGameObject(clone);
            _hostBar.name = "MultiplayerHostBar";
            _hostBar.SetActive(true);
            DisableClonedScripts(_hostBar);
            var rect = _hostBar.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(20, -20);
            rect.sizeDelta = new Vector2(520, 250);

            var tabView = FindChild(_hostBar, "OuterContainer/InnerContainer/TabView");
            if (tabView != null)
            {
                tabView.SetActive(false);
            }

            SetText(FindChild(_hostBar, "OuterContainer/InnerContainer/Header/SettingsText"), "LOBBY");
            var buttonTemplate = FindDescendant(_hostBar, "CloseButton");
            _hostBarContent = new GameObject("HostContent", Il2CppType.From(typeof(RectTransform)));
            _hostBarContent.transform.SetParent(_hostBar.transform.Find("OuterContainer/InnerContainer"), false);
            var contentRect = _hostBarContent.GetComponent<RectTransform>();
            contentRect.anchorMin = Vector2.zero;
            contentRect.anchorMax = Vector2.one;
            contentRect.offsetMin = new Vector2(30, 20);
            contentRect.offsetMax = new Vector2(-30, -60);

            _codeText = CreateButton(buttonTemplate, _hostBarContent.transform, "CodeText", "Code: ...",
                new Vector2(0, 55), new Vector2(420, 40), () => Coop.Invite());
            _privacyHostButton = CreateButton(buttonTemplate, _hostBarContent.transform, "HostPrivacy",
                "Lobby: Public", new Vector2(0, 5), new Vector2(420, 40), ToggleHostPrivacy);
            _inviteButton = CreateButton(buttonTemplate, _hostBarContent.transform, "InviteButton",
                "INVITE FRIENDS", new Vector2(0, -45), new Vector2(420, 40), () => Coop.Invite());
            _leaveButton = CreateButton(buttonTemplate, _hostBarContent.transform, "LeaveButton",
                "LEAVE LOBBY", new Vector2(0, -95), new Vector2(420, 40), LeaveLobby);
            _hideButton = CreateButton(buttonTemplate, _hostBarContent.transform, "HideButton",
                "HIDE", new Vector2(0, -145), new Vector2(420, 40), () => _hostBar.SetActive(false));

            _hostBarBuilt = true;
        }

        private void UpdateHostBar()
        {
            if (_hostBar == null || !_hostBar.activeSelf)
            {
                return;
            }

            var id = Coop.LobbyId;
            SetText(_codeText, "Code: " + (string.IsNullOrEmpty(id) ? "creating..." : id));
            SetText(_privacyHostButton, "Lobby: " + (Coop.IsPrivate ? "Private" : "Public"));
            SetText(_inviteButton, "INVITE FRIENDS");
            SetText(_leaveButton, "LEAVE LOBBY");
            SetText(_hideButton, "HIDE");
        }

        public void OpenBrowserPage(bool friends = false)
        {
            if (!_panelBuilt)
            {
                _pendingBrowser = true;
                OpenLobby();
                if (!_panelBuilt)
                {
                    return;
                }
            }

            OpenBrowser();
            if (friends)
            {
                SwitchBrowser(true);
            }
        }

        private void OpenBrowser()
        {
            if (!_panelBuilt)
            {
                return;
            }

            if (_browserPanel == null)
            {
                BuildBrowserPanel();
            }

            if (_browserPanel == null)
            {
                return;
            }

            _browserOpen = true;
            _lobbyOpen = false;
            _panel.SetActive(false);
            _browserPanel.SetActive(true);
            _browserFriends = false;
            Coop.RefreshPublicLobbies();
            RefreshBrowser();
        }

        private void CloseBrowser()
        {
            _browserOpen = false;
            if (_browserPanel != null)
            {
                _browserPanel.SetActive(false);
            }

            _lobbyOpen = true;
            if (_panel != null)
            {
                _panel.SetActive(true);
            }
        }

        private void BuildBrowserPanel()
        {
            if (_panel == null)
            {
                return;
            }

            var clone = UnityEngine.Object.Instantiate(_panel, _canvasRoot.transform);
            _browserPanel = ReflectionUtil.AsGameObject(clone);
            _browserPanel.name = "MultiplayerBrowserPanel";
            _browserPanel.SetActive(true);
            DisableClonedScripts(_browserPanel);
            var rect = _browserPanel.GetComponent<RectTransform>();
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(760, 600);

            var lobbyContent = FindDescendant(_browserPanel, "LobbyContent");
            if (lobbyContent != null)
            {
                lobbyContent.SetActive(false);
            }

            SetText(FindChild(_browserPanel, "OuterContainer/InnerContainer/Header/SettingsText"), "LOBBIES");

            var buttonTemplate = FindDescendant(_browserPanel, "CloseButton");
            _browserContent = new GameObject("BrowserContent", Il2CppType.From(typeof(RectTransform)));
            _browserContent.transform.SetParent(
                _browserPanel.transform.Find("OuterContainer/InnerContainer"), false);
            var contentRect = _browserContent.GetComponent<RectTransform>();
            contentRect.anchorMin = Vector2.zero;
            contentRect.anchorMax = Vector2.one;
            contentRect.offsetMin = new Vector2(40, 30);
            contentRect.offsetMax = new Vector2(-40, -70);

            _browserStatus = CreateButton(buttonTemplate, _browserContent.transform, "BrowserStatus",
                "Public lobbies", new Vector2(0, 125), new Vector2(520, 42), RefreshBrowser);
            _publicTab = CreateButton(buttonTemplate, _browserContent.transform, "PublicTab", "PUBLIC",
                new Vector2(-130, 80), new Vector2(240, 38), () => SwitchBrowser(false));
            _friendsTab = CreateButton(buttonTemplate, _browserContent.transform, "FriendsTab", "FRIENDS",
                new Vector2(130, 80), new Vector2(240, 38), () => SwitchBrowser(true));

            for (var i = 0; i < 5; i++)
            {
                var row = CreateButton(buttonTemplate, _browserContent.transform, "LobbyRow" + i,
                    "No lobbies", new Vector2(0, 35 - i * 45), new Vector2(520, 38), () => { });
                _browserRows.Add(row);
            }

            CreateButton(buttonTemplate, _browserContent.transform, "BrowserRefresh", "REFRESH",
                new Vector2(-130, -205), new Vector2(240, 40), RefreshBrowser);
            CreateButton(buttonTemplate, _browserContent.transform, "BrowserBack", "BACK",
                new Vector2(130, -205), new Vector2(240, 40), CloseBrowser);
        }

        private void SwitchBrowser(bool friends)
        {
            _browserFriends = friends;
            if (friends)
            {
                Coop.RefreshFriendLobbies();
            }
            else
            {
                Coop.RefreshPublicLobbies();
            }

            RefreshBrowser();
        }

        private void RefreshBrowser()
        {
            if (!_browserOpen)
            {
                return;
            }

            SetText(FindChild(_browserPanel, "OuterContainer/InnerContainer/Header/SettingsText"), "LOBBIES");
            SetText(_publicTab, "PUBLIC");
            SetText(_friendsTab, "FRIENDS");
            var entries = _browserFriends ? Coop.FriendLobbies : Coop.PublicLobbies;
            SetText(_browserStatus, _browserFriends
                ? "Friends' lobbies (" + entries.Count + ")"
                : "Public lobbies (" + entries.Count + ")");

            for (var i = 0; i < _browserRows.Count; i++)
            {
                var row = _browserRows[i];
                if (i < entries.Count)
                {
                    var entry = entries[i];
                    SetText(row, entry.ToString());
                    var button = row.GetComponent<Button>();
                    if (button != null)
                    {
                        button.onClick.RemoveAllListeners();
                        var id = entry.Id;
                        AddClick(button, () => JoinFromBrowser(id));
                    }

                    row.SetActive(true);
                }
                else
                {
                    SetText(row, "");
                    row.SetActive(false);
                }
            }
        }

        private void JoinFromBrowser(string id)
        {
            var save = _saves.Count == 0 ? "Goes Right1" : _saves[_saveIndex];
            MelonLogger.Msg(Coop.JoinLobby(id, save));
            _browserOpen = false;
            if (_browserPanel != null)
            {
                _browserPanel.SetActive(false);
            }
        }

        private void CreateLobby()
        {
            var save = _saves.Count == 0 ? "Goes Right1" : _saves[_saveIndex];
            var result = Coop.HostWithSave(save, _maxPlayers, _privateLobby, _cheats, _timeLock);
            MelonLogger.Msg(result);
            _lobbyOpen = false;
            if (_panel != null)
            {
                _panel.SetActive(false);
            }

            EnsureHostBar();
        }

        private void CloseLobby()
        {
            _lobbyOpen = false;
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void CycleSave()
        {
            if (_saves.Count == 0)
            {
                return;
            }

            _saveIndex = (_saveIndex + 1) % _saves.Count;
            RefreshLobbyLabels();
        }

        private void CycleMax()
        {
            _maxPlayers = _maxPlayers >= 8 ? 2 : _maxPlayers + 1;
            RefreshLobbyLabels();
        }

        private void TogglePrivacy()
        {
            _privateLobby = !_privateLobby;
            RefreshLobbyLabels();
        }

        private void ToggleCheats()
        {
            _cheats = !_cheats;
            Coop.CheatsEnabled = _cheats;
            RefreshLobbyLabels();
        }

        private void ToggleTime()
        {
            _timeLock = !_timeLock;
            RefreshLobbyLabels();
        }

        private void ToggleHostPrivacy()
        {
            var result = Coop.SetPrivacy(!Coop.IsPrivate);
            MelonLogger.Msg(result);
            UpdateHostBar();
        }

        private void LeaveLobby()
        {
            MelonLogger.Msg(Coop.Leave());
            if (_hostBar != null)
            {
                _hostBar.SetActive(false);
            }
        }

        private void RefreshLobbyLabels()
        {
            var save = _saves.Count == 0 ? "Goes Right1" : _saves[_saveIndex];
            SetText(FindChild(_panel, "OuterContainer/InnerContainer/Header/SettingsText"), "MULTIPLAYER");
            SetText(_saveButton, "Save: " + save);
            SetText(_maxButton, "Max players: " + _maxPlayers);
            SetText(_privacyButton, "Lobby: " + (_privateLobby ? "Private" : "Public"));
            SetText(_cheatsButton, "Cheats: " + (_cheats ? "ON" : "OFF"));
            SetText(_timeButton, "Time lock: " + (_timeLock ? "ON" : "OFF"));
            SetText(_createButton, "CREATE LOBBY");
            SetText(_backButton, "BACK");
            SetText(_browseButton, "BROWSE LOBBIES");
        }

        private void LoadSaves()
        {
            try
            {
                var root = Application.persistentDataPath;
                foreach (var file in Directory.GetFiles(root, "*.sav", SearchOption.AllDirectories))
                {
                    _saves.Add(Path.GetFileNameWithoutExtension(file));
                }
            }
            catch
            {
            }

            if (_saves.Count == 0)
            {
                _saves.Add("Goes Right1");
            }

            _saves.Sort(StringComparer.OrdinalIgnoreCase);
        }

        private GameObject CreateButton(GameObject template, Transform parent, string name, string text,
            Vector2 position, Vector2 size, Action onClick)
        {
            if (template == null)
            {
                return null;
            }

            var clone = UnityEngine.Object.Instantiate(template, parent);
            var go = ReflectionUtil.AsGameObject(clone);
            go.name = name;
            go.SetActive(true);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            SetText(go, text);
            var button = go.GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                AddClick(button, onClick);
            }

            return go;
        }

        private static void AddClick(Button button, Action action)
        {
            var unityAction = DelegateSupport.ConvertDelegate<UnityAction>(action);
            button.onClick.AddListener(unityAction);
        }

        private static void SetText(GameObject root, string text)
        {
            if (root == null)
            {
                return;
            }

            var textObject = FindDescendant(root, "Text (TMP)") ??
                             FindDescendant(root, "SettingsText") ??
                             root;
            if (TextCache.TryGetValue(root, out var cached) && cached == text)
            {
                return;
            }

            var component = textObject.GetComponent<TextMeshProUGUI>();
            if (component != null)
            {
                component.SetText(text);
                component.ForceMeshUpdate();
                TextCache[root] = text;
            }
        }

        private static void DisableClonedScripts(GameObject root)
        {
            foreach (var component in root.GetComponentsInChildren<Component>(true))
            {
                if (component is Button || component is Graphic || component is TMP_Text ||
                    component is CanvasRenderer)
                {
                    continue;
                }

                if (component is Behaviour behaviour)
                {
                    behaviour.enabled = false;
                }
            }
        }

        private static GameObject FindDescendant(GameObject root, string name)
        {
            if (root == null)
            {
                return null;
            }

            var stack = new Stack<Transform>();
            stack.Push(root.transform);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                for (var i = 0; i < current.childCount; i++)
                {
                    var child = current.GetChild(i);
                    if (child.name == name)
                    {
                        return child.gameObject;
                    }

                    stack.Push(child);
                }
            }

            return null;
        }

        private static GameObject FindChild(GameObject root, string path)
        {
            if (root == null)
            {
                return null;
            }

            var current = root.transform;
            foreach (var part in path.Split('/'))
            {
                Transform next = null;
                for (var i = 0; i < current.childCount; i++)
                {
                    var child = current.GetChild(i);
                    if (child.name == part)
                    {
                        next = child;
                        break;
                    }
                }

                if (next == null)
                {
                    return null;
                }

                current = next;
            }

            return current.gameObject;
        }
    }
}
