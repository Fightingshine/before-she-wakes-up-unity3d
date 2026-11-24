#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using System.Linq;
using ColdHer.Core;
using ColdHer.Lan;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ColdHer.Presentation
{
    /// <summary>仅用于开发构建的双实例冒烟入口，正常运行没有自动操作。</summary>
    internal sealed class LanDevelopmentSmoke : MonoBehaviour
    {
        private string _tag, _role, _output;
        private LanRoomConnection _session;
        private string _endingRound;
        private string _capturedRound;
        private int _rounds;
        private bool _done;
        private float _nextAction, _deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Activate()
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "--coldher-lan-smoke");
            if (flag < 0 || flag + 3 >= args.Length) return;
            if (args[flag + 1] != "host" && args[flag + 1] != "guest") return;
            var go = new GameObject("联机开发验收");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<LanDevelopmentSmoke>();
            t._role = args[flag + 1];
            t._tag = args[flag + 2];
            t._output = args[flag + 3];
            t._deadline = Time.realtimeSinceStartup + 175f;
        }

        private void Update()
        {
            if (_done || Time.realtimeSinceStartup < _nextAction) return;
            _nextAction = Time.realtimeSinceStartup + .12f;
            if (Time.realtimeSinceStartup >= _deadline) { Finish(false, "超时：" + _session?.Status); return; }
            string scene = SceneManager.GetActiveScene().name;
            if (_session == null)
            {
                _session = LanRoomConnection.GetOrCreate();
                Directory.CreateDirectory(_output);
                if (_role == "host") _session.CreateRoom(_tag, "验收房主", LanRoomPlayMode.Free, 10);
                else _session.OpenBrowser();
                return;
            }
            if (!_session.HasRoom)
            {
                if (_rounds >= 2 && _role == "guest" && _session.Status.Contains("房主已离线"))
                {
                    if (scene == "MainMenuScene" && FindObjectOfType<ColdHer.UI.LanRoomPanel>() != null)
                        Finish(true, "双局通过，房主关闭后客机回列表");
                    return;
                }
                if (_role == "host") { Finish(false, _session.Status); return; }
                var found = _session.Rooms.FirstOrDefault(room => room.Announcement.RoomName == _tag);
                if (found != null && !_session.IsJoining) _session.JoinRoom(found, "验收客机");
                return;
            }
            if (_session.CurrentView?.HasEndgame == true && _session.Lobby.Phase == (int)LanRoomPhase.Waiting
                && _endingRound != _session.CurrentView.RoundId)
            {
                var view = _session.CurrentView;
                if (view.Seats.Select(seat => seat.AvatarId).Distinct().Count() != 4)
                { Finish(false, "四个座位角色不唯一"); return; }
                var points = string.Join(",", _session.Lobby.People.OrderBy(p => p.Nickname)
                    .Select(player => player.Nickname + "=" + player.Points));
                Debug.Log($"LAN_SMOKE_ROUND {_role} {_rounds + 1} {view.RoundId} {string.Join(",", view.Seats.Select(seat => seat.AvatarId))} {view.Endgame.Outcome} {points}");
                _rounds++;
                _endingRound = view.RoundId;
                _session.ReturnToLobby();
                _nextAction = Time.realtimeSinceStartup + (_rounds == 2 && _role == "host" ? 5f : 2f);
                return;
            }
            if (_rounds >= 2 && _role == "host" && scene == "MainMenuScene")
            {
                _session.LeaveRoom();
                Finish(true, "双局通过，已关闭房间");
                return;
            }
            if (scene == "MainMenuScene" && _role == "host" && _session.Lobby.HumanCount == 2
                && _session.Lobby.Phase == (int)LanRoomPhase.Waiting)
            {
                _session.StartRound();
                return;
            }
            if (scene != "TabletopScene" || _session.CurrentDecision == null) return;
            var decision = _session.CurrentDecision;
            if (_capturedRound != decision.RoundId && _session.CurrentView != null)
            {
                var hud = FindObjectOfType<ColdHer.UI.GameHUDController>();
                if (hud == null || hud.transform.Find("TopTools/SpeedBtn").gameObject.activeSelf
                    || hud.transform.Find("TopTools/DemoBtn").gameObject.activeSelf
                    || hud.transform.Find("LanStatusPanel") != null)
                { Finish(false, "联机牌桌仍显示单人操作或重复状态栏"); return; }
                _capturedRound = decision.RoundId;
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    ScreenCapture.CaptureScreenshot(Path.Combine(_output, $"{_role}-{_rounds + 1}.png"));
            }
            var option = decision.Options.FirstOrDefault(candidate => candidate.ActionType == (int)PlayActionType.FaceUpSkill)
                ?? decision.Options.FirstOrDefault();
            if (option == null || !_session.SubmitChoice(option.OptionId)) Finish(false, "合法选择未提交");
        }

        private void Finish(bool valid, string detail)
        {
            _done = true;
            if (valid) Debug.Log("LAN_SMOKE_OK " + _role + " " + detail);
            else Debug.LogError("LAN_SMOKE_FAIL " + _role + " " + detail);
            Application.Quit(valid ? 0 : 1);
        }
    }
}
#endif
