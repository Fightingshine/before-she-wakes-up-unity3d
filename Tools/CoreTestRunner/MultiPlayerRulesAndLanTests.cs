using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ColdHer.Core;
using ColdHer.Lan;

namespace CoreTestRunner
{
    internal static class MultiPlayerRulesAndLanTests
    {
        public static IEnumerable<(string Name, Action Test)> Cases()
        {
            yield return (nameof(MultiPlayer_Presets_MatchOfficialDecksThresholdsAndScenes),
                MultiPlayer_Presets_MatchOfficialDecksThresholdsAndScenes);
            yield return (nameof(MultiPlayer_VictoryResolver_Handles3_5_6SeatsAndTies),
                MultiPlayer_VictoryResolver_Handles3_5_6SeatsAndTies);
            yield return (nameof(MultiPlayer_StartGame_DealsOfficialHandsFor3_5_6),
                MultiPlayer_StartGame_DealsOfficialHandsFor3_5_6);
            yield return (nameof(MultiPlayer_NewsPassesClockwiseAcross3_5_6AndSkipsLockedSeats),
                MultiPlayer_NewsPassesClockwiseAcross3_5_6AndSkipsLockedSeats);
            yield return (nameof(MultiPlayer_SnapshotRoundTripFor3_5_6),
                MultiPlayer_SnapshotRoundTripFor3_5_6);
            yield return (nameof(MultiPlayer_AIStressTest_3P_5P_6P_ZeroExceptionsZeroDeadlocks),
                MultiPlayer_AIStressTest_3P_5P_6P_ZeroExceptionsZeroDeadlocks);
            yield return (nameof(MultiPlayer_Replay_RecordsIsolatesAndRoundTripsFor3_5_6),
                MultiPlayer_Replay_RecordsIsolatesAndRoundTripsFor3_5_6);
            yield return (nameof(MultiPlayer_LanWire_SupportsCapacity3To6),
                MultiPlayer_LanWire_SupportsCapacity3To6);
            yield return (nameof(MultiPlayer_LanRoom_Supports3_5_6SeatCapacities),
                MultiPlayer_LanRoom_Supports3_5_6SeatCapacities);
            yield return (nameof(MultiPlayer_LanMatch_EndToEnd3P_5P_6P_WithRandomHostSeat),
                MultiPlayer_LanMatch_EndToEnd3P_5P_6P_WithRandomHostSeat);
        }

        private static void MultiPlayer_Presets_MatchOfficialDecksThresholdsAndScenes()
        {
            var p3 = MatchRulePreset.ForPlayerCount(3);
            Require(p3.DeckSize == 18 && p3.InitialHandSize == 6 && p3.DefaultPreservationThreshold == 6
                && p3.SceneName == "TabletopScene_3P", "3人局预设应为18张、各6张、调和6点、TabletopScene_3P。");
            Require(p3.DeckTypes.Count(t => t == CardType.Accomplice) == 0
                && p3.DeckTypes.Count(t => t == CardType.Book) == 2
                && p3.DeckTypes.Count(t => t == CardType.TopStudent) == 1
                && p3.DeckTypes.Count(t => t == CardType.HomeGoer) == 1
                && p3.DeckTypes.Count(t => t == CardType.Prisoner) == 1
                && p3.DeckTypes.Count(t => t == CardType.Alien) == 1, "3人局移出卡牌分布不符。");

            var p4 = MatchRulePreset.ForPlayerCount(4);
            Require(p4.DeckSize == 24 && p4.InitialHandSize == 6 && p4.DefaultPreservationThreshold == 8
                && p4.SceneName == "TabletopScene", "4人局预设应保持24张、各6张、调和8点、TabletopScene。");
            Require(p4.DeckTypes.Count(t => t == CardType.Book) == 2
                && p4.DeckTypes.Count(t => t == CardType.Accomplice) == 1, "4人局牌库分布不符。");

            var p5 = MatchRulePreset.ForPlayerCount(5);
            Require(p5.DeckSize == 25 && p5.InitialHandSize == 5 && p5.DefaultPreservationThreshold == 8
                && p5.SceneName == "TabletopScene_5P", "5人局预设应为全盒25张、各5张、调和8点、TabletopScene_5P。");
            Require(p5.DeckTypes.Count(t => t == CardType.Book) == 3, "5人局应启用全部3张图书委员。");

            var p6 = MatchRulePreset.ForPlayerCount(6);
            Require(p6.DeckSize == 24 && p6.InitialHandSize == 4 && p6.DefaultPreservationThreshold == 7
                && p6.SceneName == "TabletopScene_6P", "6人局预设应为24张、各4张、调和7点、TabletopScene_6P。");
            Require(p6.DeckTypes.Count(t => t == CardType.Book) == 2, "6人局应移出1张图书委员。");

            Require(MatchRulePreset.ResolvePlayerCountFromSceneName("TabletopScene_3P") == 3
                && MatchRulePreset.ResolvePlayerCountFromSceneName("TabletopScene") == 4
                && MatchRulePreset.ResolvePlayerCountFromSceneName("TabletopScene_5P") == 5
                && MatchRulePreset.ResolvePlayerCountFromSceneName("TabletopScene_6P") == 6,
                "场景名反推人数失败。");
        }

