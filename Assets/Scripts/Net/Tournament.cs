using System.Collections.Generic;
using System.Text;
using NeonClash.Sim;

namespace NeonClash.Net
{
    public sealed class Slot
    {
        public int Peer; // 0 = AI, -1 = disconnected walkover
        public string Name;
        public int AiLevel = -1;
    }

    public sealed class TourneyMatch
    {
        public int Id, Round, A, B, WinnerSlot = -1;
        public string State = "pending"; // pending playing done
        public readonly Dictionary<int, (int winnerPeer, uint hash, double time)> Reports = new Dictionary<int, (int, uint, double)>();
    }

    /// Host-authoritative knockout bracket. AI-vs-AI is simulated instantly by the host;
    /// human-vs-AI is played by that human and reported once; human-vs-human needs both
    /// reports to agree (winner + state hash), disagreement replays the match.
    public sealed class Tournament
    {
        public int Size;
        public List<Slot> Slots = new List<Slot>();
        public List<TourneyMatch> Matches = new List<TourneyMatch>();
        public int Champion = -1;
        public bool Started;

        public void Setup(int size, List<(int peer, string name)> humans, int seed)
        {
            Size = size;
            Slots.Clear();
            foreach ((int peer, string name) h in humans)
                Slots.Add(new Slot { Peer = h.peer, Name = h.name });
            int aiCount = size - Slots.Count;
            for (int i = 0; i < aiCount; i++)
            {
                int level = i % 8;
                Slots.Add(new Slot { Peer = 0, Name = AiController.Levels[level].Name, AiLevel = level });
            }
            var rng = new Rng(seed);
            for (int i = Slots.Count - 1; i > 0; i--)
            {
                int j = rng.Range(0, i);
                (Slots[i], Slots[j]) = (Slots[j], Slots[i]);
            }
            Matches.Clear();
            int totalRounds = size == 16 ? 4 : 3;
            int id = 0;
            int roundMatches = size / 2;
            for (int r = 0; r < totalRounds; r++)
            {
                for (int m = 0; m < roundMatches; m++)
                {
                    Matches.Add(new TourneyMatch
                    {
                        Id = id++,
                        Round = r,
                        A = r == 0 ? m * 2 : -1,
                        B = r == 0 ? m * 2 + 1 : -1,
                    });
                }
                roundMatches /= 2;
            }
            Champion = -1;
            Started = true;
        }

        public TourneyMatch NextActionable()
        {
            foreach (TourneyMatch m in Matches)
            {
                if (m.State != "pending") continue;
                if (m.A < 0 || m.B < 0) continue;
                int pa = Slots[m.A].Peer;
                int pb = Slots[m.B].Peer;
                if (pa == -1 || pb == -1)
                {
                    Finish(m, pa == -1 ? m.B : m.A);
                    continue;
                }
                return m;
            }
            return null;
        }

        public int SimulateAiMatch(TourneyMatch m, int seed)
        {
            int la = Slots[m.A].AiLevel;
            int lb = Slots[m.B].AiLevel;
            var sim = new MatchSim(seed);
            sim.Setup(la, lb, true, true);
            int guard = 0;
            while (sim.Mode != "match_end" && guard++ < 20000)
                sim.Step(sim.AiInput(sim.P1, sim.P2), sim.AiInput(sim.P2, sim.P1));
            return sim.MatchWinner == sim.P1 ? m.A : m.B;
        }

        /// Returns: "done", "waiting", "replay", "ignored".
        public string SubmitReport(int matchId, int fromPeer, int winnerPeer, uint hash, double now)
        {
            TourneyMatch m = Matches.Find(x => x.Id == matchId);
            if (m == null || m.State != "playing") return "ignored";
            int pa = Slots[m.A].Peer;
            int pb = Slots[m.B].Peer;
            bool aHuman = pa > 0;
            bool bHuman = pb > 0;
            if (aHuman && bHuman)
            {
                if (fromPeer != pa && fromPeer != pb) return "ignored";
                m.Reports[fromPeer] = (winnerPeer, hash, now);
                if (m.Reports.Count < 2) return "waiting";
                var ra = m.Reports[pa];
                var rb = m.Reports[pb];
                if (ra.winnerPeer == rb.winnerPeer && ra.hash == rb.hash)
                {
                    Finish(m, ra.winnerPeer == pa ? m.A : m.B);
                    return "done";
                }
                m.Reports.Clear();
                return "replay";
            }
            int humanPeer = aHuman ? pa : pb;
            if (fromPeer != humanPeer) return "ignored";
            Finish(m, winnerPeer == humanPeer ? (aHuman ? m.A : m.B) : (aHuman ? m.B : m.A));
            return "done";
        }

        public bool CheckSingleReportTimeout(double now, out TourneyMatch timedOut)
        {
            timedOut = null;
            foreach (TourneyMatch m in Matches)
            {
                if (m.State != "playing" || m.Reports.Count != 1) continue;
                foreach (KeyValuePair<int, (int winnerPeer, uint hash, double time)> kv in m.Reports)
                {
                    if (now - kv.Value.time > 8.0)
                    {
                        int pa = Slots[m.A].Peer;
                        Finish(m, kv.Value.winnerPeer == pa ? m.A : m.B);
                        timedOut = m;
                        return true;
                    }
                }
            }
            return false;
        }

