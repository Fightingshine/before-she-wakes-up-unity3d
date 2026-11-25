using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ColdHer.Core;
using ColdHer.Lan;

namespace CoreTestRunner
{
    internal static class LanMatchHostTests
    {
        private static readonly JsonSerializerOptions WireJson = new JsonSerializerOptions { IncludeFields = true };

        public static IEnumerable<(string Name, Action Test)> Cases()
        {
            yield return (nameof(LanMatch_RejectsCrossSeatAndRepeatedAction), LanMatch_RejectsCrossSeatAndRepeatedAction);
            yield return (nameof(LanMatch_ViewAndPrivateEventsAreSeatScoped), LanMatch_ViewAndPrivateEventsAreSeatScoped);
            yield return (nameof(LanMatch_AlienResponseIsPrivate), LanMatch_AlienResponseIsPrivate);
            yield return (nameof(LanMatch_BatchChoiceDoesNotChangeHandsBeforeCommit), LanMatch_BatchChoiceDoesNotChangeHandsBeforeCommit);
            yield return (nameof(LanMatch_BatchTimeoutOnlyFillsUnsubmitted), LanMatch_BatchTimeoutOnlyFillsUnsubmitted);
            yield return (nameof(LanMatch_DropInsideDispatchRejectsLaterSubmission), LanMatch_DropInsideDispatchRejectsLaterSubmission);
            yield return (nameof(LanMatch_ZoneOptionsMatchVisibleSlots), LanMatch_ZoneOptionsMatchVisibleSlots);
            yield return (nameof(LanMatch_TimeoutAndDropUseAiAtDifferentScope), LanMatch_TimeoutAndDropUseAiAtDifferentScope);
            yield return (nameof(LanMatch_PrepareDoesNotStartClockAndCancelDisarmsIt), LanMatch_PrepareDoesNotStartClockAndCancelDisarmsIt);
            yield return (nameof(LanMatch_EndToEndTwoHumansTwoAi), LanMatch_EndToEndTwoHumansTwoAi);
            yield return (nameof(LanMatch_EndToEndThreeAndFourHumans), LanMatch_EndToEndThreeAndFourHumans);
            yield return (nameof(LanMatch_RandomizedHostSeatSupportsAiAtSeatZeroAndClientDropAtSeatZero),
                LanMatch_RandomizedHostSeatSupportsAiAtSeatZeroAndClientDropAtSeatZero);
        }

        private static void LanMatch_RejectsCrossSeatAndRepeatedAction()
        {
            var game = new TestMatch();
            game.Host.Start(FindSeed(CardType.Discipline));
            var decision = game.LastDecision(0);
            var hand = game.Views[0].Seats[0].Hand;
            var playable = hand.Where(card => card.CardType != (int)CardType.Prisoner).ToArray();
            Require(decision.Kind == LanDecisionKind.TurnAction && decision.Options.Length == playable.Length * 5,
                "每张合法手牌均可正面出牌、调和或怀疑另外三席。");
            Require(decision.Options.All(option => option.OwnerSeat == 0 && option.Zone == (int)CardZone.Hand
                && hand[option.SlotIndex].CardType == option.CardType), "选项应定位到当前手牌槽。");
            Require(decision.Options.Where(option => option.ActionType == (int)PlayActionType.Doubt)
                .All(option => option.TargetSeat > 0 && option.TargetSeat < 4), "怀疑必须指向其他逻辑席。");

            var option = SelectPlay(decision, PlayActionType.FaceUpSkill, CardType.Discipline);
            var roundId = Guid.Parse(decision.RoundId);
            Require(!game.Host.Submit(-1, roundId, decision.DecisionId, option.OptionId), "非法席位应拒绝。");
            Require(!game.Host.Submit(1, roundId, decision.DecisionId, option.OptionId), "越权提交应拒绝。");
            Require(!game.Host.Submit(0, Guid.NewGuid(), decision.DecisionId, option.OptionId), "错误局号应拒绝。");
            Require(!game.Host.Submit(0, roundId, decision.DecisionId + 4, option.OptionId), "错误决策号应拒绝。");
            Require(!game.Host.Submit(0, roundId, decision.DecisionId, int.MaxValue), "非法选项应拒绝。");
            Require(game.Submit(0, decision, option), "合法选择应提交成功。");

            var target = game.LastDecision(0);
            Require(target.Kind == LanDecisionKind.TargetPlayer, "风纪委员应进入选人步骤。");
            Require(!game.Submit(0, decision, option), "重放上一请求应拒绝。");
            Require(!game.Submit(0, target, option), "不能把旧选项拼入新请求。");
            Require(game.Submit(0, target, target.Options.Single(item => item.TargetSeat == 1)), "合法目标应提交成功。");
        }