        private static void MultiPlayer_VictoryResolver_Handles3_5_6SeatsAndTies()
        {
            // 3人局：无共犯，犯人未被监禁时独胜；且调和达6点时若犯人被监禁则学生胜
            var s3 = GameState.CreateEmpty(preservationThreshold: 6, playerCount: 3);
            s3.Players[0].Hand.Add(CardInstance.Create(1, CardType.Prisoner));
            s3.Players[1].Hand.Add(CardInstance.Create(2, CardType.President));
            s3.Players[2].Hand.Add(CardInstance.Create(3, CardType.Book));
            s3.PreservationZone.Add(CardInstance.Create(4, CardType.President));
            s3.PreservationZone.Add(CardInstance.Create(5, CardType.President));
            s3.Players[0].DoubtCards.Add(CardInstance.Create(6, CardType.Monitor));
            var r3 = VictoryResolver.Resolve(s3, 6);
            Require(r3.DoubtSums.Length == 3 && r3.FinalIdentities.Length == 3
                && r3.ImprisonedPlayerId == 0 && r3.Outcome == EndgameOutcomeType.StudentWin
                && r3.WinnerPlayerIds.SequenceEqual(new[] { 1, 2 }), "3人局犯人被监禁且调和≥6时应判其余两名学生胜。");

            // 5人局：局部并列最高（座位 1 与 4 均为 2 点，其余为 0 点）应一并监禁；若其中一个是外星人则外星人优先1获胜
            var s5 = GameState.CreateEmpty(preservationThreshold: 8, playerCount: 5);
            CardType[] ids5 = { CardType.Prisoner, CardType.Alien, CardType.President, CardType.Book, CardType.Monitor };
            for (int i = 0; i < 5; i++) s5.Players[i].Hand.Add(CardInstance.Create(i + 1, ids5[i]));
            s5.Players[1].DoubtCards.Add(CardInstance.Create(10, CardType.Monitor));
            s5.Players[4].DoubtCards.Add(CardInstance.Create(11, CardType.TopStudent));
            var r5 = VictoryResolver.Resolve(s5, 8);
            Require(r5.DoubtSums.Length == 5 && r5.ImprisonedPlayerIds.SequenceEqual(new[] { 1, 4 })
                && r5.Outcome == EndgameOutcomeType.AlienWin && r5.WinnerPlayerIds.SequenceEqual(new[] { 1 }),
                "5人局局部并列最高应一并监禁并触发外星人优先1胜利。");

            // 6人局：全员同分（均 1 点）无人被监禁 -> 犯人与共犯共同获胜
            var s6 = GameState.CreateEmpty(preservationThreshold: 7, playerCount: 6);
            CardType[] ids6 = { CardType.Prisoner, CardType.Accomplice, CardType.President, CardType.Book, CardType.Monitor, CardType.News };
            for (int i = 0; i < 6; i++)
            {
                s6.Players[i].Hand.Add(CardInstance.Create(i + 1, ids6[i]));
                s6.Players[i].DoubtCards.Add(CardInstance.Create(20 + i, CardType.Book));
            }
            var r6 = VictoryResolver.Resolve(s6, 7);
            Require(r6.DoubtSums.Length == 6 && r6.ImprisonedPlayerId == -1 && r6.ImprisonedPlayerIds.Count == 0
                && r6.Outcome == EndgameOutcomeType.CriminalWin && r6.WinnerPlayerIds.SequenceEqual(new[] { 0, 1 }),
                "6人局全员同分应无人监禁并判犯人与共犯获胜。");
        }