        public void MarkDisconnected(int peer)
        {
            for (int i = 0; i < Slots.Count; i++)
                if (Slots[i].Peer == peer) Slots[i].Peer = -1;
            foreach (TourneyMatch m in Matches)
            {
                if (m.State == "playing" && (Slots[m.A].Peer == -1 || Slots[m.B].Peer == -1))
                    Finish(m, Slots[m.A].Peer == -1 ? m.B : m.A);
            }
        }

        public void Finish(TourneyMatch m, int winnerSlot)
        {
            m.State = "done";
            m.WinnerSlot = winnerSlot;
            int roundStart = RoundStartIndex(m.Round);
            int indexInRound = m.Id - roundStart;
            int nextRoundStart = RoundStartIndex(m.Round + 1);
            if (nextRoundStart >= Matches.Count)
            {
                Champion = winnerSlot;
                return;
            }
            TourneyMatch next = Matches[nextRoundStart + indexInRound / 2];
            if (indexInRound % 2 == 0) next.A = winnerSlot;
            else next.B = winnerSlot;
        }

        private int RoundStartIndex(int round)
        {
            int totalRounds = Size == 16 ? 4 : 3;
            if (round >= totalRounds) return Matches.Count;
            int idx = 0;
            int count = Size / 2;
            for (int r = 0; r < round; r++)
            {
                idx += count;
                count /= 2;
            }
            return idx;
        }

        public string ToJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\"size\":").Append(Size).Append(",\"champion\":").Append(Champion).Append(",\"slots\":[");
            for (int i = 0; i < Slots.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"peer\":").Append(Slots[i].Peer).Append(",\"name\":\"").Append(Escape(Slots[i].Name)).Append("\",\"ai\":").Append(Slots[i].AiLevel).Append('}');
            }
            sb.Append("],\"matches\":[");
            for (int i = 0; i < Matches.Count; i++)
            {
                TourneyMatch m = Matches[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"id\":").Append(m.Id).Append(",\"round\":").Append(m.Round)
                  .Append(",\"a\":").Append(m.A).Append(",\"b\":").Append(m.B)
                  .Append(",\"winner\":").Append(m.WinnerSlot).Append(",\"state\":\"").Append(m.State).Append("\"}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        private static string Escape(string s)
        {
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        /// Renders bracket JSON as plain text lines for the lobby UI (guest side).
        public static string BracketTextFromJson(string json)
        {
            // Minimal parse: extract slot names + match states without a JSON library.
            var names = new List<string>();
            int pos = 0;
            while (true)
            {
                int ni = json.IndexOf("\"name\":\"", pos, System.StringComparison.Ordinal);
                if (ni < 0) break;
                int start = ni + 8;
                int end = json.IndexOf('"', start);
                names.Add(json.Substring(start, end - start));
                pos = end;
            }
            int champion = ExtractInt(json, "\"champion\":");
            var sb = new StringBuilder();
            int mpos = json.IndexOf("\"matches\":[", System.StringComparison.Ordinal);
            int currentRound = -1;
            int totalMatches = 0;
            while (mpos >= 0)
            {
                int round = ExtractInt(json, "\"round\":", mpos);
                int a = ExtractInt(json, "\"a\":", mpos);
                int b = ExtractInt(json, "\"b\":", mpos);
                int winner = ExtractInt(json, "\"winner\":", mpos);
                if (round < 0) break;
                if (round != currentRound)
                {
                    currentRound = round;
                    sb.Append('\n').Append(RoundName(json, round)).Append('\n');
                }
                string an = a >= 0 && a < names.Count ? names[a] : "TBD";
                string bn = b >= 0 && b < names.Count ? names[b] : "TBD";
                string wn = winner >= 0 && winner < names.Count ? " -> " + names[winner] : "";
                sb.Append(an).Append(" vs ").Append(bn).Append(wn).Append('\n');
                totalMatches++;
                mpos = json.IndexOf("\"id\":", mpos + 5, System.StringComparison.Ordinal);
                if (totalMatches > 64) break;
            }
            if (champion >= 0 && champion < names.Count)
                sb.Append("\nCHAMPION: ").Append(names[champion]);
            return sb.ToString();
        }

        private static string RoundName(string json, int round)
        {
            int size = ExtractInt(json, "\"size\":");
            int rounds = size == 16 ? 4 : 3;
            int fromEnd = rounds - 1 - round;
            switch (fromEnd)
            {
                case 0: return "FINAL";
                case 1: return "SEMIFINAL";
                case 2: return "QUARTERFINAL";
                default: return "ROUND OF 16";
            }
        }

        private static int ExtractInt(string json, string key, int from = 0)
        {
            int i = json.IndexOf(key, from, System.StringComparison.Ordinal);
            if (i < 0) return -1;
            i += key.Length;
            int start = i;
            if (i < json.Length && json[i] == '-') i++;
            while (i < json.Length && char.IsDigit(json[i])) i++;
            return int.TryParse(json.Substring(start, i - start), out int v) ? v : -1;
        }
    }
}