        private static void LanMatch_ViewAndPrivateEventsAreSeatScoped()
        {
            var game = new TestMatch();
            game.Host.Start(FindSeed(CardType.Discipline));
            var hostView = game.Views[0];
            Require(game.Views[2] == null && game.Views[3] == null, "只向真人接收席发送数据。");
            Require(hostView.Seats.Select(seat => seat.SeatId).SequenceEqual(new[] { 0, 1, 2, 3 }), "逻辑席应稳定。");
            Require(hostView.Seats.Select(seat => seat.AvatarId).SequenceEqual(Identities(2).Select(seat => seat.AvatarId)),
                "角色编号应与房主提供的分配一致。");
            Require(hostView.Seats.All(seat => seat.HandCount == 6)
                && hostView.Seats[0].Hand.All(card => card.CardType >= 0)
                && hostView.Seats.Skip(1).All(seat => seat.Hand.All(card => card.CardType == -1)),
                "开局只能看到自己手牌的牌面。");
            var targetTypes = game.Views[1].Seats[1].Hand.Select(card => card.CardType).ToArray();
            game.Play(0, PlayActionType.FaceUpSkill, CardType.Discipline);
            game.PickTarget(0, 1);

            Require(game.PrivateMessages.Count == 1, "只应投递一次私密查验。");
            var (recipient, info) = game.PrivateMessages.Single();
            Require(recipient == 0 && info.ViewerSeat == 0 && info.TargetSeat == 1
                && info.Kind == PrivateRevealKind.DisciplineTargetHand, "查验只发起者可收。");
            Require(info.RevealedCards.Select(card => card.CardType).SequenceEqual(targetTypes), "应提供有权看到的牌面。");
            Require(game.Views[0].Seats[1].Hand.Select(card => card.CardType).SequenceEqual(targetTypes),
                "已知牌应进入对应席后续视图。");
            Require(game.LastDecision(1).Kind == LanDecisionKind.TurnAction, "私密查验发出后应直接推进回合。");
            Require(game.PublicEvents[1].All(evt => evt.Kind != LanPublicEventKind.CardPlayed
                || evt.CardType != -1), "此时公开出的正面技能应显示牌面。");

            var covered = SelectPlay(game.LastDecision(1), PlayActionType.Preservation);
            Require(game.Submit(1, game.LastDecision(1), covered), "调和选项应可提交。");
            var outsider = game.PublicEvents[0].First(evt => evt.Kind == LanPublicEventKind.CardPlayed
                && evt.ActionType == (int)PlayActionType.Preservation);
            Require(outsider.CardType == -1 && outsider.FromZone == (int)CardZone.Hand
                && outsider.ToZone == (int)CardZone.Preservation, "背面出牌只能公开动作和区域。");
            var afterCover0 = game.AllViews.First(view => view.ViewerSeat == 0 && IsCoveredPlay(view));
            var afterCover1 = game.AllViews.First(view => view.ViewerSeat == 1 && IsCoveredPlay(view));
            Require(afterCover0.Preservation.Single().CardType == -1
                && afterCover1.Preservation.Single().CardType == covered.CardType, "扣置后只向有权限的座位显示牌面。");

            foreach (var view in game.AllViews) AssertWireJson(view);
            foreach (var message in game.Decisions) AssertWireJson(message.Decision);
            AssertWireJson(info);
        }