        private static void MultiPlayer_StartGame_DealsOfficialHandsFor3_5_6()
        {
            foreach (int seats in new[] { 3, 5, 6 })
            {
                var preset = MatchRulePreset.ForPlayerCount(seats);
                var engine = new GameRulesEngine();
                var agents = Enumerable.Range(0, seats).Select(i => (IPlayerAgent)new ScriptedSimpleAgent(i)).ToArray();
                engine.StartNewMatch(agents, seed: 100 + seats, autoRunFirstTurn: false);

                Require(engine.State.SeatCount == seats, $"{seats}人局 SeatCount 不符。");
                Require(engine.State.PreservationThreshold == preset.DefaultPreservationThreshold, $"{seats}人局调和阈值不符。");
                Require(engine.State.TotalCardCount() == preset.DeckSize, $"{seats}人局总牌数应为 {preset.DeckSize}。");
                Require(engine.State.Players.All(p => p.Hand.Count == preset.InitialHandSize),
                    $"{seats}人局每人初始手牌应为 {preset.InitialHandSize} 张。");
                Require(engine.State.Players[engine.State.CurrentTurnPlayerId].HasHandCardType(CardType.President),
                    $"{seats}人局先手必持有学生会长。");
            }
        }

        private static void MultiPlayer_NewsPassesClockwiseAcross3_5_6AndSkipsLockedSeats()
        {
            // 5人局：座位 2 已锁定仅剩 1 张底牌，新闻部应按 0->1->3->4->0 跳过座位 2 传牌
            var state = GameState.CreateEmpty(preservationThreshold: 8, playerCount: 5);
            state.Phase = GamePhase.InProgress;
            state.CurrentTurnPlayerId = 0;

            var newsCard = CardInstance.Create(1, CardType.News);
            var c0 = CardInstance.Create(2, CardType.Book);
            var c1 = CardInstance.Create(3, CardType.Monitor);
            var c2Locked = CardInstance.Create(4, CardType.Prisoner);
            var c3 = CardInstance.Create(5, CardType.YoungLady);
            var c4 = CardInstance.Create(6, CardType.Discipline);
            var extra1 = CardInstance.Create(7, CardType.President);
            var extra3 = CardInstance.Create(8, CardType.HealthCare);
            var extra4 = CardInstance.Create(9, CardType.HomeGoer);

            state.Players[0].Hand.AddRange(new[] { newsCard, c0 });
            state.Players[1].Hand.AddRange(new[] { c1, extra1 });
            state.Players[2].Hand.Add(c2Locked);
            state.Players[3].Hand.AddRange(new[] { c3, extra3 });
            state.Players[4].Hand.AddRange(new[] { c4, extra4 });
            foreach (var seat in state.Players)
                foreach (var c in seat.Hand) { c.Zone = CardZone.Hand; c.OwnerPlayerId = seat.PlayerId; }

            var knowledge = new PlayerKnowledgeTracker(5);
            var agents = Enumerable.Range(0, 5).Select(i => (IPlayerAgent)new ScriptedSimpleAgent(i, playCardId: i == 0 ? 1 : -1, playAction: PlayActionType.FaceUpSkill)).ToArray();
            var engine = new GameRulesEngine();
            engine.LoadCustomStateForTest(state, knowledge, agents, seed: 7);
            engine.StepSingleTurn();

            Require(state.Players[2].Hand.Count == 1 && state.Players[2].Hand[0].InstanceId == 4,
                "5人局新闻部传牌必须跳过仅剩1张底牌的2号席。");
            Require(state.Players[1].FindHandCard(2) != null
                && state.Players[3].FindHandCard(3) != null
                && state.Players[4].FindHandCard(5) != null
                && state.Players[0].FindHandCard(6) != null,
                "5人局新闻部应按 0->1->3->4->0 顺时针完成未锁定环传牌。");
        }

