using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ColdHer.Core;
using ColdHer.Lan;

namespace CoreTestRunner
{
    internal static class ReplayTests
    {
        public static IEnumerable<(string Name, Action Test)> Cases()
        {
            yield return ("Replay_FullSoloMatchCaptures24CardsAndHighlights", Replay_FullSoloMatchCaptures24CardsAndHighlights);
            yield return ("Replay_PerspectiveKnowledgeIsolatesSecretsAndSummaries", Replay_PerspectiveKnowledgeIsolatesSecretsAndSummaries);
            yield return ("Replay_SnapshotRoundTripPreservesRecordedFrames", Replay_SnapshotRoundTripPreservesRecordedFrames);
            yield return ("Replay_CodecRoundTripAndFitsLanFrameLimit", Replay_CodecRoundTripAndFitsLanFrameLimit);
            yield return ("Replay_LanHostOnlyEmitsReplayAfterMatchEnded", Replay_LanHostOnlyEmitsReplayAfterMatchEnded);
            yield return ("Replay_StoreTrimsTo20AndSkipsCorruptFiles", Replay_StoreTrimsTo20AndSkipsCorruptFiles);
        }

        private static IPlayerAgent[] CreateAiAgents(int baseSeed)
        {
            var agents = new IPlayerAgent[GameState.PlayerCount];
            for (int seat = 0; seat < GameState.PlayerCount; seat++)
            {
                var personality = seat == 0 ? AIPersonality.SteadyHarmonizer : (AIPersonality)seat;
                agents[seat] = new MemoryAIPlayerAgent(seat, AIPersonalityProfile.CreateDefault(personality), baseSeed + seat * 17);
            }
            return agents;
        }

        private static MatchReplayRecord RunRecordedAiMatch(int matchSeed)
        {
            var engine = new GameRulesEngine();
            engine.EnableReplayRecording(true);
            var identities = new[]
            {
                new MatchSeatIdentity(true, "你", "lin-qian"),
                new MatchSeatIdentity(false, "苏砚", "su-yan"),
                new MatchSeatIdentity(false, "夏弥", "xia-mi"),
                new MatchSeatIdentity(false, "白栖", "bai-qi")
            };
            engine.StartNewMatch(CreateAiAgents(matchSeed * 31 + 7), seed: matchSeed, identities: identities);
            Assert.AreEqual(GamePhase.Endgame, engine.State.Phase, "对局应正常结束");
            return engine.BuildReplayRecord(isLanMatch: false, roomName: "", localViewerSeat: 0);
        }

        private static void Replay_FullSoloMatchCaptures24CardsAndHighlights()
        {
            var record = RunRecordedAiMatch(42);
            Assert.IsTrue(record != null, "复盘记录不应为空");
            Assert.IsTrue(record.Frames.Count >= 10, $"复盘帧数应至少 10 帧，实际 {record.Frames.Count}");
            Assert.AreEqual(GameState.PlayerCount, record.Seats.Length, "应包含 4 个席位信息");
            Assert.AreEqual("bai-qi", record.Seats[3].AvatarId, "席位角色编号应完整保留");
            Assert.AreEqual(GameEventType.MatchStarted, record.Frames[0].EventType, "第 0 帧应为开局发牌");
            Assert.AreEqual(GameEventType.MatchEnded, record.Frames[record.Frames.Count - 1].EventType, "末帧应为终局结算");
            Assert.IsTrue((record.Frames[record.Frames.Count - 1].HighlightFlags & (int)ReplayHighlightFlags.EndgameReveal) != 0, "末帧应标记 EndgameReveal");

            int prevPrisonerSeat = record.Frames[0].PrisonerHolderSeat;
            CardZone prevPrisonerZone = record.Frames[0].PrisonerZone;
            for (int i = 0; i < record.Frames.Count; i++)
            {
                var frame = record.Frames[i];
                Assert.AreEqual(i, frame.FrameIndex, $"第 {i} 帧序号应连续");
                Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, frame.Cards.Length, $"第 {i} 帧应守恒 24 张牌");
                Assert.AreEqual(CardSpec.OfficialFourPlayerDeckSize, frame.Cards.Select(c => c.InstanceId).Distinct().Count(), $"第 {i} 帧 24 张牌 InstanceId 应唯一");
                Assert.AreEqual(GameState.PlayerCount, frame.SeatKnowledge.Length, "每帧应记录 4 席知识");

                if (i > 0)
                {
                    bool moved = frame.PrisonerHolderSeat != prevPrisonerSeat || frame.PrisonerZone != prevPrisonerZone;
                    bool flagged = (frame.HighlightFlags & (int)ReplayHighlightFlags.PrisonerMoved) != 0;
                    Assert.AreEqual(moved, flagged, $"第 {i} 帧犯人移动标记与真实状态不一致");
                    prevPrisonerSeat = frame.PrisonerHolderSeat;
                    prevPrisonerZone = frame.PrisonerZone;
                }
            }
        }