        private static bool IsCoveredPlay(LanSeatView view) => view.HasPublicEvent
            && view.PublicEvent.Kind == LanPublicEventKind.CardPlayed
            && view.PublicEvent.ActionType == (int)PlayActionType.Preservation;

        private static void LanMatch_AlienResponseIsPrivate()
        {
            var game = new TestMatch(humans: 4);
            game.Host.Start(FindSeed(CardType.TopStudent, state => state.Players[1].HasHandCardType(CardType.Alien)
                && !state.Players[1].HasHandCardType(CardType.Prisoner)));
            game.Play(0, PlayActionType.FaceUpSkill, CardType.TopStudent);
            var bluff = game.Decisions.Single(message => message.Decision.Kind == LanDecisionKind.AlienBluff);
            Require(bluff.Seat == 1 && bluff.Decision.Options.All(option => option.TargetSeat == 0),
                "外星人回应只对符合规则的席开放。");
            var respond = bluff.Decision.Options.Single(option => option.Bluff == 1);
            var viewCount = game.AllViews.Count;
            Require(!game.Submit(2, bluff.Decision, respond) && game.AllViews.Count == viewCount, "旁观席不能回应。");
            Require(game.Submit(1, bluff.Decision, respond), "外星人可秘密回应。");

            var (recipient, info) = game.PrivateMessages.Single();
            Require(recipient == 0 && info.Kind == PrivateRevealKind.TopStudentResponders && info.ResponderSeats.Contains(1),
                "仅优等生获得回应者名单。");
            var results = game.PublicEvents.Select(events => JsonSerializer.Serialize(
                events.Single(evt => evt.Kind == LanPublicEventKind.TopStudentResolved), WireJson)).ToArray();
            Require(results.Distinct().Count() == 1, "公开查验完成事件对所有接收者一致。");
            Require(game.LastDecision(1).Kind == LanDecisionKind.TurnAction
                && game.LastDecision(1).DecisionId == bluff.Decision.DecisionId + 4,
                "同席决策继续推进。");
            Require(game.Decisions.All(item => item.Seat == 1 || item.Decision.Kind != LanDecisionKind.AlienBluff),
                "旁观席不应收到任何外星人选项。");
        }

        private static void LanMatch_BatchChoiceDoesNotChangeHandsBeforeCommit()
        {
            foreach (var skill in new[] { CardType.Monitor, CardType.News })
            {
                var seed = FindSeed(skill);
                Require(RunBatch(skill, seed, reverse: false) == RunBatch(skill, seed, reverse: true),
                    "交换或传牌的结算视图和公开事件不能受提交顺序影响。");
            }
        }