        private static void MultiPlayer_SnapshotRoundTripFor3_5_6()
        {
            foreach (int seats in new[] { 3, 5, 6 })
            {
                var engine = new GameRulesEngine();
                var agents = Enumerable.Range(0, seats).Select(i => (IPlayerAgent)new ScriptedSimpleAgent(i)).ToArray();
                engine.StartNewMatch(agents, seed: 200 + seats, autoRunFirstTurn: false);
                engine.StepSingleTurn(); // 走 1 步
                var snap = engine.CreateSnapshot();

                var restored = new GameRulesEngine();
                var agents2 = Enumerable.Range(0, seats).Select(i => (IPlayerAgent)new ScriptedSimpleAgent(i)).ToArray();
                restored.RestoreFromSnapshot(snap, agents2, autoRun: true);

                Require(restored.State.SeatCount == seats && restored.State.Phase == GamePhase.Endgame
                    && restored.LastEndgameResult != null && restored.LastEndgameResult.FinalIdentities.Length == seats,
                    $"{seats}人局快照恢复后应正常完赛。");
            }
        }

        private static void MultiPlayer_AIStressTest_3P_5P_6P_ZeroExceptionsZeroDeadlocks()
        {
            AIPersonality[] personalities =
            {
                AIPersonality.SteadyHarmonizer,
                AIPersonality.AggressiveSuspector,
                AIPersonality.CunningDisruptor
            };

            foreach (int seats in new[] { 3, 5, 6 })
            {
                var preset = MatchRulePreset.ForPlayerCount(seats);
                var outcomes = new Dictionary<EndgameOutcomeType, int>();
                for (int i = 0; i < 60; i++)
                {
                    int seed = seats * 10000 + i + 1;
                    var agents = new IPlayerAgent[seats];
                    for (int s = 0; s < seats; s++)
                    {
                        var profile = AIPersonalityProfile.CreateDefault(personalities[s % personalities.Length]);
                        agents[s] = new MemoryAIPlayerAgent(s, profile, seed ^ (s * 7919 + 17));
                    }

                    var engine = new GameRulesEngine();
                    engine.StartNewMatch(agents, seed: seed, autoRunFirstTurn: true);

                    Require(engine.State.Phase == GamePhase.Endgame && engine.LastEndgameResult != null,
                        $"{seats}人局 seed={seed} AI 满局未抵达终局。");
                    Require(engine.State.TotalCardCount() == preset.DeckSize,
                        $"{seats}人局 seed={seed} 总牌数不守恒：{engine.State.TotalCardCount()} != {preset.DeckSize}。");
                    Require(engine.LastEndgameResult.FinalIdentities.Length == seats,
                        $"{seats}人局终局底牌数组长度不符。");

                    var outcome = engine.LastEndgameResult.Outcome;
                    outcomes[outcome] = outcomes.TryGetValue(outcome, out int c) ? c + 1 : 1;
                }
                Console.WriteLine($"  {seats}P 60-match AI stress distribution: {string.Join(", ", outcomes.Select(kv => $"{kv.Key}={kv.Value}"))}");
            }
        }