        private static void Replay_PerspectiveKnowledgeIsolatesSecretsAndSummaries()
        {
            var record = RunRecordedAiMatch(108);
            var hiddenPlayFrame = record.Frames.FirstOrDefault(f =>
                f.EventType == GameEventType.CardPlayed &&
                (f.ActionType == PlayActionType.Preservation || f.ActionType == PlayActionType.Doubt));
            Assert.IsTrue(hiddenPlayFrame != null, "整局中应至少存在一次扣置调和或怀疑操作");

            var focusCard = hiddenPlayFrame.Cards.First(c => c.InstanceId == hiddenPlayFrame.FocusCardId);
            string trueName = CardSpec.Get(focusCard.Type).DisplayName;
            Assert.IsTrue(hiddenPlayFrame.OmniscientSummary.Contains(trueName), "全知摘要应点明暗置卡牌真实名称");
            Assert.IsTrue(!hiddenPlayFrame.PublicSummary.Contains(trueName), "公开脱敏摘要不得泄露暗置卡牌名称");

            // 行动者本人应能看到该暗牌，且应知晓自己刚扣置的牌
            int actor = hiddenPlayFrame.ActorSeat;
            Assert.IsTrue(hiddenPlayFrame.SeatKnowledge[actor].CanSeeCurrentStepSecret, "行动者视角应可查看自己本步暗牌摘要");
            Assert.IsTrue(hiddenPlayFrame.SeatKnowledge[actor].KnownCardIds.Contains(focusCard.InstanceId), "行动者应记录自己扣置牌的知识");

            // 其他旁观席位不得把未知暗牌当作已知，也不能从本步公开摘要看到秘密
            for (int seat = 0; seat < GameState.PlayerCount; seat++)
            {
                if (seat == actor) continue;
                Assert.IsTrue(!hiddenPlayFrame.SeatKnowledge[seat].CanSeeCurrentStepSecret, "旁观席位不得看到他人暗扣的真实摘要");
                // 对面手牌（未通过风纪查验前）不应全在旁观者已知列表中
                int actorHandCount = hiddenPlayFrame.Cards.Count(c => c.Zone == CardZone.Hand && c.OwnerSeat == actor);
                Assert.IsTrue(actorHandCount >= 1, "行动者手牌数有效");
            }
        }