        private static string RunBatch(CardType skill, int seed, bool reverse)
        {
            var game = new TestMatch(humans: 4);
            var recipients = skill == CardType.Monitor ? new[] { 0, 1 } : new[] { 0, 1, 2, 3 };
            game.Host.DecisionSent += (seat, window) =>
            {
                if (window.IsBatch) game.Now += 100;
            };
            game.Host.Start(seed);
            game.Play(0, PlayActionType.FaceUpSkill, skill);
            if (skill == CardType.Monitor) game.PickTarget(0, 1);
            var batch = game.Decisions.Where(item => item.Decision.IsBatch).ToArray();
            Require(batch.Select(item => item.Seat).SequenceEqual(recipients), "规则允许的座位应同批获得选择。");
            Require(batch.All(item => item.Decision.Kind == LanDecisionKind.HandCard
                && item.Decision.DeadlineMillis == 61_000), "全部选牌共用同一截止时刻。");
            var viewsBefore = game.AllViews.Count;
            var decisionsBefore = game.Decisions.Count;
            var options = batch.Select(item => item.Decision.Options.First()).ToArray();
            Require(!game.Submit(batch[0].Seat, batch[1].Decision, options[1]), "同批他席窗口仍不可越权。");
            var order = reverse ? Enumerable.Range(0, batch.Length).Reverse() : Enumerable.Range(0, batch.Length);
            foreach (int index in order.Take(batch.Length - 1))
            {
                var item = batch[index];
                Require(game.Submit(item.Seat, item.Decision, options[index]), "应接受该席合法选择。");
                Require(!game.Submit(item.Seat, item.Decision, options[index]), "并行选择一经提交即不可重放。");
                Require(game.AllViews.Count == viewsBefore && game.Decisions.Count == decisionsBefore
                    && game.PrivateMessages.Count == 0, "未收齐前不得发布手牌变化或提交进度。");
            }

            int last = order.Last();
            Require(game.Submit(batch[last].Seat, batch[last].Decision, options[last]), "应接受最后一位的合法选择。");
            var kind = skill == CardType.Monitor ? LanPublicEventKind.CardsSwapped : LanPublicEventKind.NewsPassed;
            var result = game.AllViews.Where(view => view.HasPublicEvent && view.PublicEvent.Kind == kind).ToArray();
            Require(result.Length == 4, "每席只应看到一次批次结算。");
            for (int i = 0; i < recipients.Length; i++)
            {
                int receiver = recipients[(i + 1) % recipients.Length];
                LanCardSlot received = result.Single(view => view.ViewerSeat == receiver).Seats[receiver].Hand.Last();
                Require(received.CardType == options[i].CardType, "收牌席应收到对应来源选中的牌。");
            }
            return JsonSerializer.Serialize(result.Select(view => new { view.PublicEvent, view.Seats, view.Preservation }), WireJson);
        }

        private static void LanMatch_BatchTimeoutOnlyFillsUnsubmitted()
        {
            var game = new TestMatch(humans: 4);
            game.Host.Start(FindSeed(CardType.News));
            game.Play(0, PlayActionType.FaceUpSkill, CardType.News);
            var batch = game.Decisions.Where(item => item.Decision.IsBatch).ToArray();
            var kept = batch[0].Decision.Options.Last();
            Require(game.Submit(0, batch[0].Decision, kept), "按时提交应保留。");

            game.Now = batch[0].Decision.DeadlineMillis - 1;
            game.Host.Tick();
            Require(game.PublicEvents[0].All(evt => evt.Kind != LanPublicEventKind.NewsPassed), "截止前仍需等待缺席席。");
            game.Now++;
            game.Host.Tick();
            var outcomes = game.AllViews.Where(view => view.HasPublicEvent
                && view.PublicEvent.Kind == LanPublicEventKind.NewsPassed).ToArray();
            Require(outcomes.Length == 4 && outcomes.Single(view => view.ViewerSeat == 1).Seats[1].Hand.Last().CardType == kept.CardType,
                "共享截止后应一次结算，保留已提交的选择且只填补缺席选择。");
            Require(game.Views[0].Seats.All(seat => !seat.IsAiControlled), "超时无需切换该席的控制者。");
            Require(!game.Submit(2, batch[2].Decision, batch[2].Decision.Options[0]), "已由 AI 补选的窗口不可重放。");
        }

        private static void LanMatch_DropInsideDispatchRejectsLaterSubmission()
        {
            var game = new TestMatch();
            bool dropped = false;
            game.Host.DecisionSent += (seat, decision) =>
            {
                if (seat != 1) return;
                dropped = true;
                game.Host.Drop(seat);
                Require(!game.Submit(seat, decision, decision.Options[0]), "掉线请求后的提交应当场拒绝。");
            };
            game.Host.Start(FindSeed(CardType.President));
            var first = game.LastDecision(0);
            Require(game.Submit(0, first, DefaultOption(first)), "应能推进到客席。");
            Require(dropped && game.Views[0].Seats[1].IsAiControlled && game.LastDecision(0).DecisionId != first.DecisionId,
                "下行投递期间掉线也应由 AI 接管并推进。");
        }

