using System;
using System.Collections.Generic;
using ColdHer.Core;

namespace ColdHer.Lan
{
    public enum LanDecisionKind
    {
        TurnAction = 0,
        TargetPlayer = 1,
        HandCard = 2,
        ZoneCard = 3,
        AlienBluff = 4
    }

    [Serializable]
    public sealed class LanDecisionOption
    {
        public int OptionId;
        // 牌位由区域、逻辑席和当前视图中的零基槽位组成。调和区的 OwnerSeat 为 -1。
        public int Zone = -1;
        public int OwnerSeat = -1;
        public int SlotIndex = -1;
        public int CardType = -1;
        public int ActionType = -1;
        public int TargetSeat = -1;
        public int Bluff = -1; // 0 不伪装，1 伪装
        public bool IsSkip;
    }

    [Serializable]
    public sealed class LanDecision
    {
        public string RoundId;
        public long DecisionId;
        public int SeatId;
        public LanDecisionKind Kind;
        public string Prompt;
        public int ZonePickKind = -1;
        public bool IsBatch;
        public long DeadlineMillis;
        public long RemainingMillis;
        public LanDecisionOption[] Options = Array.Empty<LanDecisionOption>();
    }

    internal sealed class LanDecisionWindow
    {
        private readonly List<LanDecisionOption> _options = new List<LanDecisionOption>();
        private readonly Dictionary<int, Action> _actions = new Dictionary<int, Action>();
        private readonly Func<int> _nextOptionId;
        private readonly Action _useAi;
        private readonly LanDecisionKind _kind;
        private readonly string _prompt;
        private readonly int _zonePickKind;
        private Action _selected;

        public Guid RoundId { get; }
        public long DecisionId { get; }
        public int SeatId { get; }
        public long DeadlineMillis { get; private set; }
        public bool IsReady => _selected != null;
        public bool IsPublished { get; private set; }

        public LanDecisionWindow(Guid roundId, long decisionId, int seatId,
            LanDecisionKind kind, string prompt, int zonePickKind, Func<int> nextOptionId, Action useAi)
        {
            RoundId = roundId;
            DecisionId = decisionId;
            SeatId = seatId;
            _kind = kind;
            _prompt = prompt;
            _zonePickKind = zonePickKind;
            _nextOptionId = nextOptionId;
            _useAi = useAi;
        }

        public void Add(LanDecisionOption option, Action apply)
        {
            int id = _nextOptionId();
            option.OptionId = id;
            _options.Add(option);
            _actions.Add(id, apply);
        }

        public LanDecision Publish(bool isBatch, long deadlineMillis, long now)
        {
            DeadlineMillis = deadlineMillis;
            IsPublished = true;
            return new LanDecision
            {
                RoundId = RoundId.ToString("D"),
                DecisionId = DecisionId,
                SeatId = SeatId,
                DeadlineMillis = DeadlineMillis,
                RemainingMillis = Math.Max(0, DeadlineMillis - now),
                IsBatch = isBatch,
                Kind = _kind,
                Prompt = _prompt,
                ZonePickKind = _zonePickKind,
                Options = _options.ToArray()
            };
        }

        public bool TrySelect(Guid roundId, long decisionId, int optionId, long now)
        {
            if (!IsPublished || IsReady || RoundId != roundId || DecisionId != decisionId
                || now >= DeadlineMillis || !_actions.TryGetValue(optionId, out var selected))
                return false;
            _selected = selected;
            return true;
        }

        public void SelectAi()
        {
            if (_selected == null) _selected = _useAi;
        }

        public void Apply() => _selected();
    }
}