        private static void MultiPlayer_Replay_RecordsIsolatesAndRoundTripsFor3_5_6()
        {
            AIPersonality[] personalities =
            {
                AIPersonality.SteadyHarmonizer,
                AIPersonality.AggressiveSuspector,
                AIPersonality.CunningDisruptor
            };

            string tempDir = Path.Combine(Path.GetTempPath(), "ColdHerMultiReplayTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempDir);

                foreach (int seats in new[] { 3, 5, 6 })
                {
                    var preset = MatchRulePreset.ForPlayerCount(seats);
                    int seed = 500 + seats * 37;
                    var agents = new IPlayerAgent[seats];
                    var identities = new MatchSeatIdentity[seats];
                    for (int s = 0; s < seats; s++)
                    {
                        var avatar = MatchAvatarCatalog.All[s];
                        agents[s] = new MemoryAIPlayerAgent(
                            s,
                            AIPersonalityProfile.CreateDefault(personalities[s % personalities.Length]),
                            seed * 19 + s * 13);
                        identities[s] = new MatchSeatIdentity(s == 0, s == 0 ? "你" : avatar.DisplayName, avatar.Id);
                    }

                    var engine = new GameRulesEngine();
                    engine.EnableReplayRecording(true);
                    engine.StartNewMatch(agents, seed: seed, identities: identities, autoRunFirstTurn: true);
                    Require(engine.State.Phase == GamePhase.Endgame, $"{seats}人局复盘录制对局未结束。");

                    int viewerSeat = seats - 1;
                    var record = engine.BuildReplayRecord(isLanMatch: seats == 6, roomName: $"{seats}人测试房", localViewerSeat: viewerSeat);
                    Require(record != null, $"{seats}人局复盘记录为空。");
                    Require(record.PlayerCount == seats && record.EffectivePlayerCount == seats && record.Seats.Length == seats,
                        $"{seats}人局复盘席位数不匹配。");
                    Require(record.LocalViewerSeat == viewerSeat, $"{seats}人局 LocalViewerSeat 不匹配。");
                    Require(record.Frames.Count >= 6, $"{seats}人局复盘帧数过少：{record.Frames.Count}");
                    Require(record.Frames[0].EventType == GameEventType.MatchStarted, $"{seats}人局首帧应为 MatchStarted。");
                    Require(record.Frames[record.Frames.Count - 1].EventType == GameEventType.MatchEnded, $"{seats}人局末帧应为 MatchEnded。");

                    for (int i = 0; i < record.Frames.Count; i++)
                    {
                        var f = record.Frames[i];
                        Require(f.Cards.Length == preset.DeckSize, $"{seats}人局第{i}帧卡牌数应为{preset.DeckSize}，实际{f.Cards.Length}。");
                        Require(f.Cards.Select(c => c.InstanceId).Distinct().Count() == preset.DeckSize, $"{seats}人局第{i}帧卡牌 ID 重复。");
                        Require(f.SeatKnowledge.Length == seats, $"{seats}人局第{i}帧知识数组长度应为{seats}。");
                    }

                    var hiddenFrame = record.Frames.FirstOrDefault(f =>
                        f.EventType == GameEventType.CardPlayed &&
                        (f.ActionType == PlayActionType.Preservation || f.ActionType == PlayActionType.Doubt));
                    Require(hiddenFrame != null, $"{seats}人局复盘应包含暗置出牌帧。");
                    var focusCard = hiddenFrame.Cards.First(c => c.InstanceId == hiddenFrame.FocusCardId);
                    string trueName = CardSpec.Get(focusCard.Type).DisplayName;
                    Require(hiddenFrame.OmniscientSummary.Contains(trueName) && !hiddenFrame.PublicSummary.Contains(trueName),
                        $"{seats}人局复盘全知/公开摘要脱敏校验失败。");
                    Require(hiddenFrame.SeatKnowledge[hiddenFrame.ActorSeat].CanSeeCurrentStepSecret,
                        $"{seats}人局行动者视角应可查看本步暗牌。");
                    for (int s = 0; s < seats; s++)
                    {
                        if (s == hiddenFrame.ActorSeat) continue;
                        Require(!hiddenFrame.SeatKnowledge[s].CanSeeCurrentStepSecret,
                            $"{seats}人局旁观者 {s} 不应看到他人暗牌摘要。");
                    }

                    // 编解码往返校验
                    string b64 = MatchReplayCodec.EncodeBase64(record);
                    var decoded = MatchReplayCodec.DecodeBase64(b64);
                    Require(decoded != null, $"{seats}人局复盘解码失败。");
                    Require(decoded.PlayerCount == seats && decoded.EffectivePlayerCount == seats && decoded.Seats.Length == seats,
                        $"{seats}人局复盘解码后席位数不匹配。");
                    Require(decoded.LocalViewerSeat == viewerSeat, $"{seats}人局复盘解码后 LocalViewerSeat 丢失。");
                    Require(decoded.Frames.Count == record.Frames.Count, $"{seats}人局复盘解码后帧数不一致。");

                    // 磁盘存储索引校验
                    ReplayDiskStore.Save(tempDir, record, maxRecords: 20);
                    var loaded = ReplayDiskStore.LoadById(tempDir, record.ReplayId);
                    Require(loaded != null && loaded.EffectivePlayerCount == seats && loaded.Frames.Count == record.Frames.Count,
                        $"{seats}人局复盘读盘校验失败。");
                }

                var summaries = ReplayDiskStore.LoadIndex(tempDir);
                Require(summaries.Count == 3, $"复盘索引应含3/5/6人共3条记录，实际 {summaries.Count}。");
                Require(summaries.Any(x => x.PlayerCount == 3)
                    && summaries.Any(x => x.PlayerCount == 5)
                    && summaries.Any(x => x.PlayerCount == 6),
                    "复盘索引应准确记录 3/5/6 人 PlayerCount。");
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, recursive: true);
            }
        }