        private static void LanMatch_ZoneOptionsMatchVisibleSlots()
        {
            var game = new TestMatch(humans: 4);
            game.Host.Start(FindSeed(CardType.President, state => state.Players[1].HasHandCardType(CardType.Accomplice)));
            var attack = game.LastDecision(0);
            var doubt = attack.Options.First(option => option.ActionType == (int)PlayActionType.Doubt && option.TargetSeat == 2);
            Require(game.Submit(0, attack, doubt), "应能背面投放怀疑牌。");
            game.Play(1, PlayActionType.FaceUpSkill, CardType.Accomplice);
            var zone = game.LastDecision(1);
            var slot = game.Views[1].Seats[2].Doubt.Single();
            var option = zone.Options.Single(item => !item.IsSkip);
            Require(zone.Kind == LanDecisionKind.ZoneCard && zone.ZonePickKind == (int)ZonePickKind.AnyDoubtCard
                && option.Zone == slot.Zone && option.OwnerSeat == slot.OwnerSeat && option.SlotIndex == slot.SlotIndex
                && option.CardType == -1, "选择中的怀疑牌应对应当前区域槽，保留背面权限。");
            Require(game.Submit(1, zone, option), "应能提交公开区域合法位置。");
            game.PickTarget(1, 3);
            var transfer = game.PublicEvents[0].Single(evt => evt.Kind == LanPublicEventKind.CardTransferred);
            Require(transfer.SourceSeat == 2 && transfer.TargetSeat == 3 && transfer.CardType == -1,
                "怀疑牌转移公开来源席与目标席，背面牌面继续保密。");
            Require(game.Views[0].Seats[3].Doubt.Single().CardType == doubt.CardType
                && game.Views[1].Seats[3].Doubt.Single().CardType == -1, "已知牌保留在有权看到的接收视图。");
        }

        private static void LanMatch_TimeoutAndDropUseAiAtDifferentScope()
        {
            var game = new TestMatch();
            game.Host.Start(FindSeed(CardType.President));
            var first = game.LastDecision(0);
            Require(first.DeadlineMillis == 61_000 && first.RemainingMillis == 60_000, "首个窗口为 60 秒。");
            int before = game.AllViews.Count;
            game.Now = 60_999;
            game.Host.Tick();
            Require(game.AllViews.Count == before, "未到期时不能让 AI 代选。");
            game.Now = 61_000;
            Require(!game.Submit(0, first, first.Options[0]), "提交恰好到截止时刻也应拒绝。");
            game.Host.Tick();
            Require(game.AllViews.Count > before && !game.Views[0].Seats[0].IsAiControlled, "到期应仅代选一步。");

            var remote = game.Decisions.LastOrDefault(item => item.Seat == 1).Decision;
            // AI 代选可能发动班长等多步技能；后续选人/选牌仍交还在线真人。
            for (int i = 0; remote == null && i < 4; i++)
            {
                var followUp = game.LastDecision(0);
                Require(followUp.DecisionId != first.DecisionId && followUp.RemainingMillis == 60_000,
                    "代选不应吞掉在线真人的技能续选窗口。");
                Require(game.Submit(0, followUp, DefaultOption(followUp)), "在线真人应能完成代选引出的技能续选。");
                remote = game.Decisions.LastOrDefault(item => item.Seat == 1).Decision;
            }
            Require(remote != null, "在合法续选后仍未收到客机决策窗口。");
            int remoteViews = game.AllViews.Count(view => view.ViewerSeat == 1);
            int remoteWindows = game.Decisions.Count(item => item.Seat == 1);
            game.Host.Drop(1);
            Require(!game.Submit(1, remote, remote.Options[0]), "掉线前发出的窗口应作废。");
            var next = game.LastDecision(0);
            Require(next.DecisionId != first.DecisionId && next.RemainingMillis == 60_000
                && game.Views[0].Seats[1].IsAiControlled, "有连接者应获得新窗口，掉线席本局由 AI 接管。");
            game.CompleteFrom(next, 0);
            Require(game.AllViews.Count(view => view.ViewerSeat == 1) == remoteViews
                && game.Decisions.Count(item => item.Seat == 1) == remoteWindows, "掉线后不再有该席下行。");
        }

