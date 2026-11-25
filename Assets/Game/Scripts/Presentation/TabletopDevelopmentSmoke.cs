#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ColdHer.Core;
using ColdHer.Data;
using ColdHer.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ColdHer.Presentation
{
    internal sealed class TabletopDevelopmentSmoke : MonoBehaviour
    {
        private const string SnapshotName = "cold_her_match_snapshot.json";
        private string _directory, _snapshotPath;
        private bool _ownsSnapshot, _done;
        private float _deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Activate()
        {
            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "--coldher-table-smoke");
            if (flag < 0 || flag + 1 >= args.Length) return;
            var directory = Path.GetFullPath(args[flag + 1]);
            if (Application.companyName != "ColdHerValidation" || Application.productName != "ColdHerLanDevelopment"
                || !directory.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError("TABLE_SMOKE_FAIL 只允许使用隔离的 Windows 验收构建与系统临时目录");
                Application.Quit(1);
                return;
            }
            var go = new GameObject("TabletopDevelopmentSmoke");
            DontDestroyOnLoad(go);
            var smoke = go.AddComponent<TabletopDevelopmentSmoke>();
            smoke._directory = directory;
            smoke._deadline = Time.realtimeSinceStartup + 100f;
            smoke.StartCoroutine(smoke.Run());
        }

        private void Update()
        {
            if (!_done && Time.realtimeSinceStartup > _deadline) Finish("牌桌或渲染等待超时");
        }

        private IEnumerator Run()
        {
            var checks = VerifyTable().GetEnumerator();
            while (!_done)
            {
                bool continued;
                try { continued = checks.MoveNext(); }
                catch (Exception error) { Finish(error.Message); yield break; }
                if (!continued) { Finish(null); yield break; }
                yield return checks.Current;
            }
        }

        private IEnumerable VerifyTable()
        {
            Directory.CreateDirectory(_directory);
            Directory.CreateDirectory(Application.persistentDataPath);
            _snapshotPath = Path.Combine(Application.persistentDataPath, SnapshotName);
            var fixture = CreateOpeningSnapshot();
            var legacy = Regex.Replace(JsonUtility.ToJson(fixture), "\"AvatarId\":\"\",", "");
            Require(!legacy.Contains("\"AvatarId\""), "未能生成无角色编号的旧存档样本");
            File.WriteAllText(Path.Combine(_directory, "legacy-fixture.json"), legacy);
            using (var stream = new FileStream(_snapshotPath, FileMode.CreateNew))
            using (var output = new StreamWriter(stream))
            {
                _ownsSnapshot = true;
                output.Write(legacy);
            }

            var loaded = SaveManager.LoadMatchSnapshot();
            Require(loaded?.State?.TotalCardCount() == CardSpec.OfficialFourPlayerDeckSize,
                "存档读取拒绝了没有角色编号的 24 张旧牌局");
            yield return null;
            var resume = FindObjectsOfType<Button>().SingleOrDefault(button => button.name == "BtnContinue");
            Require(resume != null && resume.interactable, "旧存档未启用主菜单的继续按钮");
            resume.onClick.Invoke();
            yield return new WaitUntil(TableReady);
            var director = FindObjectOfType<TabletopDirector>();
            VerifyOpening(fixture, director.Engine.State);
            Require(director.Engine.State.Players.All(seat => string.IsNullOrEmpty(seat.AvatarId)), "旧存档被重新抽角");
            Require(FindObjectsOfType<StudentSelectTarget>().Count(target => target.SeatId > 0) == 3, "旧场景的三个角色未保留");
            Debug.Log("TABLE_SMOKE_LEGACY_OK 24 张、相同首家及手牌、未重新抽角");

            var catalog = MatchAvatarCatalog.All;
            Require(catalog.Count == 9, "角色目录数量不正确");
            for (int offset = 0; offset < catalog.Count; offset += 3)
            {
                for (int seat = 0; seat < GameState.PlayerCount; seat++)
                {
                    var role = catalog[(seat == 0 ? offset + 3 : offset + seat - 1) % catalog.Count];
                    fixture.State.Players[seat].AvatarId = role.Id;
                    if (seat > 0) fixture.State.Players[seat].SeatName = role.DisplayName;
                }
                SaveManager.SaveMatchSnapshot(fixture);
                SaveManager.LoadSavedMatchOnEnterTabletop = true;
                SceneTransitionOverlay.EnsureInstance().LoadSceneAsync("TabletopScene");
                yield return new WaitUntil(TableReady);
                director = FindObjectOfType<TabletopDirector>();
                VerifyOpening(fixture, director.Engine.State);
                Require(director.Engine.State.Players.Select(seat => seat.AvatarId)
                    .SequenceEqual(fixture.State.Players.Select(seat => seat.AvatarId)), "续局后的阵容已改变");
                var hud = FindObjectOfType<GameHUDController>();
                FindObjectOfType<TableRaycastController>().enabled = false;
                hud.HideCardInspector();
                var layout = FindObjectOfType<TableSlotLayout>();
                var targets = FindObjectsOfType<StudentSelectTarget>();
                for (int seat = 1; seat < GameState.PlayerCount; seat++)
                {
                    var role = catalog[offset + seat - 1];
                    var prefab = MatchAvatarPresenter.Load(role.Id);
                    var target = targets.Single(t => t.SeatId == seat);
                    var rig = target.GetComponentInChildren<Animator>();
                    Require(prefab != null && rig != null && rig.avatar != null && rig.avatar.isValid && rig.isHuman
                        && rig.transform.IsChildOf(target.transform.Find(prefab.name)), role.Id + " 未使用有效的指定骨架");
                    var runtimeMaterials = AvatarMaterials(target.transform.Find(prefab.name));
                    var sourceMaterials = AvatarMaterials(prefab.transform);
                    Require(runtimeMaterials.Length == sourceMaterials.Length && runtimeMaterials.Length > 0
                        && !runtimeMaterials.Intersect(sourceMaterials).Any(), role.Id + " 未使用独立的 MToon 运行时材质");
                    bool shouldSuppress = role.Id == "shen-wen" || role.Id == "wei-qi" || role.Id == "bai-qi";
                    var originalMaps = sourceMaterials.Select(mat => mat.GetTexture("_SphereAdd")).ToArray();
                    var runtimeMaps = runtimeMaterials.Select(mat => mat.GetTexture("_SphereAdd")).ToArray();
                    Require(shouldSuppress
                        ? originalMaps.Any(texture => texture != null && texture != Texture2D.blackTexture)
                          && runtimeMaps.All(texture => texture == Texture2D.blackTexture)
                        : originalMaps.SequenceEqual(runtimeMaps), role.Id + " 的暗夜加色反光处理不正确");
                    VerifyNightTints(role.Id, sourceMaterials, runtimeMaterials);
                    var rimMaterial = runtimeMaterials.First();
                    var neutralRim = rimMaterial.GetColor("_RimColor");
                    var hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
                    var hips = rig.GetBoneTransform(HumanBodyBones.Hips);
                    Require(hand != null && hips != null && hips.position.y < 0, role.Id + " 未呈现坐姿");
                    Require(SeatedStudentController.TryGetHandFanAnchor(seat, out var fan, out _)
                        && Vector3.Distance(fan, rig.GetBoneTransform(HumanBodyBones.LeftHand).position) < .25f,
                        role.Id + " 持牌锚点偏离左手");
                    Require(FindObjectsOfType<CardView>().Count(card => card.CurrentZone == CardZone.Hand
                        && card.OwnerPlayerId == seat && !card.IsFaceUp) == 6, role.Id + " 没有持六张暗牌");
                    var hitbox = target.transform.Find("StudentSelectHitbox")?.GetComponent<CapsuleCollider>();
                    var camera = Camera.main;
                    Require(camera != null, "牌桌主相机不存在");
                    var eye = camera.transform.position;
                    Physics.SyncTransforms();
                    Require(hitbox != null && hitbox.Raycast(new Ray(eye, hitbox.bounds.center - eye), out _, 10f),
                        role.Id + " 的角色标靶无法选中");
                    CaptureTableCamera(camera, Path.Combine(_directory, role.Id + "-neutral.png"));
                    SeatedStudentController.BroadcastSelectableTargets(new[] { seat }, isDoubtMode: true);
                    target.SetHovered(true);
                    Require(rimMaterial.GetColor("_RimColor") != neutralRim, role.Id + " 选中后未改变轮廓光");
                    var badge = target.transform.Find("StudentSelectPromptCanvas/Bg/Txt").GetComponent<TMP_Text>();
                    Require(target.IsSelectable && badge.gameObject.activeInHierarchy && badge.text.Contains(role.DisplayName),
                        role.Id + " 选中名牌不正确");
                    hud.ShowStudentDossier(seat, null, false);
                    var dossier = hud.transform.Find("StudentDossierCard/DossierName").GetComponent<TMP_Text>();
                    Require(dossier.gameObject.activeInHierarchy && dossier.text.Contains(role.DisplayName), role.Id + " 档案名称不匹配");
                    var resting = hand.position;
                    SeatedStudentController.TriggerPlayCardGesture(seat, layout.GetDeckSpawnPosition(), .92f);
                    yield return new WaitForSecondsRealtime(.38f);
                    Require(Vector3.Distance(resting, hand.position) > .03f, role.Id + " 未执行出牌手势");
                    var corners = new Vector3[4];
                    ((RectTransform)target.transform.Find("StudentSelectPromptCanvas")).GetWorldCorners(corners);
                    Require(corners.Select(camera.WorldToScreenPoint).All(point =>
                        point.z > 0f && camera.pixelRect.Contains(point)), role.Id + " 选中名牌超出画面");
                    CaptureTableCamera(camera, Path.Combine(_directory, role.Id + ".png"));
                    Debug.Log($"TABLE_SMOKE_AVATAR_OK {role.Id} seat={seat}");
                    hud.HideStudentDossier();
                    SeatedStudentController.BroadcastSelectableTargets(null, isDoubtMode: false);
                    Require(rimMaterial.GetColor("_RimColor") == neutralRim, role.Id + " 取消选中后未恢复轮廓光");
                    yield return new WaitForSecondsRealtime(.65f);
                }
            }
        }

        private static Material[] AvatarMaterials(Transform root) =>
            root.GetComponentsInChildren<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials)
                .Where(mat => mat != null && mat.shader != null && mat.shader.name.Contains("MToon")).ToArray();

        private static void VerifyNightTints(string roleId, Material[] source, Material[] runtime)
        {
            // 这是现有旧校舍牌桌的两种基准色。其余八人的原有场景着色不变。
            float scale = roleId == "wei-qi" ? .75f : 1f;
            Check("_Color", .64f, .60f, .56f);
            Check("_ShadeColor", .36f, .38f, .48f);

            void Check(string property, float r, float g, float b)
            {
                for (int i = 0; i < source.Length; i++)
                {
                    Color original = source[i].GetColor(property);
                    Color expected = new Color(original.r * r * scale, original.g * g * scale,
                        original.b * b * scale, original.a);
                    Require(runtime[i].GetColor(property) == expected, $"{roleId} 的 {property} 运行时颜色不符");
                }
            }
        }

        private static void CaptureTableCamera(Camera camera, string path)
        {
            // 只抓取牌桌主相机（含世界空间名牌），不依赖隐藏窗口的交换链。
            int width = camera.pixelWidth, height = camera.pixelHeight;
            Require(width > 0 && height > 0, "牌桌主相机没有有效的绘制区域");
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            Texture2D pixels = null;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                var colors = pixels.GetPixels32();
                var bins = new HashSet<int>();
                for (int i = 0; i < colors.Length && bins.Count < 12; i += 997)
                {
                    var color = colors[i];
                    bins.Add(((color.r >> 4) << 8) | ((color.g >> 4) << 4) | (color.b >> 4));
                }
                Require(bins.Count >= 12, "牌桌截图为空白：" + Path.GetFileName(path));
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                if (pixels != null) Destroy(pixels);
            }
        }

        private static MatchSnapshot CreateOpeningSnapshot()
        {
            for (int seed = 1; seed < 100; seed++)
            {
                var engine = new GameRulesEngine();
                engine.StartNewMatch(new IPlayerAgent[GameState.PlayerCount], seed, autoRunFirstTurn: false);
                if (engine.State.CurrentTurnPlayerId == 0) return engine.CreateSnapshot();
            }
            throw new InvalidOperationException("未找到玩家先手的测试牌局");
        }

        private static bool TableReady()
        {
            var director = FindObjectOfType<TabletopDirector>();
            return SceneManager.GetActiveScene().name == "TabletopScene" && SceneTransitionOverlay.Instance?.IsLoading != true
                && director?.Engine?.State != null && !director.IsAnimating;
        }

        private static void VerifyOpening(MatchSnapshot fixture, GameState state)
        {
            Require(state.MatchSeed == fixture.State.MatchSeed && state.CurrentTurnPlayerId == 0 && state.TurnCount == 0,
                "实际牌桌未恢复到原来的开局");
            Require(state.Players.SelectMany(seat => seat.Hand).Select(card => card.InstanceId)
                .SequenceEqual(fixture.State.Players.SelectMany(seat => seat.Hand).Select(card => card.InstanceId)), "续局改变了发牌");
        }

        private static void Require(bool condition, string error)
        {
            if (!condition) throw new InvalidOperationException(error);
        }

        private void Finish(string failure)
        {
            _done = true;
            if (_ownsSnapshot && File.Exists(_snapshotPath)) File.Delete(_snapshotPath);
            if (failure == null) Debug.Log("TABLE_SMOKE_OK 旧存档与九人落座通过");
            else Debug.LogError("TABLE_SMOKE_FAIL " + failure);
            Application.Quit(failure == null ? 0 : 1);
        }
    }
}
#endif