        private static void MultiPlayer_LanWire_SupportsCapacity3To6()
        {
            Require(LanWireCodec.ProtocolVersion == 2, $"联机协议应升级至 v2，当前为 {LanWireCodec.ProtocolVersion}。");
            foreach (int cap in new[] { 3, 4, 5, 6 })
            {
                var ann = new LanRoomAnnouncement(Guid.NewGuid(), $"{cap}人测试房", "房主", LanRoomMode.Free,
                    LanRoomState.Waiting, cap, cap, 39745, "coldher-multi-3to6-v2", "roles-v2");
                byte[] pkt = LanWireCodec.EncodeAnnouncement(ann);
                Require(LanWireCodec.TryDecodeAnnouncement(pkt, out var decoded)
                    && decoded.Capacity == cap && decoded.PlayerCount == cap && decoded.ProtocolVersion == 2,
                    $"{cap}人房间公告编解码往返失败。");
            }

            bool threwLow = false;
            try { new LanRoomAnnouncement(Guid.NewGuid(), "非法", "房主", LanRoomMode.Free, LanRoomState.Waiting, 1, 0, 39745, "r", "c"); }
            catch (ArgumentOutOfRangeException) { threwLow = true; }
            bool threwHigh = false;
            try { new LanRoomAnnouncement(Guid.NewGuid(), "非法", "房主", LanRoomMode.Free, LanRoomState.Waiting, 1, 7, 39745, "r", "c"); }
            catch (ArgumentOutOfRangeException) { threwHigh = true; }
            Require(threwLow && threwHigh, "容量超出 1..6 时应抛出 ArgumentOutOfRangeException。");
        }

        private static void MultiPlayer_LanRoom_Supports3_5_6SeatCapacities()
        {
            long connId = 1000;
            foreach (int cap in new[] { 3, 5, 6 })
            {
                var hostId = Guid.NewGuid();
                var room = new LanRoomSession(hostId, "房主", LanRoomPlayMode.Free,
                    LanWireCodec.ProtocolVersion, "roles-v2", targetScore: 10, seatCount: cap);
                Require(room.SeatCount == cap && room.GetLobbySeats().Count == cap, $"{cap}人房间大厅席位数不符。");

                for (int i = 1; i < cap; i++)
                {
                    var res = room.TryJoin(++connId, Guid.NewGuid(), $"玩家{i}", LanWireCodec.ProtocolVersion, "roles-v2", out var seat);
                    Require(res == LanRoomJoinResult.Joined && seat.SeatId == i, $"{cap}人房间第 {i} 位客机加入失败。");
                }
                Require(room.HumanCount == cap, $"{cap}人房间满员人数不符。");
                var overflow = room.TryJoin(++connId, Guid.NewGuid(), "多余玩家", LanWireCodec.ProtocolVersion, "roles-v2", out _);
                Require(overflow == LanRoomJoinResult.Full, $"{cap}人房间满员后应返回 Full。");

                Require(room.TryStartRound(LanRoomSession.HostConnectionId, out var roundId), $"{cap}人房间开局失败。");
                Require(room.GetRoundSeats().Count == cap, $"{cap}人房间对局席位数应为 {cap}。");
                Require(room.TryCompleteRound(roundId, new EndgameResult
                {
                    Outcome = EndgameOutcomeType.StudentWin,
                    WinnerPlayerIds = new List<int> { 0, cap - 1 }
                }), $"{cap}人房间结案计分失败。");
                Require(room.Phase == LanRoomPhase.Waiting, $"{cap}人房间结算后应返回 Waiting。");
            }
        }