        private static void LanMatch_PrepareDoesNotStartClockAndCancelDisarmsIt()
        {
            Action ready = null;
            var game = new TestMatch(prepare: (evt, next) =>
            {
                if (evt.Kind == LanPublicEventKind.TurnStarted && ready == null) ready = next;
                else next();
            });
            game.Host.Start(FindSeed(CardType.President));
            Require(ready != null && game.Decisions.Count == 0, "准备门控应拦在决策开始前。");
            game.Now = 301_000;
            game.Host.Tick();
            Require(game.Decisions.Count == 0, "展示耗时不计入操作时限。");
            ready();
            ready();
            Require(game.Decisions.Count == 1 && game.LastDecision(0).DeadlineMillis == 361_000,
                "就绪续行只能生效一次，且此时才开始计时。");

            Action cancelledReady = null;
            var cancelled = new TestMatch(prepare: (_, next) => cancelledReady = next);
            cancelled.Host.Start(FindSeed(CardType.President));
            cancelled.Host.Cancel();
            cancelledReady();
            cancelled.Host.Tick();
            Require(cancelled.Decisions.Count == 0 && cancelled.Host.EndgameResult == null && cancelled.Completions == 0,
                "关闭房间后旧的准备续行应失效，且中止不产生胜负。");
            var closedDuringDispatch = new TestMatch();
            closedDuringDispatch.Host.DecisionSent += (seat, decision) =>
            {
                closedDuringDispatch.Host.Drop(0);
                Require(!closedDuringDispatch.Submit(seat, decision, decision.Options[0]), "房主关闭后的同栈提交应拒绝。");
            };
            closedDuringDispatch.Host.Start(FindSeed(CardType.President));
            Require(closedDuringDispatch.Decisions.Count == 1 && closedDuringDispatch.Completions == 0,
                "房主退出时中止当前牌局。");
        }

        private static void LanMatch_EndToEndTwoHumansTwoAi() => CompleteRound(2);

        private static void LanMatch_EndToEndThreeAndFourHumans()
        {
            CompleteRound(3);
            CompleteRound(4);
        }

        private static void CompleteRound(int humans)
        {
            var game = new TestMatch(humans);
            game.Host.DecisionSent += (seat, decision) =>
                Require(game.Submit(seat, decision, DefaultOption(decision)), "本地和远程模拟真人应走同一提交入口。");
            game.Host.Start(FindSeed(CardType.News));
            Require(game.Decisions.Select(item => item.Seat).Distinct().Count() == humans, "各配比中的真人均应收到决策。");
            Require(game.Views.Count(view => view != null) == humans, "应按真人座位数投递。");
            Require(game.AllViews.All(view => view.Seats.Sum(seat => seat.HandCount + seat.FaceUp.Length + seat.Doubt.Length)
                + view.Preservation.Length == 24), "规则推进应保持全桌 24 张牌。");
            Require(game.Completions == 1 && game.Host.EndgameResult != null, "整局应准确完成一次。");

            string expected = JsonSerializer.Serialize(game.Views[0].Endgame, WireJson);
            foreach (var endView in game.Views.Take(humans))
                Require(endView.HasEndgame && endView.Phase == GamePhase.Endgame
                    && JsonSerializer.Serialize(endView.Endgame, WireJson) == expected
                    && endView.Endgame.WinnerSeats.SequenceEqual(game.Host.EndgameResult.WinnerPlayerIds)
                    && endView.Endgame.FinalIdentities.SequenceEqual(game.Host.EndgameResult.FinalIdentities.Select(type => (int)type)),
                    "各席投影的最终结果应与权威结算一致。");

            var previous = game.Decisions.Last();
            Require(!game.Submit(previous.Seat, previous.Decision, previous.Decision.Options[0]), "终局后不能再提交。");
            game.Host.Tick();
            game.Host.Drop(1);
            game.Host.Cancel();
            Require(game.Completions == 1, "终局后不能重复发出结算。");
        }

