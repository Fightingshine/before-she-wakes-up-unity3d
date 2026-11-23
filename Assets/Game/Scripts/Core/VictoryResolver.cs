using System;
using System.Collections.Generic;

namespace ColdHer.Core
{
    [Serializable]
    public sealed class EndgameResult
    {
        public int PreservationSum;
        public int PreservationThreshold;
        public bool IsPreservationSuccess;
        public int[] DoubtSums = new int[GameState.PlayerCount];
        public int ImprisonedPlayerId = -1;
        public CardType[] FinalIdentities = new CardType[GameState.PlayerCount];
        public int WinningPriority;
        public EndgameOutcomeType Outcome;
        public List<int> WinnerPlayerIds = new List<int>();
        public string Headline;
        public string DetailReason;

        public bool IsWinner(int playerId)
        {
            return WinnerPlayerIds.Contains(playerId);
        }
    }

    public static class VictoryResolver
    {
        public static EndgameResult Resolve(GameState state, int preservationThreshold = 6)
        {
            var result = new EndgameResult
            {
                PreservationThreshold = preservationThreshold
            };

            // 1. 计算中央调和区总点数
            int preservationSum = 0;
            for (int i = 0; i < state.PreservationZone.Count; i++)
            {
                preservationSum += state.PreservationZone[i].Value;
            }
            result.PreservationSum = preservationSum;
            result.IsPreservationSuccess = preservationSum >= preservationThreshold;

            // 2. 计算各玩家怀疑区总点数与唯一最高监禁者
            int maxDoubt = int.MinValue;
            int maxIndex = -1;
            int maxCount = 0;
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                int sum = 0;
                var doubts = state.Players[p].DoubtCards;
                for (int i = 0; i < doubts.Count; i++)
                {
                    sum += doubts[i].Value;
                }
                result.DoubtSums[p] = sum;

                if (sum > maxDoubt)
                {
                    maxDoubt = sum;
                    maxIndex = p;
                    maxCount = 1;
                }
                else if (sum == maxDoubt)
                {
                    maxCount++;
                }
            }

            result.ImprisonedPlayerId = (maxDoubt > 0 && maxCount == 1) ? maxIndex : -1;

            // 3. 记录每位玩家最终底牌（若因达到最大回合上限提前结算，取手牌第一张作为身份底牌）
            for (int p = 0; p < GameState.PlayerCount; p++)
            {
                var hand = state.Players[p].Hand;
                result.FinalIdentities[p] = hand.Count > 0 ? hand[0].Type : CardType.HomeGoer;
            }

            // 4. 严格按照 优先 1 -> 2 -> 3 -> 4 -> 5 顺序裁定唯一获胜档位
            // 优先 1：外星人被监禁
            if (result.ImprisonedPlayerId != -1 && result.FinalIdentities[result.ImprisonedPlayerId] == CardType.Alien)
            {
                result.WinningPriority = 1;
                result.Outcome = EndgameOutcomeType.AlienWin;
                result.WinnerPlayerIds.Add(result.ImprisonedPlayerId);
                result.Headline = "优先 1 · 外星人独自获胜！";
                result.DetailReason = $"{state.Players[result.ImprisonedPlayerId].SeatName}（外星人）成功引诱众人将自己监禁。";
                return result;
            }

            // 优先 2：感染者且调和失败
            int infectedHolder = FindHolder(result.FinalIdentities, CardType.InfectedPerson);
            if (!result.IsPreservationSuccess && infectedHolder != -1)
            {
                result.WinningPriority = 2;
                result.Outcome = EndgameOutcomeType.InfectedWin;
                result.WinnerPlayerIds.Add(infectedHolder);
                result.Headline = "优先 2 · 感染者独自获胜！";
                result.DetailReason = $"调和值仅 {result.PreservationSum}/{preservationThreshold}（调和失败），{state.Players[infectedHolder].SeatName}（感染者）达成条件。";
                return result;
            }

            // 优先 3：犯人未被监禁（若存在共犯则共同获胜）
            int prisonerHolder = FindHolder(result.FinalIdentities, CardType.Prisoner);
            if (prisonerHolder != -1 && result.ImprisonedPlayerId != prisonerHolder)
            {
                result.WinningPriority = 3;
                result.Outcome = EndgameOutcomeType.CriminalWin;
                result.WinnerPlayerIds.Add(prisonerHolder);
                int accompliceHolder = FindHolder(result.FinalIdentities, CardType.Accomplice);
                if (accompliceHolder != -1 && accompliceHolder != prisonerHolder)
                {
                    result.WinnerPlayerIds.Add(accompliceHolder);
                }

                result.Headline = accompliceHolder != -1 ? "优先 3 · 犯人与共犯获胜！" : "优先 3 · 犯人逃脱获胜！";
                result.DetailReason = $"{state.Players[prisonerHolder].SeatName}（犯人）未被监禁，成功隐藏至终局。";
                return result;
            }

            // 优先 4：调和成功 -> 所有学生阵营获胜
            if (result.IsPreservationSuccess)
            {
                var studentWinners = new List<int>();
                for (int p = 0; p < GameState.PlayerCount; p++)
                {
                    if (CardSpec.Get(result.FinalIdentities[p]).Faction == Faction.Student)
                    {
                        studentWinners.Add(p);
                    }
                }

                if (studentWinners.Count > 0)
                {
                    result.WinningPriority = 4;
                    result.Outcome = EndgameOutcomeType.StudentWin;
                    result.WinnerPlayerIds.AddRange(studentWinners);
                    result.Headline = "优先 4 · 学生阵营共同获胜！";
                    result.DetailReason = $"调和值达 {result.PreservationSum}/{preservationThreshold} 且高优先级威胁已被化解。";
                    return result;
                }
            }

            // 优先 5：没有任何人获胜 -> 归宅部获胜
            int homeGoerHolder = FindHolder(result.FinalIdentities, CardType.HomeGoer);
            if (homeGoerHolder != -1)
            {
                result.WinningPriority = 5;
                result.Outcome = EndgameOutcomeType.HomeGoerWin;
                result.WinnerPlayerIds.Add(homeGoerHolder);
                result.Headline = "优先 5 · 归宅部渔翁得利！";
                result.DetailReason = $"其余所有阵营均未达成胜利条件，{state.Players[homeGoerHolder].SeatName}（归宅部）独自获胜。";
                return result;
            }

            // 兜底：无人获胜
            result.WinningPriority = 0;
            result.Outcome = EndgameOutcomeType.NoWinner;
            result.Headline = "无人生还 · 无人获胜";
            result.DetailReason = $"调和值 {result.PreservationSum}/{preservationThreshold}，所有阵营均未满足胜利条件。";
            return result;
        }

        private static int FindHolder(CardType[] finalIdentities, CardType target)
        {
            for (int p = 0; p < finalIdentities.Length; p++)
            {
                if (finalIdentities[p] == target) return p;
            }
            return -1;
        }
    }
}
