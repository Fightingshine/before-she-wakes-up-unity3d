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
        public List<int> ImprisonedPlayerIds = new List<int>();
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

        public bool IsImprisoned(int playerId)
        {
            return ImprisonedPlayerIds != null && ImprisonedPlayerIds.Contains(playerId);
        }
    }

    public static class VictoryResolver
    {
        public static EndgameResult Resolve(GameState state, int preservationThreshold = CardSpec.OfficialFourPlayerPreservationThreshold)
        {
            int seatCount = state.SeatCount;
            var result = new EndgameResult
            {
                PreservationThreshold = preservationThreshold,
                DoubtSums = new int[seatCount],
                FinalIdentities = new CardType[seatCount]
            };

            // 1. 计算中央调和区总点数
            int preservationSum = 0;
            for (int i = 0; i < state.PreservationZone.Count; i++)
            {
                preservationSum += state.PreservationZone[i].Value;
            }
            result.PreservationSum = preservationSum;
            result.IsPreservationSuccess = preservationSum >= preservationThreshold;

            // 2. 官方监禁规则：每人怀疑牌点数和低于 0 按 0 计；最高者被监禁，局部并列时一并监禁；仅当全员同分时无人被监禁
            int maxDoubt = int.MinValue;
            int minDoubt = int.MaxValue;
            for (int p = 0; p < seatCount; p++)
            {
                int sum = 0;
                var doubts = state.Players[p].DoubtCards;
                for (int i = 0; i < doubts.Count; i++)
                {
                    sum += doubts[i].Value;
                }
                int clampedSum = Math.Max(0, sum);
                result.DoubtSums[p] = clampedSum;

                if (clampedSum > maxDoubt) maxDoubt = clampedSum;
                if (clampedSum < minDoubt) minDoubt = clampedSum;
            }

            if (maxDoubt > minDoubt)
            {
                for (int p = 0; p < seatCount; p++)
                {
                    if (result.DoubtSums[p] == maxDoubt)
                    {
                        result.ImprisonedPlayerIds.Add(p);
                    }
                }
                result.ImprisonedPlayerId = result.ImprisonedPlayerIds[0];
            }
            else
            {
                result.ImprisonedPlayerId = -1;
            }

            // 3. 记录每位玩家最终底牌（若因达到最大回合上限提前结算，取手牌第一张作为身份底牌）
            for (int p = 0; p < seatCount; p++)
            {
                var hand = state.Players[p].Hand;
                result.FinalIdentities[p] = hand.Count > 0 ? hand[0].Type : CardType.HomeGoer;
            }

            // 4. 严格按照 优先 1 -> 2 -> 3 -> 4 -> 5 顺序裁定唯一获胜档位（同优先级共同获胜；被监禁者仍参与胜负判定）
            // 优先 1：外星人被监禁
            var winningAliens = new List<int>();
            for (int i = 0; i < result.ImprisonedPlayerIds.Count; i++)
            {
                int pid = result.ImprisonedPlayerIds[i];
                if (result.FinalIdentities[pid] == CardType.Alien)
                {
                    winningAliens.Add(pid);
                }
            }
            if (winningAliens.Count > 0)
            {
                result.WinningPriority = 1;
                result.Outcome = EndgameOutcomeType.AlienWin;
                result.WinnerPlayerIds.AddRange(winningAliens);
                result.Headline = "优先 1 · 外星人独自获胜！";
                result.DetailReason = $"{JoinSeatNames(state, winningAliens)}（外星人）成功引诱众人将自己监禁。";
                return result;
            }

            // 优先 2：感染者且调和失败
            var infectedHolders = FindAllHolders(result.FinalIdentities, CardType.InfectedPerson);
            if (!result.IsPreservationSuccess && infectedHolders.Count > 0)
            {
                result.WinningPriority = 2;
                result.Outcome = EndgameOutcomeType.InfectedWin;
                result.WinnerPlayerIds.AddRange(infectedHolders);
                result.Headline = "优先 2 · 感染者独自获胜！";
                result.DetailReason = $"调和值仅 {result.PreservationSum}/{preservationThreshold}（调和失败），{JoinSeatNames(state, infectedHolders)}（感染者）达成条件。";
                return result;
            }

            // 优先 3：犯人未被监禁（若存在共犯则共同获胜）
            int prisonerHolder = FindHolder(result.FinalIdentities, CardType.Prisoner);
            if (prisonerHolder != -1 && !result.IsImprisoned(prisonerHolder))
            {
                result.WinningPriority = 3;
                result.Outcome = EndgameOutcomeType.CriminalWin;
                result.WinnerPlayerIds.Add(prisonerHolder);
                var accompliceHolders = FindAllHolders(result.FinalIdentities, CardType.Accomplice);
                for (int i = 0; i < accompliceHolders.Count; i++)
                {
                    if (accompliceHolders[i] != prisonerHolder)
                    {
                        result.WinnerPlayerIds.Add(accompliceHolders[i]);
                    }
                }

                result.Headline = result.WinnerPlayerIds.Count > 1 ? "优先 3 · 犯人与共犯获胜！" : "优先 3 · 犯人逃脱获胜！";
                result.DetailReason = $"{state.Players[prisonerHolder].SeatName}（犯人）未被监禁，成功隐藏至终局。";
                return result;
            }

            // 优先 4：调和成功 -> 所有学生阵营获胜
            if (result.IsPreservationSuccess)
            {
                var studentWinners = new List<int>();
                for (int p = 0; p < seatCount; p++)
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

            // 优先 5：没有任何人获胜 -> 所有归宅部获胜
            var homeGoerHolders = FindAllHolders(result.FinalIdentities, CardType.HomeGoer);
            if (homeGoerHolders.Count > 0)
            {
                result.WinningPriority = 5;
                result.Outcome = EndgameOutcomeType.HomeGoerWin;
                result.WinnerPlayerIds.AddRange(homeGoerHolders);
                result.Headline = homeGoerHolders.Count > 1 ? "优先 5 · 归宅部共同渔翁得利！" : "优先 5 · 归宅部渔翁得利！";
                result.DetailReason = $"其余所有阵营均未达成胜利条件，{JoinSeatNames(state, homeGoerHolders)}（归宅部）获胜。";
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

        private static List<int> FindAllHolders(CardType[] finalIdentities, CardType target)
        {
            var holders = new List<int>();
            for (int p = 0; p < finalIdentities.Length; p++)
            {
                if (finalIdentities[p] == target) holders.Add(p);
            }
            return holders;
        }

        private static string JoinSeatNames(GameState state, List<int> playerIds)
        {
            var names = new string[playerIds.Count];
            for (int i = 0; i < playerIds.Count; i++)
            {
                names[i] = state.Players[playerIds[i]].SeatName;
            }
            return string.Join("、", names);
        }
    }
}