        private static void AssertWireJson<T>(T dto)
        {
            Require(Attribute.IsDefined(typeof(T), typeof(SerializableAttribute)), "出站消息必须声明可序列化。");
            string json = JsonSerializer.Serialize(dto, WireJson);
            foreach (string forbidden in new[] { "InstanceId", "MatchSeed", "AIReasoningHint", "ReasoningHint",
                "IntPayload", "GameState", "PrivatePeek", "ResponderPlayerIds" })
                Require(!json.Contains(forbidden, StringComparison.Ordinal), $"出站 JSON 含内部字段 {forbidden}。");
            Require(JsonSerializer.Deserialize<T>(json, WireJson) != null, "出站 DTO 应能按字段往返。");
        }

        private static void LanMatch_RandomizedHostSeatSupportsAiAtSeatZeroAndClientDropAtSeatZero()
        {
            // 场景 A：2 真人 + 2 AI，AI 随机落到 0 号位，房主落到 2 号位、客机落到 1 号位
            var identitiesA = new[]
            {
                new MatchSeatIdentity(false, "AI-0", MatchAvatarCatalog.All[0].Id),
                new MatchSeatIdentity(true, "客机-1", MatchAvatarCatalog.All[1].Id),
                new MatchSeatIdentity(true, "房主-2", MatchAvatarCatalog.All[2].Id),
                new MatchSeatIdentity(false, "AI-3", MatchAvatarCatalog.All[3].Id)
            };
            long now = 1_000;
            int completions = 0;
            MatchReplayRecord replayA = null;
            var hostA = new LanMatchHost(Guid.NewGuid(), identitiesA, () => now, hostSeat: 2);
            hostA.DecisionSent += (seat, decision) =>
            {
                Require(seat == 1 || seat == 2, "仅真人席位（1、2 号）应收到决策窗口。");
                Require(hostA.Submit(seat, Guid.Parse(decision.RoundId), decision.DecisionId, DefaultOption(decision).OptionId),
                    "随机席位下真人提交选择应成功。");
            };
            hostA.Completed += _ => completions++;
            hostA.ReplayReady += r => replayA = r;
            hostA.Start(42);
            Require(completions == 1 && replayA != null && replayA.LocalViewerSeat == 2,
                "AI 位于 0 号位且房主位于 2 号位时应正常打完并生成复盘。");

            // 场景 B：客机随机落到 0 号位、房主落到 2 号位；客机掉线应由 AI 接管而非中止整局
            var identitiesB = new[]
            {
                new MatchSeatIdentity(true, "客机-0", MatchAvatarCatalog.All[0].Id),
                new MatchSeatIdentity(false, "AI-1", MatchAvatarCatalog.All[1].Id),
                new MatchSeatIdentity(true, "房主-2", MatchAvatarCatalog.All[2].Id),
                new MatchSeatIdentity(false, "AI-3", MatchAvatarCatalog.All[3].Id)
            };
            int completionsB = 0;
            var pending = new Queue<(int Seat, LanDecision Decision)>();
            var hostB = new LanMatchHost(Guid.NewGuid(), identitiesB, () => now, hostSeat: 2);
            hostB.DecisionSent += (seat, decision) => pending.Enqueue((seat, decision));
            hostB.Completed += _ => completionsB++;
            hostB.Start(42);
            Require(pending.Count > 0, "开局后应向真人发出决策窗口。");
            hostB.Drop(0); // 0 号位是客机，不应中止对局
            while (pending.Count > 0 && completionsB == 0)
            {
                var (seat, decision) = pending.Dequeue();
                if (seat == 2) hostB.Submit(seat, Guid.Parse(decision.RoundId), decision.DecisionId, DefaultOption(decision).OptionId);
            }
            Require(completionsB == 1, "位于 0 号位的客机掉线后应由 AI 接管并完成整局。");

            // 场景 C：房主（2 号位）掉线必须立即中止整局
            int completionsC = 0;
            var hostC = new LanMatchHost(Guid.NewGuid(), identitiesB, () => now, hostSeat: 2);
            hostC.Completed += _ => completionsC++;
            hostC.Start(42);
            hostC.Drop(2);
            Require(completionsC == 0 && hostC.EndgameResult == null, "房主席（2 号位）掉线应中止整局且不结算。");
        }