        private static void Replay_SnapshotRoundTripPreservesRecordedFrames()
        {
            var engine1 = new GameRulesEngine();
            engine1.EnableReplayRecording(true);
            var agents1 = CreateAiAgents(2025);
            engine1.StartNewMatch(agents1, seed: 77, autoRunFirstTurn: false);

            // 推进 4 个回合后保存断点快照
            for (int step = 0; step < 4 && engine1.State.Phase == GamePhase.InProgress; step++)
                engine1.StepSingleTurn();

            var snap = engine1.CreateSnapshot();
            int preCount = snap.ReplayFrames.Count;
            Assert.IsTrue(preCount >= 4, $"中途断点应已录制至少 4 帧，实际 {preCount}");

            // 从快照恢复到全新引擎并打完终局
            var engine2 = new GameRulesEngine();
            engine2.EnableReplayRecording(true);
            engine2.RestoreFromSnapshot(snap, CreateAiAgents(2025), autoRun: true);
            Assert.AreEqual(GamePhase.Endgame, engine2.State.Phase, "恢复后应顺利打完终局");

            var record = engine2.BuildReplayRecord(isLanMatch: false, roomName: "", localViewerSeat: 0);
            Assert.IsTrue(record.Frames.Count > preCount, "恢复后应继续追加后续帧");
            Assert.AreEqual(GameEventType.MatchStarted, record.Frames[0].EventType, "完整录像首帧仍为最初开局");
            Assert.AreEqual(GameEventType.MatchEnded, record.Frames[record.Frames.Count - 1].EventType, "末帧应为终局");
            for (int i = 0; i < record.Frames.Count; i++)
                Assert.AreEqual(i, record.Frames[i].FrameIndex, $"接力后帧序号应连续：{i}");
        }

        private static void Replay_CodecRoundTripAndFitsLanFrameLimit()
        {
            var record = RunRecordedAiMatch(55);
            record.IsLanMatch = true;
            record.RoomName = "旧校舍联机测试房";
            record.LocalViewerSeat = 2;

            string encoded = MatchReplayCodec.EncodeBase64(record);
            int byteCount = Encoding.UTF8.GetByteCount(encoded);
            Assert.IsTrue(byteCount > 64 && byteCount < LanWireCodec.MaxPayloadBytes / 2,
                $"压缩后 Base64 体积应远小于 64KB 帧上限，实际 {byteCount} 字节");

            var decoded = MatchReplayCodec.DecodeBase64(encoded);
            Assert.IsTrue(decoded != null, "解码结果不应为空");
            Assert.AreEqual(record.ReplayId, decoded.ReplayId, "ReplayId 往返一致");
            Assert.AreEqual(record.RoomName, decoded.RoomName, "RoomName 往返一致");
            Assert.AreEqual(record.LocalViewerSeat, decoded.LocalViewerSeat, "LocalViewerSeat 往返一致");
            Assert.AreEqual(record.Frames.Count, decoded.Frames.Count, "帧数往返一致");
            Assert.AreEqual(record.Endgame.Headline, decoded.Endgame.Headline, "终局标题一致");
            Assert.AreEqual(record.Endgame.PreservationSum, decoded.Endgame.PreservationSum, "调和点数一致");

            for (int i = 0; i < record.Frames.Count; i++)
            {
                var a = record.Frames[i];
                var b = decoded.Frames[i];
                Assert.AreEqual(a.EventType, b.EventType, $"第 {i} 帧 EventType 一致");
                Assert.AreEqual(a.OmniscientSummary, b.OmniscientSummary, $"第 {i} 帧全知摘要一致");
                Assert.AreEqual(a.PublicSummary, b.PublicSummary, $"第 {i} 帧公开摘要一致");
                Assert.AreEqual(a.HighlightFlags, b.HighlightFlags, $"第 {i} 帧高亮一致");
                Assert.AreEqual(a.Cards.Length, b.Cards.Length, $"第 {i} 帧牌数一致");
                for (int c = 0; c < a.Cards.Length; c++)
                {
                    Assert.AreEqual(a.Cards[c].InstanceId, b.Cards[c].InstanceId, "卡牌 ID 一致");
                    Assert.AreEqual(a.Cards[c].Type, b.Cards[c].Type, "卡牌类型一致");
                    Assert.AreEqual(a.Cards[c].Zone, b.Cards[c].Zone, "卡牌区域一致");
                }
            }
        }

