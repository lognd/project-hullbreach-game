using System.Collections;
using System.Collections.Generic;
using Hullbreach.Match;
using Hullbreach.Net;
using Hullbreach.Platform;
using TMPro;
using Unity.Entities;
using Unity.NetCode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hullbreach.NetCode.Entities
{
    using World = Unity.Entities.World;

    /// <summary>
    /// Leaving a match that has no lobby session behind it (a bot match, LAN or direct): the Netcode worlds still hold the
    /// finished server simulation, so they are rebuilt before the next match or the lobby.
    /// </summary>
    public static class HullbreachMatchExit
    {
        public static bool IsLocalMatch => HullbreachLobbyService.Instance.Session == null;

        /// <summary>Disposes and recreates the client and server worlds (one frame later, outside any system update).</summary>
        public static bool Restarting { get; private set; }

        public static IEnumerator RestartWorlds()
        {
            Restarting = true;
            yield return null;
            var old = new List<World>();
            foreach (World w in World.All)
                if (w.IsClient() || w.IsServer() || w.IsThinClient()) old.Add(w);
            foreach (World w in old) w.Dispose();

            World server = ClientServerBootstrap.CreateServerWorld("ServerWorld");
            ClientServerBootstrap.CreateClientWorld("ClientWorld");
            var tickRate = new ClientServerTickRate
            {
                SimulationTickRate = HullbreachNetCodeConstants.SimulationTickRate,
                NetworkTickRate = HullbreachNetCodeConstants.SimulationTickRate,
                MaxSimulationStepsPerFrame = 4,
                MaxSimulationStepBatchSize = 1,
            };
            tickRate.ResolveDefaults();
            server.EntityManager.CreateSingleton(tickRate, "Hullbreach NetCode Tick Rate");
            HullbreachNetCodeClient.LocalNetworkId = 0;
            Restarting = false;
        }
    }

    /// <summary>
    /// Post-match results screen (UX P0-2): listens to MatchEndFeed through <see cref="ResultsFlow"/> and shows
    /// VICTORY, DEFEAT or DRAW with the reason (core breached, forfeit, time limit), both players' stats and two choices:
    /// Rematch (focused) and Back to lobby. Layout comes from the ResultsOverlay prefab; all wording comes from <see cref="ResultsScreenModel"/>.
    /// </summary>
    public sealed class HullbreachResultsOverlay : MonoBehaviour, IResultsPresenter
    {
        public static HullbreachResultsOverlay Instance { get; private set; }

        [SerializeField] GameObject _root, _backdrop;
        [SerializeField] AudioClip _winSound, _loseSound;
        [SerializeField] TextMeshProUGUI _headline, _reason, _duration, _left, _right;
        [SerializeField] Button _rematch, _lobby;
        [SerializeField] Color _victoryColor = new Color(0.3f, 0.9f, 1f);
        [SerializeField] Color _defeatColor = new Color(1f, 0.35f, 0.3f);
        [SerializeField] Color _drawColor = new Color(1f, 0.8f, 0.3f);
        ResultsScreenModel _model;
        ResultsFlow _flow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Instance != null) return;
            var prefab = Resources.Load<GameObject>("ResultsOverlay");
            if (prefab == null)
            {
                Debug.LogError("Hullbreach results: ResultsOverlay prefab is missing.");
                return;
            }
            DontDestroyOnLoad(Instantiate(prefab));
        }

        void Awake() => Instance = this;


        void OnEnable()
        {
            _flow = new ResultsFlow(this, Rematch, ToLobby, null, () => HullbreachNetCodeClient.LocalNetworkId);
            _flow.Attach(MatchEndFeed.Shared);
        }

        void OnDisable() { _flow?.Dispose(); _flow = null; }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public bool IsShowing => _root != null && _root.activeSelf;

        float _shownAt;
        bool _guarding;

        void SetButtonsInteractable(bool on)
        {
            if (_rematch != null) _rematch.interactable = on;
            if (_lobby != null) _lobby.interactable = on;
        }

        // Buttons stay inert for ResultsFlow.InputGuardSeconds so a held fire key cannot press REMATCH.
        void Update()
        {
            if (!_guarding || Time.unscaledTime - _shownAt < ResultsFlow.InputGuardSeconds) return;
            _guarding = false;
            SetButtonsInteractable(true);
        }

        public void Show(ResultsScreenModel model)
        {
            Unbind();
            _model = model;
            HullbreachBotPrefs.NoteMatchCompleted();
            _rematch.onClick.AddListener(model.Rematch);
            _lobby.onClick.AddListener(model.ReturnToLobby);
            _headline.text = model.Headline;
            if(model.Headline == "VICTORY") AudioSource.PlayClipAtPoint(_winSound, Camera.main.transform.position);
            else if(model.Headline == "DEFEAT") AudioSource.PlayClipAtPoint(_loseSound, Camera.main.transform.position);
            _headline.color = model.Headline == "VICTORY" ? _victoryColor : model.Headline == "DEFEAT" ? _defeatColor : _drawColor;
            _reason.text = model.Reason;
            _duration.text = "Duration " + model.Duration + (HullbreachSparring.Requested ? "   (" + HullbreachSparring.UnrankedLabel + ")" : string.Empty);
            // The server does not count placements yet, so an all-zero row would only mislead: hide it until it is real.
            bool showPlaced = model.PlayerA.BlocksPlaced != "0" || model.PlayerB.BlocksPlaced != "0";
            _left.text = Lines(model.PlayerA, showPlaced);
            _right.text = Lines(model.PlayerB, showPlaced);
            _shownAt = Time.unscaledTime;
            _guarding = true;
            SetButtonsInteractable(false);
            _backdrop.SetActive(true);
            _root.SetActive(true);
            EnsureEventSystem();
            EventSystem.current.SetSelectedGameObject(_rematch.gameObject);
        }

        public void Hide()
        {
            Unbind();
            _backdrop.SetActive(false);
            _root.SetActive(false);
        }

        void Unbind()
        {
            if (_model == null) return;
            _rematch.onClick.RemoveListener(_model.Rematch);
            _lobby.onClick.RemoveListener(_model.ReturnToLobby);
            _model = null;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(go);
        }

        static string NameOf(ResultsPlayerRow p)
        {
            string who = p.Peer == HullbreachNetCodeClient.LocalNetworkId ? "You"
                : HullbreachSparring.Requested && p.Peer == HullbreachSparring.PeerId ? HullbreachSparring.DisplayName
                : "Opponent";
            return p.IsWinner ? who + "  (winner)" : who;
        }

        static string Lines(ResultsPlayerRow p, bool showPlaced) =>
            NameOf(p)
            + "\nDamage dealt: " + p.DamageDealt
            + "\nBlocks destroyed: " + p.BlocksDestroyed
            + "\nBlocks placed: " + p.BlocksPlaced
            + "\nBlocks deconstructed: " + p.BlocksDeconstructed
            + "\nTime alive: " + p.TimeAlive;

        void Rematch()
        {
            if (HullbreachSparring.Requested && HullbreachMatchExit.IsLocalMatch)
            {
                StartCoroutine(RematchBot());
                return;
            }
            HullbreachLobbyService lobby = HullbreachLobbyService.Instance;
            if (lobby.Session != null && lobby.Session.IsHost) _ = lobby.StartGameAsync();
            else if (HullbreachMatchExit.IsLocalMatch) StartCoroutine(LocalRematch());
            else Debug.Log("Hullbreach results: rematch requested; waiting for the lobby host to start.");
        }

        IEnumerator RematchBot()
        {
            var difficulty = HullbreachSparring.Difficulty;
            bool trial = HullbreachSparring.Trial;
            yield return HullbreachMatchExit.RestartWorlds();
            if (!HullbreachBotMatch.Start(difficulty, trial, out string error))
                Debug.LogWarning("Hullbreach results: rematch failed: " + error);
        }

        // A LAN or direct match: rebuild the worlds and go back to the lobby, where hosting again is one click.
        public void LeaveLocalToLobby()
        {
            HullbreachNetCodeClient.SendLeave();
            StartCoroutine(LocalRematch());
        }

        IEnumerator LocalRematch()
        {
            yield return HullbreachMatchExit.RestartWorlds();
            SceneManager.LoadScene(HullbreachLobbyService.DefaultLobbyScene);
        }

        void ToLobby()
        {
            HullbreachNetCodeClient.SendLeave(); // results-screen exit is a deliberate leave
            if (HullbreachMatchExit.IsLocalMatch) StartCoroutine(LocalRematch());
            else _ = HullbreachLobbyService.Instance.LeaveAndReturnToLobbyAsync();
        }

    }
}
