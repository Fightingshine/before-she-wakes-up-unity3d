#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ColdHer.Core;
using ColdHer.Lan;
using ColdHer.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ColdHer.Presentation
{
    /// <summary>多人联机开发验收冒烟入口。</summary>
    internal sealed partial class LanDevelopmentSmoke : MonoBehaviour
    {
        private const int SmokeScoreTarget = 3;
        private const string DepartingPlayer = "departing-player";
        private const string ReplacementPlayer = "replacement-player";
        private string _tag, _role, _output;
        private string _nickname;
        private int _expectedHumans;
        private bool _scoreMode, _scoreFinished, _checkedFinalRoom;
        private bool _replacementRun, _verifiedReplacementJoin, _sawTakeover;
        private bool _waitForTimeout, _sawTimedPlay, _sawManualRecovery;
        private LanDecision _timedDecision;
        private int _timedTurn;
        private System.Diagnostics.Stopwatch _timeoutClock;
        private int _departedSeat = -1;
        private int _departedLobbySeat = -1;
        private string _departedAvatar;
        private readonly Dictionary<string, int> _previousPoints = new Dictionary<string, int>();
        private LanRoomConnection _session;
        private string _endingRound;
        private string _capturedRound;
        private int _rounds;
        private bool _done;
        private float _nextAction, _deadline;
        private string _targetRound;
        private int _targetTurn;
        private int _pendingTarget = -1;
        private int _targetChecks;
        private LanSeatView _lastObservedView;
        private bool _bufferViews;
        private bool _probeHostLoss;
        private string _hostLossRound;
        private bool _probeDiscoveryLoss, _discoveryRefreshed;
        private float _discoverySeenAt = -1f;

        private bool Finished => _scoreMode ? _scoreFinished : _rounds >= 2;
        private bool IsReplacement => _replacementRun && _nickname == ReplacementPlayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Activate()
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "--coldher-lan-smoke");
            if (flag < 0 || flag + 3 >= args.Length) return;
            if (args[flag + 1] != "host" && args[flag + 1] != "guest") return;
            int count = 2;
            int countFlag = Array.IndexOf(args, "--coldher-lan-smoke-count");
            if (countFlag >= 0 && (countFlag + 1 >= args.Length || !int.TryParse(args[countFlag + 1], out count)
                || count < 2 || count > GameState.PlayerCount))
            {
                Debug.LogError("LAN_SMOKE_FAIL 真人席位参数须为 2～4");
                Application.Quit(1);
                return;
            }
            int nickFlag = Array.IndexOf(args, "--coldher-lan-smoke-nickname");
            var go = new GameObject("联机开发验收");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<LanDevelopmentSmoke>();
            t._role = args[flag + 1];
            t._tag = args[flag + 2];
            t._output = args[flag + 3];
            t._expectedHumans = count;
            t._scoreMode = Array.IndexOf(args, "--coldher-lan-smoke-score") >= 0;
            t._replacementRun = Array.IndexOf(args, "--coldher-lan-smoke-replace") >= 0;
            t._waitForTimeout = Array.IndexOf(args, "--coldher-lan-smoke-timeout") >= 0 && t._role == "guest";
            t._checkPermissions = Array.IndexOf(args, "--coldher-lan-smoke-permissions") >= 0;
            t._bufferViews = Array.IndexOf(args, "--coldher-lan-smoke-buffer-views") >= 0;
            t._probeHostLoss = Array.IndexOf(args, "--coldher-lan-smoke-host-loss") >= 0 && t._role == "guest";
            t._probeDiscoveryLoss = Array.IndexOf(args, "--coldher-lan-smoke-discovery-loss") >= 0 && t._role == "guest";
            t._nickname = nickFlag >= 0 && nickFlag + 1 < args.Length ? args[nickFlag + 1]
                : t._role == "host" ? "验收房主" : "验收客机";
            if (t.IsReplacement) t._rounds = 1;
            t._deadline = Time.realtimeSinceStartup + (t._scoreMode ? 270f : 175f);
        }

        private void Update()
        {
            if (_done || Time.realtimeSinceStartup < _nextAction) return;
            _nextAction = Time.realtimeSinceStartup + .12f;
            if (Time.realtimeSinceStartup >= _deadline) { Finish(false, "超时：" + _session?.Status); return; }
            string scene = SceneManager.GetActiveScene().name;
            if (_session == null)
            {
                var entry = FindObjectsOfType<Button>().SingleOrDefault(button => button.name == "BtnLanRooms");
                if (entry == null) return;
                entry.onClick.Invoke();
                var panel = FindObjectOfType<LanRoomPanel>();
                _session = LanRoomConnection.Existing;
                if (panel == null || _session == null) { Finish(false, "主菜单联机入口未打开"); return; }
                if (_replacementRun && !IsReplacement) _session.TableChanged += ObserveTakeover;
                if (_role == "guest")
                {
                    _lastObservedView = _session.CurrentView;
                    _session.TableChanged += ObservePlayView;
                }
                Directory.CreateDirectory(_output);
                SetInput(panel, "昵称", _nickname);
                if (_role == "host")
                {
                    SetInput(panel, "房间名", _tag);
                    if (_scoreMode)
                    {
                        if (!ClickButton(panel, "自由模式")) { Finish(false, "积分模式切换入口不存在"); return; }
                        SetInput(panel, "目标分", SmokeScoreTarget.ToString());
                    }
                    if (!ClickButton(panel, "创建房间")) Finish(false, "没有可用的创建房间按钮");
                }
                return;
            }
            if (_checkPermissions)
            {
                UpdatePermissions();
                return;
            }
            if (_probeDiscoveryLoss)
            {
                VerifyDiscoveryLoss();
                return;
            }
            if (_hostLossRound != null)
            {
                VerifyHostLossReturn(scene);
                return;
            }
            if (!_session.HasRoom)
            {
                if (Finished && _role == "guest" && _session.Status.Contains("房主已离线"))
                {
                    if (scene == "MainMenuScene" && FindObjectOfType<LanRoomPanel>() != null)
                        Finish(_targetChecks == _rounds - (IsReplacement ? 1 : 0) && (!_scoreMode || _checkedFinalRoom)
                            && (!_waitForTimeout || _sawManualRecovery),
                            "客机已返回列表，三维选人检查：" + _targetChecks);
                    return;
                }
                if (_role == "host") { Finish(false, _session.Status); return; }
                ClickDiscoveredRoom(FindObjectOfType<LanRoomPanel>(), _tag);
                return;
            }
            if (IsReplacement && !_verifiedReplacementJoin && !VerifyReplacementJoin()) return;
            var phase = (LanRoomPhase)_session.Lobby.Phase;
            if (_session.CurrentView?.HasEndgame == true && (phase == LanRoomPhase.Waiting || phase == LanRoomPhase.Finished)
                && _endingRound != _session.CurrentView.RoundId)
            {
                var view = _session.CurrentView;
                if (!VerifyRound(view)) return;
                var points = string.Join(",", _session.Lobby.People.OrderBy(p => p.Nickname)
                    .Select(player => player.Nickname + "=" + player.Points));
                Debug.Log($"LAN_SMOKE_ROUND {_role} {_rounds + 1} {view.RoundId} {string.Join(",", view.Seats.Select(seat => seat.AvatarId))} {view.Endgame.Outcome} {points}");
                int humans = _session.Lobby.HumanCount;
                Debug.Log($"LAN_SMOKE_ROSTER local={_session.LocalSeat} humans={humans} ai={view.Seats.Length - humans}");
                Debug.Log($"LAN_SMOKE_ROUND_SEAT round={_rounds + 1} seat={_session.RoundSeat}");
                _rounds++;
                _endingRound = view.RoundId;
                if (!ClickButton(FindObjectOfType<EndgameOverlayController>(), "ReplayBtn"))
                { Finish(false, "结算页没有可用的返回房间按钮"); return; }
                _nextAction = Time.realtimeSinceStartup + (Finished && _role == "host" ? 5f : 2f);
                return;
            }
            if (Finished && scene == "MainMenuScene")
            {
                var panel = FindObjectOfType<LanRoomPanel>();
                if (panel == null) return;
                if (_scoreMode && !_checkedFinalRoom && !VerifyFinalScoreRoom(panel)) return;
                if (_role != "host") return;
                if (!ClickButton(panel, "离开房间"))
                { Finish(false, "房间没有可用的离开按钮"); return; }
                Finish(true, "对局验收通过，已关闭房间");
                return;
            }
            if (scene == "MainMenuScene" && _role == "host" && _session.Lobby.HumanCount == _expectedHumans
                && _session.Lobby.Phase == (int)LanRoomPhase.Waiting)
            {
                ClickButton(FindObjectOfType<LanRoomPanel>(), "开始下一局");
                return;
            }
            if (scene != "TabletopScene" || _session.CurrentDecision == null) return;
            var decision = _session.CurrentDecision;
            if (_probeHostLoss && decision.Kind == LanDecisionKind.TurnAction)
            {
                var view = _session.CurrentView;
                if (view == null || view.RoundId != decision.RoundId || view.HasEndgame || phase != LanRoomPhase.Playing
                    || decision.SeatId != _session.RoundSeat || _session.Lobby.People.Any(player => player.Points != 0))
                { Finish(false, "未在尚未结算的首局取得真人出牌窗口"); return; }
                _hostLossRound = decision.RoundId;
                Debug.Log($"LAN_SMOKE_HOST_LOSS_READY round={_hostLossRound}");
                return; // 保持窗口打开，由外部验收脚本终止房主进程。
            }
            if (HoldFirstTurnForTimeout(decision)) return;
            if (_replacementRun && _nickname == DepartingPlayer)
            {
                Debug.Log($"LAN_SMOKE_DISCONNECT local={_session.LocalSeat} round={decision.RoundId}");
                Finish(true, "待操作时关闭客机进程");
                return;
            }
            if (_capturedRound != decision.RoundId && _session.CurrentView != null)
            {
                var hud = FindObjectOfType<GameHUDController>();
                if (hud == null || hud.transform.Find("TopTools/SpeedBtn").gameObject.activeSelf
                    || hud.transform.Find("TopTools/DemoBtn").gameObject.activeSelf
                    || hud.transform.Find("LanStatusPanel") != null)
                { Finish(false, "联机牌桌仍显示单人操作或重复状态栏"); return; }
                _capturedRound = decision.RoundId;
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    ScreenCapture.CaptureScreenshot(Path.Combine(_output, $"{_role}-{_rounds + 1}.png"));
            }
            if (_role == "guest" && _targetRound != decision.RoundId && decision.Kind == LanDecisionKind.TurnAction)
            {
                _targetRound = decision.RoundId;
                ProbeDoubtTarget(decision);
                return;
            }
            if (_role == "guest" && decision.Kind == LanDecisionKind.TargetPlayer && ProbeSkillTarget(decision)) return;
            var option = decision.Options.FirstOrDefault(candidate => candidate.ActionType == (int)PlayActionType.FaceUpSkill &&
                (candidate.CardType == (int)CardType.Monitor || candidate.CardType == (int)CardType.YoungLady || candidate.CardType == (int)CardType.Discipline))
                ?? decision.Options.FirstOrDefault(candidate => candidate.ActionType == (int)PlayActionType.FaceUpSkill)
                ?? decision.Options.FirstOrDefault();
            if (option == null || !_session.SubmitChoice(option.OptionId)) Finish(false, "合法选择未提交");
        }

        private void ClickDiscoveredRoom(LanRoomPanel panel, string roomName)
        {
            if (_session.IsJoining || panel == null) return;
            var join = panel.GetComponentsInChildren<Button>().FirstOrDefault(button =>
                button.name == "加入" && button.interactable && button.transform.parent.GetComponentsInChildren<TMP_Text>()
                    .Any(label => label.name == "Label" && label.text.StartsWith(roomName + " · ", StringComparison.Ordinal)));
            join?.onClick.Invoke();
        }

        private void VerifyHostLossReturn(string scene)
        {
            if (_session.HasRoom)
            {
                if (_session.Lobby.People.Any(player => player.Points != 0))
                    Finish(false, "中止前房间积分发生变化");
                return;
            }
            if (scene != "MainMenuScene") return;
            var panel = FindObjectOfType<LanRoomPanel>();
            if (panel == null || !panel.isActiveAndEnabled) return;
            const string offline = "房主已离线或关闭房间。";
            if (_session.InLanTable || _session.LocalSeat != -1 || _session.CurrentView != null
                || _session.CurrentDecision != null || _session.PrivateJournal.Count != 0
                || _session.Status != offline
                || !panel.GetComponentsInChildren<TMP_Text>().Any(label => label.name == "Status" && label.text == offline)
                || !panel.GetComponentsInChildren<Button>().Any(button => button.name == "刷新列表" && button.interactable))
            { Finish(false, "未清理对局状态，或房间列表未显示房主离线提示"); return; }
            if (_session.Rooms.Any(room => room.Announcement.RoomName == _tag)) return;
            Debug.Log($"LAN_SMOKE_HOST_LOSS_RETURN round={_hostLossRound}");
            Finish(true, "未收到结算，已返回房间列表并显示离线提示");
        }

        private void VerifyDiscoveryLoss()
        {
            var panel = FindObjectOfType<LanRoomPanel>();
            if (panel == null) return;
            var labels = panel.GetComponentsInChildren<TMP_Text>();
            bool Listed() => labels.Any(label => label.name == "Label" && label.text.StartsWith(_tag + " · ", StringComparison.Ordinal));
            bool discovered = _session.Rooms.Any(room => room.Announcement.RoomName == _tag);
            if (_discoverySeenAt < 0f)
            {
                if (!discovered || !Listed()) return;
                _discoverySeenAt = Time.realtimeSinceStartup;
                Debug.Log("LAN_SMOKE_DISCOVERY_READY");
                return; // 外部脚本收到标记后终止正在回应探测的房主。
            }
            float elapsed = Time.realtimeSinceStartup - _discoverySeenAt;
            if (discovered || Listed())
            {
                if (elapsed > LanDiscovery.RoomLifetime.TotalSeconds + 3)
                    Finish(false, "停止回应探测的房间未按期移除");
                return;
            }
            if (elapsed < LanDiscovery.RoomLifetime.TotalSeconds - 1)
            { Finish(false, "房间尚未达到过期时限就消失了"); return; }
            if (_session.Rooms.Count != 0)
            { Finish(false, "检测到其他房间，不能验证空列表"); return; }
            if (!_discoveryRefreshed)
            {
                if (!ClickButton(panel, "刷新列表")) { Finish(false, "未找到可用的刷新列表按钮"); return; }
                _discoveryRefreshed = true;
                _nextAction = Time.realtimeSinceStartup + .65f;
                return;
            }
            var hint = labels.SingleOrDefault(label => label.name == "Label"
                && label.text.StartsWith("暂未找到房间", StringComparison.Ordinal));
            if (hint == null || !hint.text.Contains("同一局域网")
                || !hint.text.Contains("局域网权限") || !hint.text.Contains("网络隔离"))
            { Finish(false, "空列表缺少局域网权限或网络隔离提示"); return; }
            Canvas.ForceUpdateCanvases();
            hint.ForceMeshUpdate();
            var fields = panel.GetComponentsInChildren<TMP_InputField>();
            if (hint.isTextOverflowing || fields.Length != 2 || fields.Any(field => field.name != "昵称" && field.name != "房间名")
                || _session.HasRoom || _session.IsJoining)
            { Finish(false, "空列表提示溢出、出现额外输入项或错误进入房间"); return; }
            Debug.Log($"LAN_SMOKE_DISCOVERY_EMPTY elapsed={elapsed:0.00}");
            Finish(true, "搜房无响应时房间过期，显示排查说明且无 IP 输入");
        }

        private bool HoldFirstTurnForTimeout(LanDecision decision)
        {
            if (!_waitForTimeout || _sawTimedPlay) return false;
            if (_timedDecision != null) return true;
            if (decision.Kind != LanDecisionKind.TurnAction) return false;
            if (decision.RemainingMillis < 59_500 || decision.RemainingMillis > 60_000 || _session.SecondsRemaining < 59)
            { Finish(false, "客机未收到完整的一分钟操作窗口"); return true; }
            _timedDecision = decision;
            _timedTurn = _session.CurrentView.TurnCount;
            _timeoutClock = System.Diagnostics.Stopwatch.StartNew();
            Debug.Log($"LAN_SMOKE_TIMEOUT_WAIT seat={_session.RoundSeat} remaining={decision.RemainingMillis}");
            return true;
        }

        private bool ObserveTimedPlay(LanSeatView view)
        {
            if (_timedDecision == null || _sawTimedPlay) return true;
            if (_timedDecision.RoundId != view.RoundId || _timedTurn != view.TurnCount) return true;
            long elapsed = _timeoutClock.ElapsedMilliseconds;
            var seat = view.Seats[_session.RoundSeat];
            if (elapsed < 59_400 || elapsed > 65_000
                || seat.IsAiControlled || !_session.Lobby.People.Any(player => player.Seat == _session.LocalSeat && player.Online))
            { Finish(false, $"超时代选耗时或真人席位状态不正确：{elapsed} 毫秒"); return false; }
            _sawTimedPlay = true;
            Debug.Log($"LAN_SMOKE_TIMEOUT_PLAY seat={seat.SeatId} elapsed={elapsed}");
            return true;
        }

        private static bool ClickButton(Component panel, string name)
        {
            var button = panel == null ? null : panel.GetComponentsInChildren<Button>()
                .SingleOrDefault(candidate => candidate.name == name && candidate.interactable);
            if (button == null) return false;
            button.onClick.Invoke();
            return true;
        }

        private static void SetInput(Component panel, string name, string value)
        {
            panel.GetComponentsInChildren<TMP_InputField>().Single(field => field.name == name).text = value;
        }

        private bool VerifyRound(LanSeatView view)
        {
            bool afterDrop = _replacementRun && _rounds == 0;
            int online = _expectedHumans - (afterDrop ? 1 : 0);
            int seatCount = _session.ActiveSeatCount;
            int distinctAvatars = view.Seats.Select(seat => seat.AvatarId).Distinct().Count();
            int aiSeats = view.Seats.Count(seat => seat.IsAiControlled);
            if (view.ViewerSeat != _session.RoundSeat || view.Seats.Length != seatCount
                || distinctAvatars != seatCount || aiSeats != seatCount - online)
            {
                Finish(false, $"终局席位、角色或 AI 数量不符：viewer={view.ViewerSeat}/{_session.RoundSeat} seats={view.Seats.Length} avatars={distinctAvatars} ai={aiSeats}/{seatCount - online}");
                return false;
            }

            var lobby = _session.Lobby;
            var participants = lobby.People.Where(player => player.Online).ToArray();
            if ((!_replacementRun && lobby.People.Length != online) || participants.Length != online || participants.Any(player => player.Seat < 0
                || player.Seat >= seatCount || view.Seats[_session.GetRoundSeatForLobbySeat(player.Seat)].IsAiControlled))
            { Finish(false, "榜单含非真人或座位与牌桌不一致"); return false; }
            if (_replacementRun && !VerifyReplacementRound(view, afterDrop)) return false;

            int award = view.Endgame.Outcome == EndgameOutcomeType.StudentWin ? 2 : 1;
            foreach (var player in participants)
            {
                _previousPoints.TryGetValue(player.Id, out int previous);
                int roundSeat = _session.GetRoundSeatForLobbySeat(player.Seat);
                int expected = previous + (view.Endgame.WinnerSeats.Contains(roundSeat) ? award : 0);
                if (player.Points != expected)
                { Finish(false, "跨局积分与真人赢家名单不一致"); return false; }
                _previousPoints[player.Id] = player.Points;
            }
            int highest = participants.Max(player => player.Points);
            bool reached = _scoreMode && highest >= SmokeScoreTarget;
            if (lobby.Mode != (int)(_scoreMode ? LanRoomPlayMode.Score : LanRoomPlayMode.Free)
                || lobby.RosterLocked != _scoreMode || (_scoreMode && lobby.TargetScore != SmokeScoreTarget)
                || lobby.Phase != (int)(reached ? LanRoomPhase.Finished : LanRoomPhase.Waiting)
                || participants.Any(player => player.Champion != (reached && player.Points == highest)))
            { Finish(false, "房间模式、参赛名单、达标状态或冠军名单不正确"); return false; }
            _scoreFinished = reached;
            return true;
        }

        private void ObserveTakeover()
        {
            if (_rounds != 0 || _session.CurrentView == null) return;
            if (_departedSeat < 0)
            {
                var departing = _session.Lobby?.People.FirstOrDefault(player => player.Nickname == DepartingPlayer && player.Online);
                if (departing == null) return;
                _departedLobbySeat = departing.Seat;
                _departedSeat = _session.GetRoundSeatForLobbySeat(departing.Seat);
                _departedAvatar = _session.CurrentView.Seats[_departedSeat].AvatarId;
                return;
            }
            var seat = _session.CurrentView.Seats.SingleOrDefault(item => item.SeatId == _departedSeat);
            if (seat != null && seat.IsAiControlled && seat.AvatarId == _departedAvatar)
                _sawTakeover = true;
        }

        private void ObservePlayView()
        {
            if (_done) return;
            var view = _session.CurrentView;
            // 提交、人机代打和私有消息都可能通知，但只有新视图携带新的公开事件。
            if (view == null || ReferenceEquals(view, _lastObservedView)) return;
            _lastObservedView = view;
            if (_probeHostLoss && view.HasEndgame)
            { Finish(false, "房主掉线场景收到结算视图"); return; }

            var played = view.PublicEvent;
            if (!view.HasPublicEvent || played?.Kind != LanPublicEventKind.CardPlayed || played.ActorSeat != _session.RoundSeat) return;
            if (!ObserveTimedPlay(view) || _pendingTarget < 0 || view.RoundId != _targetRound || view.TurnCount != _targetTurn) return;
            if (played.ActionType != (int)PlayActionType.Doubt || played.TargetSeat != _pendingTarget)
            {
                Finish(false, $"三维目标事件不匹配：kind={played.Kind} actor={played.ActorSeat} target={played.TargetSeat} action={played.ActionType} expected={_pendingTarget}");
                return;
            }

            Debug.Log($"LAN_SMOKE_TARGET round={_rounds + 1} local={_session.RoundSeat} target={played.TargetSeat}");
            _targetChecks++;
            if (_waitForTimeout && _sawTimedPlay && !_sawManualRecovery)
            {
                _sawManualRecovery = true;
                Debug.Log("LAN_SMOKE_TIMEOUT_RECOVERED 本人下一回合提交已由房主裁定");
            }
            _pendingTarget = -1;
        }

        private bool VerifyReplacementJoin()
        {
            var people = _session.Lobby.People;
            var me = people.SingleOrDefault(player => player.Nickname == ReplacementPlayer);
            if (me == null || !me.Online || me.Seat != _session.LocalSeat || me.Points != 0)
            { Finish(false, "自由房新加入者未获得独立的零分身份"); return false; }
            foreach (var player in people) _previousPoints[player.Id] = player.Points;
            _verifiedReplacementJoin = true;
            return true;
        }

        private bool VerifyReplacementRound(LanSeatView view, bool afterDrop)
        {
            var people = _session.Lobby.People;
            var offline = people.SingleOrDefault(player => player.Nickname == DepartingPlayer);
            if (offline == null || offline.Online || offline.Points != 0 || people.Length != _expectedHumans + (afterDrop ? 0 : 1))
            { Finish(false, "掉线者的积分或历史身份有误"); return false; }
            if (afterDrop)
            {
                if (!_sawTakeover || _departedSeat < 0 || !view.Seats[_departedSeat].IsAiControlled
                    || view.Seats[_departedSeat].AvatarId != _departedAvatar)
                { Finish(false, "掉线后未由 AI 接管原角色"); return false; }
                Debug.Log($"LAN_SMOKE_TAKEOVER seat={_departedLobbySeat} avatar={_departedAvatar}");
                return true;
            }
            var replacement = people.SingleOrDefault(player => player.Nickname == ReplacementPlayer);
            if (replacement == null || !replacement.Online || replacement.Seat != (IsReplacement ? _session.LocalSeat : _departedLobbySeat))
            { Finish(false, "新身份未加入自由房的空位"); return false; }
            Debug.Log($"LAN_SMOKE_REPLACED seat={replacement.Seat}");
            return true;
        }

        private bool VerifyFinalScoreRoom(LanRoomPanel panel)
        {
            var champions = _session.Lobby.People.Where(player => player.Champion).OrderBy(player => player.Nickname).ToArray();
            var labels = panel.GetComponentsInChildren<TMP_Text>();
            if (panel.GetComponentsInChildren<Button>().Any(button => button.name == "开始下一局")
                || !labels.Any(label => label.text.Contains("本场已结束"))
                || champions.Any(player => !labels.Any(label => label.text.Contains(player.Nickname + "   " + player.Points + " 分 · 冠军"))))
            { Finish(false, "积分赛结束页面仍可开局，或没有显示冠军和分数"); return false; }
            if (_session.IsHost)
            {
                _session.StartRound();
                if (_session.Lobby.Phase != (int)LanRoomPhase.Finished || _session.InLanTable)
                { Finish(false, "达标后房主仍能绕过界面重新开局"); return false; }
            }
            Debug.Log("LAN_SMOKE_SCORE_DONE " + string.Join(",", champions.Select(player => player.Nickname + "=" + player.Points)));
            _checkedFinalRoom = true;
            return true;
        }

        private void ProbeDoubtTarget(LanDecision decision)
        {
            var raycast = FindObjectOfType<TableRaycastController>();
            var button = Resources.FindObjectsOfTypeAll<Button>().FirstOrDefault(candidate => candidate.name == "BtnDoubt" && candidate.gameObject.scene.IsValid());
            if (raycast == null || button == null || Camera.main == null)
            { Finish(false, "缺少三维选牌或怀疑入口"); return; }
            Physics.SyncTransforms();
            var camera = Camera.main.transform.position;
            Ray At(Vector3 point) => new Ray(camera, point - camera);
            foreach (var card in FindObjectsOfType<CardView>().Where(card => card.OwnerPlayerId == _session.RoundSeat && card.IsInteractable))
            {
                raycast.UpdateCardRaycast(At(card.transform.position), clicked: true);
                if (button.gameObject.activeInHierarchy && button.interactable) break;
            }
            if (!button.gameObject.activeInHierarchy || !button.interactable) { Finish(false, "实际牌桌射线没有选中可怀疑的手牌"); return; }
            int remaining = _session.SecondsRemaining;
            button.onClick.Invoke();
            if (!raycast.IsSelectingDoubtZone) { Finish(false, "怀疑未开启三维目标模式"); return; }
            var cancel = FindObjectsOfType<Button>().SingleOrDefault(candidate => candidate.name == "取消怀疑");
            if (cancel == null) { Finish(false, "缺少取消怀疑入口"); return; }
            cancel.onClick.Invoke();
            if (raycast.IsSelectingDoubtZone || !ReferenceEquals(_session.CurrentDecision, decision)
                || _session.SecondsRemaining > remaining || !button.interactable)
            { Finish(false, "取消怀疑改变了决策窗口或倒计时"); return; }
            button.onClick.Invoke();

            int hostSeat = _session.GetRoundSeatForLobbySeat(0);
            Collider target = _rounds == 0
                ? FindObjectsOfType<StudentSelectTarget>().Single(student => student.SeatId == hostSeat)
                    .transform.Find("StudentSelectHitbox").GetComponent<Collider>()
                : FindObjectsOfType<DoubtZoneTarget>().Single(zone => zone.TargetPlayerId == hostSeat).GetComponent<Collider>();
            _pendingTarget = hostSeat;
            _targetTurn = _session.CurrentView.TurnCount;
            Physics.SyncTransforms();
            raycast.UpdateDoubtZoneRaycast(At(target.bounds.center), clicked: true);
            if (ReferenceEquals(_session.CurrentDecision, decision)) Finish(false, "三维怀疑目标未提交");
            else if (_bufferViews)
            {
                // 仅在验收中模拟长帧，让 TCP 接收队列在下一帧前累积多个视图。
                Debug.Log("LAN_SMOKE_BUFFER_VIEWS");
                System.Threading.Thread.Sleep(1400);
            }
        }

        private bool ProbeSkillTarget(LanDecision decision)
        {
            var option = decision.Options.FirstOrDefault(item => item.TargetSeat >= 0 && item.TargetSeat != _session.RoundSeat);
            if (option == null) return false;
            var raycast = FindObjectOfType<TableRaycastController>();
            var target = FindObjectsOfType<StudentSelectTarget>().SingleOrDefault(student => student.SeatId == option.TargetSeat);
            var collider = target != null ? target.transform.Find("StudentSelectHitbox")?.GetComponent<Collider>() : null;
            if (raycast == null || !raycast.IsSelectingPlayerTarget || target == null || !target.IsSelectable || collider == null || Camera.main == null)
            { Finish(false, "技能目标的三维标靶未启用"); return true; }
            var camera = Camera.main.transform.position;
            Physics.SyncTransforms();
            raycast.UpdatePlayerTargetRaycast(new Ray(camera, collider.bounds.center - camera), clicked: true);
            if (ReferenceEquals(_session.CurrentDecision, decision)) Finish(false, "三维技能目标未提交");
            else Debug.Log($"LAN_SMOKE_SKILL_TARGET local={_session.RoundSeat} target={option.TargetSeat}");
            return true;
        }

        private void Finish(bool valid, string detail)
        {
            _done = true;
            if (valid) Debug.Log("LAN_SMOKE_OK " + _role + " " + detail);
            else Debug.LogError("LAN_SMOKE_FAIL " + _role + " " + detail);
            Application.Quit(valid ? 0 : 1);
        }

        private void OnDestroy()
        {
            if (_session == null) return;
            _session.TableChanged -= ObserveTakeover;
            _session.TableChanged -= ObservePlayView;
        }
    }
}
#endif