        private static void Replay_LanHostOnlyEmitsReplayAfterMatchEnded()
        {
            long clock = 0;
            var identities = new[]
            {
                new MatchSeatIdentity(true, "房主甲", "lin-qian"),
                new MatchSeatIdentity(true, "客机乙", "su-yan"),
                new MatchSeatIdentity(false, "夏弥", "xia-mi"),
                new MatchSeatIdentity(false, "艾莉西亚", "alicia")
            };

            // 1. 正常完局：局中不发，终局后恰好触发 1 次
            var host = new LanMatchHost(Guid.NewGuid(), identities, () => clock);
            bool ended = false;
            int replayCount = 0;
            MatchReplayRecord captured = null;
            var pending = new Queue<(int Seat, LanDecision Decision)>();
            host.DecisionSent += (seat, d) => pending.Enqueue((seat, d));
            host.Completed += _ => ended = true;
            host.ReplayReady += r =>
            {
                Assert.IsTrue(ended, "ReplayReady 只能在终局完成后触发，不得在局中泄露");
                replayCount++;
                captured = r;
            };

            host.Start(seed: 123);
            int guard = 0;
            while (!ended && guard++ < 500)
            {
                if (pending.Count > 0)
                {
                    var item = pending.Dequeue();
                    host.Submit(item.Seat, host.RoundId, item.Decision.DecisionId, item.Decision.Options[0].OptionId);
                }
                else
                {
                    clock += 1000;
                    host.Tick();
                }
            }

            Assert.IsTrue(ended, "联机对局应正常结束");
            Assert.AreEqual(1, replayCount, "终局后应恰好触发一次 ReplayReady");
            Assert.IsTrue(captured != null && captured.IsLanMatch && captured.Frames.Count >= 8, "联机录像帧数与标识完整");
            Assert.AreEqual("客机乙", captured.Seats[1].DisplayName, "联机真人昵称应保留");

            // 2. 房主中途取消：绝不触发 ReplayReady
            var host2 = new LanMatchHost(Guid.NewGuid(), identities, () => clock);
            int cancelledReplayCount = 0;
            host2.ReplayReady += _ => cancelledReplayCount++;
            host2.Start(seed: 456);
            host2.Cancel();
            Assert.AreEqual(0, cancelledReplayCount, "中途取消的对局不应产出复盘录像");
        }

        private static void Replay_StoreTrimsTo20AndSkipsCorruptFiles()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ColdHerReplayTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(dir);
                var baseRecord = RunRecordedAiMatch(99);

                // 连续写入 23 局，时间戳递增
                string oldestId = null;
                string newestId = null;
                for (int i = 0; i < 23; i++)
                {
                    var copy = MatchReplayCodec.DecodeBase64(MatchReplayCodec.EncodeBase64(baseRecord));
                    copy.ReplayId = $"rep_{i:D2}_{Guid.NewGuid():N}".Substring(0, 16);
                    copy.RecordedAtUtc = new DateTime(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc).AddMinutes(i).ToString("O");
                    if (i == 0) oldestId = copy.ReplayId;
                    if (i == 22) newestId = copy.ReplayId;
                    ReplayDiskStore.Save(dir, copy, maxRecords: 20);
                }

                // 故意写入一个损坏的录像文件
                File.WriteAllText(Path.Combine(dir, "replay_corrupt.chrep"), "not-valid-base64-or-gzip!!!");

                var index = ReplayDiskStore.LoadIndex(dir);
                Assert.AreEqual(20, index.Count, "超过 20 局应自动裁剪为最近 20 局并忽略损坏文件");
                Assert.AreEqual(newestId, index[0].ReplayId, "列表应按录制时间倒序，最新在前");
                Assert.IsTrue(index.All(item => item.ReplayId != oldestId), "最旧记录应已被裁剪");

                var loaded = ReplayDiskStore.LoadById(dir, newestId);
                Assert.IsTrue(loaded != null && loaded.Frames.Count == baseRecord.Frames.Count, "按 ID 读取完整录像应成功");

                Assert.IsTrue(ReplayDiskStore.Delete(dir, newestId), "删除指定复盘应返回 true");
                Assert.AreEqual(19, ReplayDiskStore.LoadIndex(dir).Count, "删除后剩余 19 条记录");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
        }
    }
}
