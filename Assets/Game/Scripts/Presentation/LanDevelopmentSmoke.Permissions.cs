#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.IO;
using System.Linq;
using ColdHer.UI;
using TMPro;
using UnityEngine.UI;

namespace ColdHer.Presentation
{
    internal sealed partial class LanDevelopmentSmoke
    {
        private const string ChangedGuestName = "contestant-renamed";
        private const string BanVerifiedMarker = "ban-verified";
        private const string NewJoinMarker = "new-room-joined";
        private bool _checkPermissions;
        private int _permissionsStage;
        private string _originalParticipant;

        private string PermissionMarker(string name) => Path.Combine(Path.GetDirectoryName(_output), name);
        private string RecreatedRoom => _tag + "-new";

        private void UpdatePermissions()
        {
            var panel = FindObjectOfType<LanRoomPanel>();
            if (panel == null) return;
            if (_role == "host") CheckHostPermissions(panel);
            else CheckGuestPermissions(panel);
        }

        private void CheckHostPermissions(LanRoomPanel panel)
        {
            switch (_permissionsStage)
            {
                case 0:
                case 1:
                {
                    if (!_session.HasRoom) { Finish(false, _session.Status); return; }
                    var guest = _session.Lobby.People.SingleOrDefault(player => player.Online && player.Seat != 0);
                    if (guest == null) return;
                    bool ban = _permissionsStage == 1;
                    if (!ban) _originalParticipant = guest.Id;
                    else if (guest.Nickname != ChangedGuestName || guest.Id != _originalParticipant)
                    { Finish(false, "改昵称重新加入的身份不一致"); return; }
                    if (!KickFromUi(panel, ban)) return;
                    _permissionsStage++;
                    UnityEngine.Debug.Log(ban ? "LAN_SMOKE_PERMISSION_BAN" : "LAN_SMOKE_PERMISSION_KICK");
                    return;
                }
                case 2:
                    if (!File.Exists(PermissionMarker(BanVerifiedMarker))) return;
                    if (_session.Lobby.HumanCount != 1 || !ClickButton(panel, "离开房间"))
                    { Finish(false, "拉黑后旧房人数或离房按钮不正确"); return; }
                    SetInput(panel, "房间名", RecreatedRoom);
                    if (!ClickButton(panel, "创建房间")) { Finish(false, "找不到重建房间按钮"); return; }
                    _permissionsStage++;
                    return;
                case 3:
                    if (!File.Exists(PermissionMarker(NewJoinMarker))) return;
                    var visitor = _session.Lobby?.People.SingleOrDefault(player => player.Nickname == ChangedGuestName);
                    if (visitor == null || visitor.Id == _originalParticipant || visitor.Points != 0 || !ClickButton(panel, "离开房间"))
                    { Finish(false, "重建房间继承了旧房身份或积分"); return; }
                    Finish(true, "踢出、当前房拉黑及重建房验证通过");
                    return;
            }
        }

        private bool KickFromUi(LanRoomPanel panel, bool ban)
        {
            if (!ClickButton(panel, "踢出")) { Finish(false, "房主没有踢出入口"); return false; }
            var toggle = panel.GetComponentsInChildren<Button>().SingleOrDefault(button => button.name == "□ 同时拉黑");
            var label = toggle?.GetComponentInChildren<TMP_Text>();
            if (label?.text != "□ 同时拉黑") { Finish(false, "拉黑开关不是默认未勾选"); return false; }
            if (ban)
            {
                toggle.onClick.Invoke();
                if (label.text != "☑ 同时拉黑") { Finish(false, "拉黑开关不可勾选"); return false; }
            }
            if (!ClickButton(panel, "确认踢出") || _session.Lobby.HumanCount != 1)
            { Finish(false, "房主未能将客机从等待室移出"); return false; }
            return true;
        }

        private void CheckGuestPermissions(LanRoomPanel panel)
        {
            if (_session.HasRoom)
            {
                if (panel.GetComponentsInChildren<Button>().Any(button => button.name == "踢出"))
                { Finish(false, "客机不应看到踢出入口"); return; }
                if (_permissionsStage == 2 && _session.Lobby.Name == RecreatedRoom)
                {
                    File.WriteAllText(PermissionMarker(NewJoinMarker), "ok");
                    UnityEngine.Debug.Log("LAN_SMOKE_PERMISSION_RECREATED");
                    Finish(true, "原身份可加入新房间");
                }
                return;
            }
            if (_permissionsStage == 0 && _session.Status == "房主将你移出了等待室。")
            {
                SetInput(panel, "昵称", ChangedGuestName);
                _permissionsStage = 1;
            }
            if (_permissionsStage == 1 && _session.Status == "你已被当前房间拉黑。")
            {
                File.WriteAllText(PermissionMarker(BanVerifiedMarker), "ok");
                UnityEngine.Debug.Log("LAN_SMOKE_PERMISSION_REJECTED");
                _permissionsStage = 2;
            }
            ClickDiscoveredRoom(panel, _permissionsStage == 2 ? RecreatedRoom : _tag);
        }
    }
}
#endif