        private static int FindSeed(CardType skill, Func<GameState, bool> extra = null)
        {
            var engine = new GameRulesEngine();
            for (int seed = 0; seed < 1_000; seed++)
            {
                engine.StartNewMatch(new IPlayerAgent[GameState.PlayerCount], seed, autoRunFirstTurn: false);
                var state = engine.State;
                if (state.CurrentTurnPlayerId == 0 && state.Players[0].HasHandCardType(skill)
                    && (extra == null || extra(state))) return seed;
            }
            throw new InvalidOperationException("未找到满足测试前置条件的发牌种子。");
        }

        private static MatchSeatIdentity[] Identities(int humans) => Enumerable.Range(0, GameState.PlayerCount)
            .Select(seat => new MatchSeatIdentity(seat < humans, $"座位 {seat}", MatchAvatarCatalog.All[seat].Id)).ToArray();

        private static LanDecisionOption SelectPlay(LanDecision decision, PlayActionType action, CardType? type = null) =>
            decision.Options.First(option => option.ActionType == (int)action && (!type.HasValue || option.CardType == (int)type.Value));

        private static LanDecisionOption DefaultOption(LanDecision decision) => decision.Kind == LanDecisionKind.TurnAction
            ? SelectPlay(decision, PlayActionType.Preservation) : decision.Options[0];

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private sealed class TestMatch
        {
            public long Now = 1_000;
            public readonly LanMatchHost Host;
            public readonly LanSeatView[] Views = new LanSeatView[GameState.PlayerCount];
            public readonly List<LanSeatView> AllViews = new List<LanSeatView>();
            public readonly List<LanPublicEvent>[] PublicEvents = Enumerable.Range(0, GameState.PlayerCount)
                .Select(_ => new List<LanPublicEvent>()).ToArray();
            public readonly List<(int Seat, LanDecision Decision)> Decisions = new List<(int, LanDecision)>();
            public readonly List<(int Seat, LanPrivateInfo Info)> PrivateMessages = new List<(int, LanPrivateInfo)>();
            public int Completions;

            public TestMatch(int humans = 2, Action<LanPublicEvent, Action> prepare = null)
            {
                Host = new LanMatchHost(Guid.NewGuid(), Identities(humans), () => Now, prepare);
                Host.ViewSent += (seat, view) =>
                {
                    Require(view.ViewerSeat == seat, "视图的接收席与投递参数应一致。");
                    Views[seat] = view;
                    AllViews.Add(view);
                    if (view.HasPublicEvent) PublicEvents[seat].Add(view.PublicEvent);
                };
                Host.DecisionSent += (seat, decision) =>
                {
                    Require(decision.SeatId == seat, "决策的接收席与投递参数应一致。");
                    Decisions.Add((seat, decision));
                };
                Host.PrivateInfoSent += (seat, info) => PrivateMessages.Add((seat, info));
                Host.Completed += _ => Completions++;
            }

            public LanDecision LastDecision(int seat) => Decisions.Last(item => item.Seat == seat).Decision;

            public bool Submit(int seat, LanDecision decision, LanDecisionOption option) =>
                Host.Submit(seat, Guid.Parse(decision.RoundId), decision.DecisionId, option.OptionId);

            public void Play(int seat, PlayActionType action, CardType skill) =>
                Require(Submit(seat, LastDecision(seat), SelectPlay(LastDecision(seat), action, skill)), "出牌失败。");

            public void PickTarget(int seat, int target)
            {
                var decision = LastDecision(seat);
                Require(Submit(seat, decision, decision.Options.Single(option => option.TargetSeat == target)), "选人失败。");
            }

            public void CompleteFrom(LanDecision decision, int seat)
            {
                Host.DecisionSent += (recipient, next) =>
                    Require(Submit(recipient, next, DefaultOption(next)), "完成整局时应能提交下一选择。");
                Require(Submit(seat, decision, DefaultOption(decision)), "应能继续当前回合。");
                Require(Completions == 1, "掉线接管后应完成整局。");
            }
        }
    }
}