        private static void MultiPlayer_LanMatch_EndToEnd3P_5P_6P_WithRandomHostSeat()
        {
            foreach (int seats in new[] { 3, 5, 6 })
            {
                var preset = MatchRulePreset.ForPlayerCount(seats);
                int hostSeat = seats - 1; // 非 0 号位房主，验证随机落座下全流程稳定
                int secondHuman = seats == 3 ? 1 : 2;
                var identities = new MatchSeatIdentity[seats];
                for (int s = 0; s < seats; s++)
                {
                    bool isHuman = s == hostSeat || s == secondHuman;
                    var av = MatchAvatarCatalog.All[s];
                    identities[s] = new MatchSeatIdentity(isHuman, isHuman ? $"真人{s}" : av.DisplayName, av.Id);
                }

                long clock = 1_000;
                int completions = 0;
                int viewCount = 0;
                MatchReplayRecord capturedReplay = null;
                var host = new LanMatchHost(Guid.NewGuid(), identities, () => clock, hostSeat: hostSeat);
                host.ViewSent += (viewer, view) =>
                {
                    viewCount++;
                    Require(view.Seats.Length == seats, $"{seats}人联机视图席位数应为 {seats}。");
                    int totalCards = view.Seats.Sum(x => x.HandCount + x.FaceUp.Length + x.Doubt.Length) + view.Preservation.Length;
                    Require(totalCards == preset.DeckSize, $"{seats}人联机视图总牌数不守恒：{totalCards} != {preset.DeckSize}。");
                };
                host.DecisionSent += (seat, decision) =>
                {
                    Require(seat == hostSeat || seat == secondHuman, $"{seats}人联机仅真人席应收到决策。");
                    var opt = decision.Kind == LanDecisionKind.TurnAction
                        ? decision.Options.First(o => o.ActionType == (int)PlayActionType.Preservation)
                        : decision.Options[0];
                    Require(host.Submit(seat, Guid.Parse(decision.RoundId), decision.DecisionId, opt.OptionId),
                        $"{seats}人联机提交决策失败。");
                };
                host.Completed += result =>
                {
                    completions++;
                    Require(result != null && result.FinalIdentities.Length == seats, $"{seats}人联机终局结果席位数不符。");
                };
                host.ReplayReady += replay => capturedReplay = replay;

                host.Start(seed: 700 + seats);

                Require(completions == 1, $"{seats}人联机应准确结案 1 次。");
                Require(viewCount > 0, $"{seats}人联机应成功广播视图。");
                Require(capturedReplay != null && capturedReplay.IsLanMatch
                    && capturedReplay.EffectivePlayerCount == seats
                    && capturedReplay.LocalViewerSeat == hostSeat,
                    $"{seats}人联机终局复盘记录不完整。");
            }
        }

        private sealed class ScriptedSimpleAgent : IPlayerAgent
        {
            private readonly int _seat;
            private readonly int _playCardId;
            private readonly PlayActionType _playAction;

            public ScriptedSimpleAgent(int seat, int playCardId = -1, PlayActionType playAction = PlayActionType.Preservation)
            {
                _seat = seat;
                _playCardId = playCardId;
                _playAction = playAction;
            }

            public int PlayerId => _seat;
            public void RequestTurnAction(GameState state, PlayerKnowledgeTracker knowledge, Action<TurnActionChoice> onChosen)
            {
                var hand = state.Players[_seat].Hand;
                var card = (_playCardId > 0 ? hand.FirstOrDefault(c => c.InstanceId == _playCardId) : null)
                    ?? hand.First(c => c.Type != CardType.Prisoner);
                onChosen(new TurnActionChoice { CardInstanceId = card.InstanceId, ActionType = _playCardId > 0 ? _playAction : PlayActionType.Preservation });
            }
            public void RequestSelectTargetPlayer(GameState state, PlayerKnowledgeTracker knowledge, string prompt, List<int> candidatePlayerIds, Action<int> onChosen) => onChosen(candidatePlayerIds[0]);
            public void RequestSelectHandCard(GameState state, PlayerKnowledgeTracker knowledge, string prompt, List<int> candidateCardIds, bool allowSkip, Action<int> onChosen) => onChosen(candidateCardIds[0]);
            public void RequestSelectZoneCard(GameState state, PlayerKnowledgeTracker knowledge, ZonePickContext context, bool allowSkip, Action<int> onChosen) => onChosen(context.Options.Count > 0 ? context.Options[0].CardInstanceId : -1);
            public void RequestAlienBluff(GameState state, PlayerKnowledgeTracker knowledge, int topStudentUserId, Action<bool> onChosen) => onChosen(false);
            public void NotifyPrivateInfo(PrivateRevealInfo info, Action onAcknowledged) => onAcknowledged();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
